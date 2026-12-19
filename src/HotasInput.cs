using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

// Generic HID input only. Windows Raw Input provides input reports without
// acquiring or exclusively locking the controller used by Falcon BMS.
public sealed class HotasInput : IDisposable {
    const uint RID_INPUT=0x10000003, RIDI_DEVICENAME=0x20000007, RIDI_PREPARSEDDATA=0x20000005;
    const uint RIM_TYPEHID=2, RIDEV_INPUTSINK=0x100, RIDEV_DEVNOTIFY=0x2000, RIDEV_REMOVE=1;
    const int HIDP_SUCCESS=0x00110000;
    [StructLayout(LayoutKind.Sequential)] struct RawDeviceList { public IntPtr Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential)] struct RawRegistration { public ushort Page,Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct RawHeader { public uint Type,Size; public IntPtr Device,WParam; }
    [StructLayout(LayoutKind.Sequential)] struct HidCaps {
        public ushort Usage,Page,InputLength,OutputLength,FeatureLength;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=17)] public ushort[] Reserved;
        public ushort LinkNodes,ButtonCaps,ValueCaps,DataIndices,OutputButtons,OutputValues,OutputIndices,FeatureButtons,FeatureValues,FeatureIndices;
    }
    // Both Windows HIDP capability structures are 72 bytes. The common range
    // union begins at offset 56; for a single usage DataIndex is at offset 68.
    [StructLayout(LayoutKind.Explicit,Size=72)] struct ControlCaps {
        [FieldOffset(0)] public ushort Page;
        [FieldOffset(2)] public byte ReportID;
        [FieldOffset(3)] public byte Alias;
        [FieldOffset(6)] public ushort Link;
        [FieldOffset(12)] public byte IsRange;
        [FieldOffset(15)] public byte IsAbsolute;
        [FieldOffset(18)] public ushort BitSize;
        [FieldOffset(20)] public ushort ReportCount;
        [FieldOffset(40)] public int LogicalMin;
        [FieldOffset(44)] public int LogicalMax;
        [FieldOffset(56)] public ushort UsageMin;
        [FieldOffset(58)] public ushort UsageMax;
        [FieldOffset(68)] public ushort DataMin;
        [FieldOffset(70)] public ushort DataMax;
    }
    [StructLayout(LayoutKind.Sequential)] struct HidData { public ushort Index,Reserved; public uint Raw; }
    [DllImport("user32.dll",SetLastError=true)] static extern uint GetRawInputDeviceList([Out] RawDeviceList[] list,ref uint count,uint size);
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr device,uint command,IntPtr data,ref uint size);
    [DllImport("user32.dll",SetLastError=true)] static extern uint GetRawInputData(IntPtr raw,uint command,IntPtr data,ref uint size,uint headerSize);
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] static extern bool RegisterRawInputDevices(RawRegistration[] registrations,uint count,uint size);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr preparsed,out HidCaps caps);
    [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int type,[Out] ControlCaps[] caps,ref ushort count,IntPtr preparsed);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type,[Out] ControlCaps[] caps,ref ushort count,IntPtr preparsed);
    [DllImport("hid.dll")] static extern int HidP_GetData(int type,[Out] HidData[] data,ref uint count,IntPtr preparsed,[In] byte[] report,uint length);
    [DllImport("hid.dll")] static extern uint HidP_MaxDataListLength(int type,IntPtr preparsed);
    [DllImport("hid.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetProductString(SafeFileHandle h,StringBuilder name,int bytes);
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);

    sealed class Control {
        public ushort Index,Page,Usage,Link; public byte Report; public bool Button,Valid;
        public int Min,Max,Bits; public double Value;
        public long PressTicks,ChangeTicks;
        public string Name { get {
            if(Button) return "Button " + Usage + (Page==9?"":" (page "+Page.ToString("X")+")");
            string label=Page==1?(Usage==0x30?"X":Usage==0x31?"Y":Usage==0x32?"Z":Usage==0x33?"Rx":Usage==0x34?"Ry":Usage==0x35?"Rz":Usage==0x36?"Slider":Usage==0x37?"Dial":Usage==0x38?"Wheel":"Axis "+Usage.ToString("X")):"Axis "+Page.ToString("X")+":"+Usage.ToString("X");
            return label;
        }}
    }
    sealed class InputDevice : IDisposable {
        public IntPtr Handle,Prep;
        public string Path,Name;
        public ushort Page,Usage,ReportLength;
        public HidData[] Buffer;
        public byte[] ReportBuffer;
        public readonly HashSet<ushort> Down=new HashSet<ushort>();
        public readonly Dictionary<ushort,Control> Controls=new Dictionary<ushort,Control>();
        public void Dispose(){if(Prep!=IntPtr.Zero){Marshal.FreeHGlobal(Prep);Prep=IntPtr.Zero;}}
    }
    public sealed class DeviceInfo {
        public string Path,Name;
        public int Buttons,Axes;
        public override string ToString(){return Name+" ("+Buttons+" buttons, "+Axes+" axes)";}
    }
    public sealed class InputRef {
        public string Path,DeviceName,ControlName;
        public ushort Index;
        public bool Axis;
        public InputRef Clone(){return (InputRef)MemberwiseClone();}
        public string Text {get{return DeviceName+" / "+ControlName;}}
        public string Key {get{return Path+"|"+Index.ToString(CultureInfo.InvariantCulture);}}
    }
    public struct Reading {
        public bool Connected,Valid,Pressed;
        public double Value;
        public long PressTicks;
    }
    public sealed class Capture {
        internal readonly Dictionary<string,double> Baseline=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
        internal readonly long Started=DateTime.UtcNow.Ticks;
        internal bool Axis;
        internal string PathFilter;
    }
    readonly object sync=new object();
    Dictionary<IntPtr,InputDevice> devices=new Dictionary<IntPtr,InputDevice>();
    volatile bool rescan;
    bool registered,disposed;
    public string Error="";
    static int HeaderSize {get{return Marshal.SizeOf(typeof(RawHeader));}}
    static bool IsController(ushort page,ushort usage) {return (page==1&&(usage==4||usage==5||usage==8))||(page==2&&(usage==1||usage==2||usage==3||usage==4||usage==5||usage==6||usage==7||usage==8||usage==9||usage==0x0A||usage==0x0B||usage==0x0C));}
    static RawRegistration[] Registrations(IntPtr target,uint flags){
        var r=new List<RawRegistration>();
        foreach(ushort usage in new ushort[]{4,5,8})r.Add(new RawRegistration{Page=1,Usage=usage,Target=target,Flags=flags});
        // Flight simulation collections registered explicitly, without mouse/key capture.
        foreach(ushort usage in new ushort[]{1,2,3,4,5,6,7,8,9,10,11,12})r.Add(new RawRegistration{Page=2,Usage=usage,Target=target,Flags=flags});
        return r.ToArray();
    }
    public bool Register(IntPtr window){
        if(disposed||window==IntPtr.Zero)return false;
        if(Marshal.SizeOf(typeof(HidCaps))!=64||Marshal.SizeOf(typeof(ControlCaps))!=72||Marshal.SizeOf(typeof(HidData))!=8){
            Error="Unexpected Windows HID structure layout. Controller input disabled.";
            return false;
        }
        RawRegistration[] list=Registrations(window,RIDEV_INPUTSINK|RIDEV_DEVNOTIFY);
        registered=RegisterRawInputDevices(list,(uint)list.Length,(uint)Marshal.SizeOf(typeof(RawRegistration)));
        if(!registered)Error="Raw Input registration failed: "+Marshal.GetLastWin32Error();
        return registered;
    }
    public bool RescanRequested {get{return rescan;}}
    public void RequestRescan(){rescan=true;}
    static string DeviceName(IntPtr handle) {
        uint chars=0;
        if(GetRawInputDeviceInfo(handle,RIDI_DEVICENAME,IntPtr.Zero,ref chars)==UInt32.MaxValue||chars==0||chars>16384)return null;
        IntPtr p=Marshal.AllocHGlobal(checked((int)(chars+1)*2));
        try{Marshal.WriteInt16(p,checked((int)chars*2),0);return GetRawInputDeviceInfo(handle,RIDI_DEVICENAME,p,ref chars)==UInt32.MaxValue?null:Marshal.PtrToStringUni(p);}
        finally{Marshal.FreeHGlobal(p);}
    }
    static string ProductName(string path) {
        string fallback="HID controller";
        // Keep the readable hardware ID in the fallback; no PID allowlist for inputs.
        int n=path.IndexOf("VID_",StringComparison.OrdinalIgnoreCase);
        if(n>=0 && path.Length>=n+17)fallback+=" "+path.Substring(n,17).Replace('&',' ');
        try{using(SafeFileHandle h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
            if(!h.IsInvalid){var s=new StringBuilder(256);if(HidD_GetProductString(h,s,s.Capacity*2)&&s.Length>0)return s.ToString();}
        }}catch{}
        return fallback;
    }
    static void AddCaps(InputDevice dev,ControlCaps[] list,int count,bool buttons) {
        for(int i=0;i<count;i++){
            ControlCaps c=list[i];if(c.Alias!=0||c.IsAbsolute==0)continue;
            // Relative controls and POV hats are not treated as throttle axes.
            // Non-button value arrays (multiple values with one usage) are omitted.
            if(!buttons && (c.UsageMin==0x39&&c.Page==1 || c.LogicalMax<=c.LogicalMin || c.BitSize==0 || c.BitSize>32 || (c.IsRange==0&&c.ReportCount>1)))continue;
            int last=c.IsRange!=0?c.DataMax:c.DataMin;
            if(last<c.DataMin||last-c.DataMin>1024)continue;
            for(int j=c.DataMin;j<=last;j++){
                ushort id=(ushort)j;
                if(dev.Controls.ContainsKey(id))continue;
                int usage=c.UsageMin+(c.IsRange!=0?j-c.DataMin:0);
                if(c.IsRange!=0&&usage>c.UsageMax)continue;
                dev.Controls.Add(id,new Control{Index=id,Page=c.Page,Usage=(ushort)usage,Link=c.Link,Report=c.ReportID,Button=buttons,
                    Min=c.LogicalMin,Max=c.LogicalMax,Bits=c.BitSize});
            }
        }
    }
    static InputDevice OpenDevice(IntPtr handle) {
        string path=DeviceName(handle);if(String.IsNullOrEmpty(path))return null;
        uint n=0;if(GetRawInputDeviceInfo(handle,RIDI_PREPARSEDDATA,IntPtr.Zero,ref n)==UInt32.MaxValue||n==0||n>1048576)return null;
        var d=new InputDevice{Handle=handle,Path=path,Name=ProductName(path),Prep=Marshal.AllocHGlobal((int)n)};
        try {
            HidCaps caps;
            if(GetRawInputDeviceInfo(handle,RIDI_PREPARSEDDATA,d.Prep,ref n)==UInt32.MaxValue||HidP_GetCaps(d.Prep,out caps)!=HIDP_SUCCESS||!IsController(caps.Page,caps.Usage)||caps.InputLength==0)return null;
            d.Page=caps.Page;d.Usage=caps.Usage;d.ReportLength=caps.InputLength;d.ReportBuffer=new byte[d.ReportLength];
            ushort bc=caps.ButtonCaps,vc=caps.ValueCaps;
            if(bc>0&&bc<=4096){var cb=new ControlCaps[bc];if(HidP_GetButtonCaps(0,cb,ref bc,d.Prep)==HIDP_SUCCESS)AddCaps(d,cb,bc,true);}
            if(vc>0&&vc<=4096){var cv=new ControlCaps[vc];if(HidP_GetValueCaps(0,cv,ref vc,d.Prep)==HIDP_SUCCESS)AddCaps(d,cv,vc,false);}
            uint length=HidP_MaxDataListLength(0,d.Prep);
            if(length==0||length>8192||d.Controls.Count==0)return null;
            d.Buffer=new HidData[(int)length];var result=d;d=null;return result;
        } finally {if(d!=null)d.Dispose();}
    }
    public void Scan() {
        if(disposed)return;rescan=false;
        var next=new Dictionary<IntPtr,InputDevice>();
        try {
            uint sz=(uint)Marshal.SizeOf(typeof(RawDeviceList)),n=0;
            if(GetRawInputDeviceList(null,ref n,sz)==UInt32.MaxValue||n>2048)throw new IOException("Unable to enumerate Raw Input devices.");
            if(n>0){
                var list=new RawDeviceList[(int)n];
                uint result=GetRawInputDeviceList(list,ref n,sz);
                if(result==UInt32.MaxValue)throw new IOException("Device list changed. Please scan again.");
                for(int i=0;i<Math.Min((int)result,list.Length);i++)if(list[i].Type==RIM_TYPEHID){
                    try{var d=OpenDevice(list[i].Handle);if(d!=null)next.Add(d.Handle,d);}catch{}
                }
            }
            lock(sync){foreach(var d in devices.Values)d.Dispose();devices=next;next=null;}
            if(registered)Error="";
        }catch(Exception e){Error=e.Message;}
        finally{if(next!=null)foreach(var d in next.Values)d.Dispose();}
    }
    public DeviceInfo[] Devices() {
        lock(sync){var list=new List<DeviceInfo>();
            foreach(var d in devices.Values){int b=0,a=0;foreach(var c in d.Controls.Values)if(c.Button)b++;else a++;
                list.Add(new DeviceInfo{Path=d.Path,Name=d.Name,Buttons=b,Axes=a});
            }
            list.Sort(delegate(DeviceInfo a,DeviceInfo b){int x=String.Compare(a.Name,b.Name,StringComparison.OrdinalIgnoreCase);return x!=0?x:String.Compare(a.Path,b.Path,StringComparison.OrdinalIgnoreCase);});
            return list.ToArray();
        }
    }
    static double Normalize(Control c,uint raw) {
        long value=raw;
        if(c.Min<0 && c.Bits>0){long sign=1L<<(c.Bits-1);if((value&sign)!=0)value-=1L<<c.Bits;}
        return Math.Max(0,Math.Min(1,((double)value-c.Min)/((double)c.Max-c.Min)));
    }
    public void HandleMessage(IntPtr lParam) {
        if(disposed||!registered)return;
        uint size=0;
        if(GetRawInputData(lParam,RID_INPUT,IntPtr.Zero,ref size,(uint)HeaderSize)==UInt32.MaxValue||size<HeaderSize+8||size>1048576)return;
        IntPtr memory=Marshal.AllocHGlobal((int)size);
        try {
            if(GetRawInputData(lParam,RID_INPUT,memory,ref size,(uint)HeaderSize)!=size)return;
            RawHeader header=(RawHeader)Marshal.PtrToStructure(memory,typeof(RawHeader));
            if(header.Type!=RIM_TYPEHID)return;
            int len=Marshal.ReadInt32(memory,HeaderSize),count=Marshal.ReadInt32(memory,HeaderSize+4);
            if(len<=0||count<=0||(long)HeaderSize+8+(long)len*count>size)return;
            lock(sync){
                InputDevice d;if(!devices.TryGetValue(header.Device,out d))return;
                if(len!=d.ReportLength)return;
                for(int i=0;i<count;i++){
                    Marshal.Copy(IntPtr.Add(memory,HeaderSize+8+i*len),d.ReportBuffer,0,len);
                    uint amount=(uint)d.Buffer.Length;
                    if(HidP_GetData(0,d.Buffer,ref amount,d.Prep,d.ReportBuffer,(uint)len)!=HIDP_SUCCESS)continue;
                    byte report=d.ReportBuffer[0];long now=DateTime.UtcNow.Ticks;
                    // Every ON button in this report is present in HidP_GetData;
                    // the others belonging to this report ID are released.
                    var down=d.Down;down.Clear();
                    for(int j=0;j<(int)amount;j++){Control c;if(!d.Controls.TryGetValue(d.Buffer[j].Index,out c)||c.Report!=report)continue;
                        if(c.Button){if((d.Buffer[j].Raw&0xff)!=0)down.Add(c.Index);}
                        else{double v=Normalize(c,d.Buffer[j].Raw);if(!c.Valid||Math.Abs(v-c.Value)>.0001)c.ChangeTicks=now;c.Value=v;c.Valid=true;}
                    }
                    foreach(var c in d.Controls.Values)if(c.Button&&c.Report==report){
                        bool pressed=down.Contains(c.Index);if(c.Valid&&pressed&&c.Value==0)c.PressTicks=now;
                        c.Value=pressed?1:0;c.Valid=true;
                    }
                }
            }
        }finally{Marshal.FreeHGlobal(memory);}
    }
    static bool Match(InputDevice d,InputRef r){return String.Equals(d.Path,r.Path,StringComparison.OrdinalIgnoreCase);}
    public Reading Read(InputRef r){
        if(r==null||rescan)return new Reading();
        lock(sync){foreach(var d in devices.Values)if(Match(d,r)){
            Control c;if(!d.Controls.TryGetValue(r.Index,out c)||c.Button==r.Axis)break;
            return new Reading{Connected=true,Valid=c.Valid,Pressed=c.Button&&c.Value!=0,Value=c.Value,PressTicks=c.PressTicks};
        }}return new Reading();
    }
    public Capture BeginCapture(bool axis,string pathFilter) {
        var capture=new Capture{Axis=axis,PathFilter=pathFilter};
        lock(sync){foreach(var d in devices.Values)foreach(var c in d.Controls.Values)if(c.Valid&&c.Button!=axis&&(String.IsNullOrEmpty(pathFilter)||String.Equals(d.Path,pathFilter,StringComparison.OrdinalIgnoreCase)))
            capture.Baseline[d.Path+"|"+c.Index.ToString(CultureInfo.InvariantCulture)]=c.Value;}
        return capture;
    }
    public InputRef PollCapture(Capture capture) {
        if(capture==null||rescan)return null;
        InputRef best=null;double score=0;
        lock(sync){foreach(var d in devices.Values)foreach(var c in d.Controls.Values)if(c.Valid&&c.Button!=capture.Axis&&(String.IsNullOrEmpty(capture.PathFilter)||String.Equals(d.Path,capture.PathFilter,StringComparison.OrdinalIgnoreCase))){
            var r=new InputRef{Path=d.Path,DeviceName=d.Name,ControlName=c.Name,Index=c.Index,Axis=capture.Axis};
            double value;if(!capture.Baseline.TryGetValue(r.Key,out value)){capture.Baseline[r.Key]=c.Value;continue;}
            if(c.Button){if(c.PressTicks>capture.Started)return r;}
            else if(c.ChangeTicks>capture.Started){double delta=Math.Abs(c.Value-value);if(delta>=.10&&delta>score){best=r;score=delta;}}
        }}
        return best;
    }
    public void Dispose(){
        if(disposed)return;disposed=true;
        if(registered){var removals=Registrations(IntPtr.Zero,RIDEV_REMOVE);RegisterRawInputDevices(removals,(uint)removals.Length,(uint)Marshal.SizeOf(typeof(RawRegistration)));}
        lock(sync){foreach(var d in devices.Values)d.Dispose();devices.Clear();}
    }
}

// Small, local, versioned configuration. Raw device paths and data indices
// are retained, but a missing or changed device never silently binds another.
public sealed class HotasSettings {
    public readonly object Sync=new object();
    public static readonly string[] Actions={"Mute","Test","Gun","Missile","Bomb","SpeedBrake","ABAxis","MouseX","MouseY","MouseHold"};
    public readonly Dictionary<string,HotasInput.InputRef> Bindings=new Dictionary<string,HotasInput.InputRef>();
    public string Throttle="AUTO",Stick="AUTO",ThrottleInput="",StickInput="";
    public bool InputFallback=false,DetentEnabled=false,DetentIncreasing=true,MouseEnabled=false,MouseInvertY=false;
    public double Detent=0.8;
    static string Enc(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s??""));}
    static string Dec(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
    public HotasInput.InputRef Get(string key){lock(Sync){HotasInput.InputRef r;return Bindings.TryGetValue(key,out r)?r.Clone():null;}}
    public void Set(string key,HotasInput.InputRef r){lock(Sync){if(r==null)Bindings.Remove(key);else Bindings[key]=r.Clone();if(key=="ABAxis")DetentEnabled=false;}}
    public void Load(string path){
        if(!File.Exists(path))return;
        lock(Sync){foreach(string line in File.ReadAllLines(path)){
            try{
                int i=line.IndexOf('=');if(i<=0)continue;string k=line.Substring(0,i),v=line.Substring(i+1);
                if(k=="Throttle")Throttle=Dec(v);
                else if(k=="Stick")Stick=Dec(v);
                else if(k=="ThrottleInput")ThrottleInput=Dec(v);
                else if(k=="StickInput")StickInput=Dec(v);
                else if(k=="MouseEnabled")MouseEnabled=v=="1";
                else if(k=="MouseInvertY")MouseInvertY=v=="1";
                else if(k=="InputFallback")InputFallback=v=="1";
                else if(k=="DetentEnabled")DetentEnabled=v=="1";
                else if(k=="DetentIncreasing")DetentIncreasing=v=="1";
                else if(k=="Detent"){double d;if(Double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&d>=0&&d<=1)Detent=d;}
                else if(Array.IndexOf(Actions,k)>=0){
                    string[] fields=v.Split('|');ushort index;
                    if(fields.Length==5&&UInt16.TryParse(fields[3],out index))Bindings[k]=new HotasInput.InputRef{Path=Dec(fields[0]),DeviceName=Dec(fields[1]),ControlName=Dec(fields[2]),Index=index,Axis=fields[4]=="1"};
                }
            }catch{}
        }if(!Bindings.ContainsKey("ABAxis")||!Bindings["ABAxis"].Axis)DetentEnabled=false;}
    }
    public void Save(string path){
        var lines=new List<string>();
        lock(Sync){
            lines.Add("# HOTAS bindings v1 (local device paths)");
            lines.Add("Throttle="+Enc(Throttle));lines.Add("Stick="+Enc(Stick));
            lines.Add("ThrottleInput="+Enc(ThrottleInput));lines.Add("StickInput="+Enc(StickInput));
            lines.Add("MouseEnabled="+(MouseEnabled?"1":"0"));lines.Add("MouseInvertY="+(MouseInvertY?"1":"0"));
            lines.Add("InputFallback="+(InputFallback?"1":"0"));lines.Add("DetentEnabled="+(DetentEnabled?"1":"0"));
            lines.Add("DetentIncreasing="+(DetentIncreasing?"1":"0"));lines.Add("Detent="+Detent.ToString("R",CultureInfo.InvariantCulture));
            foreach(var pair in Bindings){var r=pair.Value;lines.Add(pair.Key+"="+Enc(r.Path)+"|"+Enc(r.DeviceName)+"|"+Enc(r.ControlName)+"|"+r.Index+"|"+(r.Axis?"1":"0"));}
        }
        string temp=path+".tmp";File.WriteAllLines(temp,lines.ToArray());
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    public bool AxisGate(HotasInput input,bool previous,out bool configured){
        HotasInput.InputRef r;double threshold;bool increasing;
        lock(Sync){configured=DetentEnabled&&Bindings.TryGetValue("ABAxis",out r);if(!configured)return false;r=Bindings["ABAxis"].Clone();threshold=Detent;increasing=DetentIncreasing;}
        var value=input.Read(r);if(!value.Valid)return false;
        // A dead zone just past the physical stop keeps max dry power off.
        // On return to the detent the vibration is immediately disabled.
        double signed=increasing?value.Value-threshold:threshold-value.Value;
        return signed > (previous ? .003 : .008);
    }
}
