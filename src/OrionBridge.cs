using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("BMS Orion Vibration Bridge")]
[assembly: System.Reflection.AssemblyVersion("0.6.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.6.4.0")]

public static class OrionBmsBridge {
    [StructLayout(LayoutKind.Sequential)]
    struct IFACE {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CAPS {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
            NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices, NumberFeatureButtonCaps,
            NumberFeatureValueCaps, NumberFeatureDataIndices;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ATTR {
        public int Size;
        public ushort VendorID, ProductID, VersionNumber;
    }
    public sealed class Device {
        public string Path, Name;
        public int Vendor, Pid, Revision, ReportLength, UsagePage, Usage;
        // USB PID is NEVER a compatibility rule. It is recorded only as part of
        // the identity confirmed on this PC, so changing hardware requires re-test.
        public int Role {
            get {
                if(Vendor!=0x4098 || ReportLength!=14 || UsagePage!=1 || Usage!=4) return -1;
                return ModelRole(Name);
            }
        }
        public string Description { get {return String.IsNullOrEmpty(Name)?"Unidentified WINWING device":Name;} }
        public bool Supported {get{return Role>=0;}}
        // Preserve legacy identities; ViperAce must be physically re-tested for the new command.
        const string ViperAceProfileRevision="|ViperAce-B965-M17";
        public string Identity {get{return (Path??"").ToUpperInvariant()+"|"+(Name??"").ToUpperInvariant()+"|"+Vendor+"|"+Pid+"|"+Revision+"|"+ReportLength+"|"+UsagePage+"|"+Usage+"|"+Role+(ExperimentalViperAce?ViperAceProfileRevision:"");}}
        public override string ToString(){return Description;}
        static string NormalizedName(string name) {
            var normalized=new System.Text.StringBuilder();
            foreach(char c in (name??"").ToUpperInvariant())if(Char.IsLetterOrDigit(c))normalized.Append(c);
            return normalized.ToString();
        }
        // Only the reported ViperAce Metal 2 throttle family is a test candidate.
        // PID BF65 is observed hardware identity, not a compatibility rule.
        static bool ViperAceModel(string name) {
            string n=NormalizedName(name);
            return !n.Contains("FFB")&&!n.Contains("FORCEFEEDBACK")&&!n.Contains("URSA")&&
                (n.Contains("ORIONTHROTTLEBASEII")||n.Contains("ORION2THROTTLEBASE")||n.Contains("ORIONTHROTTLEBASE2"))&&
                n.Contains("VIPERACETHROTTLEGRIPMETAL2");
        }
        public bool ExperimentalViperAce {get{return Role==0&&ViperAceModel(Name);}}
        public int MaximumLevel {get{return ExperimentalViperAce?80:200;}}
        public static int ModelRole(string name) {
            string n=NormalizedName(name);
            // The product families below use different vendor command addresses.
            // Other grips / pedals / panels / URSA / FFB bases are not guessed.
            if(!n.Contains("ORION")||n.Contains("FFB")||n.Contains("FORCEFEEDBACK"))return -1;
            if(ViperAceModel(name))return 0;
            if(n.Contains("THROTTLE") && (n.Contains("15EXHANDLE")||n.Contains("15EHANDLE")||n.Contains("TGRIP15EX")||n.Contains("TGRIP15E")||n.Contains("F15EXGRIP")||n.Contains("F15EGRIP")))return 0;
            if(n.Contains("JOYSTICK") && (n.Contains("JGRIPF16")||n.Contains("JGRIP16")||n.Contains("F16EXGRIP")||n.Contains("F16GRIP")))return 1;
            return -1;
        }
    }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll", SetLastError=true)] [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetAttributes(SafeFileHandle h, ref ATTR a);
    [DllImport("hid.dll")] [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out CAPS c);
    [DllImport("hid.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] [return:MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetProductString(SafeFileHandle h,System.Text.StringBuilder text,int bytes);
    static Device Describe(SafeFileHandle h,string path) {
        ATTR a=new ATTR();a.Size=Marshal.SizeOf(typeof(ATTR));
        if(!HidD_GetAttributes(h,ref a)||a.VendorID!=0x4098)return null;
        var d=new Device{Path=path,Vendor=a.VendorID,Pid=a.ProductID,Revision=a.VersionNumber};
        var name=new System.Text.StringBuilder(256);
        if(HidD_GetProductString(h,name,name.Capacity*2))d.Name=name.ToString();
        IntPtr prep;
        if(HidD_GetPreparsedData(h,out prep)){
            try{CAPS cap;if(HidP_GetCaps(prep,out cap)==0x00110000){d.ReportLength=cap.OutputReportByteLength;d.UsagePage=cap.UsagePage;d.Usage=cap.Usage;}}
            finally{HidD_FreePreparsedData(prep);}
        }
        return d;
    }
    static void CheckIdentity(SafeFileHandle h,Device expected) {
        Device current=Describe(h,expected.Path);
        if(current==null||!current.Supported||!String.Equals(current.Identity,expected.Identity,StringComparison.Ordinal))
            throw new InvalidOperationException("Hardware identity or motor profile changed. Scan and test again; no report sent.");
    }


    [DllImport("setupapi.dll", SetLastError=true, CharSet=CharSet.Unicode)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr d, ref Guid g, uint i, ref IFACE data);
    [DllImport("setupapi.dll", SetLastError=true, CharSet=CharSet.Unicode)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr h, ref IFACE data, IntPtr detail, uint size, out uint required, IntPtr info);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
    [DllImport("kernel32.dll", SetLastError=true, CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool WriteFile(SafeFileHandle h, byte[] bytes, uint count, out uint written, IntPtr overlapped);

    public static Device[] Enumerate() {
        var devices = new List<Device>();
        Guid g;
        HidD_GetHidGuid(out g);
        IntPtr set=SetupDiGetClassDevs(ref g,IntPtr.Zero,IntPtr.Zero,0x12);
        if(set==new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try {
            for(uint i=0;;i++) {
                IFACE f=new IFACE();
                f.cbSize=Marshal.SizeOf(typeof(IFACE));
                if(!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref g,i,ref f)) {
                    int err=Marshal.GetLastWin32Error();
                    if(err==259) break;
                    throw new Win32Exception(err);
                }
                uint size;
                SetupDiGetDeviceInterfaceDetail(set,ref f,IntPtr.Zero,0,out size,IntPtr.Zero);
                if(size<8) continue;
                IntPtr detail=Marshal.AllocHGlobal((int)size);
                try {
                    Marshal.WriteInt32(detail,IntPtr.Size==8 ? 8 : 6);
                    if(!SetupDiGetDeviceInterfaceDetail(set,ref f,detail,size,out size,IntPtr.Zero)) continue;
                    string path=Marshal.PtrToStringUni(IntPtr.Add(detail,4));
                    if(String.IsNullOrEmpty(path) || path.IndexOf("vid_4098",StringComparison.OrdinalIgnoreCase)<0) continue;
                    using(SafeFileHandle h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                        if(h.IsInvalid) continue;
                        Device d=Describe(h,path);
                        if(d!=null)devices.Add(d);
                    }
                } finally { Marshal.FreeHGlobal(detail); }
            }
        } finally { SetupDiDestroyDeviceInfoList(set); }
        return devices.ToArray();
    }
    static byte[] BuildMotorReport(Device d, byte level) {
        if(d==null||!d.Supported||level>d.MaximumLevel)
            throw new ArgumentException("Unsupported motor or output level.");
        byte[] report=new byte[d.ReportLength];
        // Report ID 02; device-specific vibration command; zero means stop.
        report[0]=0x02;
        if(d.ExperimentalViperAce) {
            // ViperAce Metal 2: component 0xB965 (little endian), grip motor 17.
            // Experimental protocol parameters documented in EDUP-NHOE v0.18.1.
            // Keep the 14-byte report, level cap and explicit zero-output stop.
            report[1]=0x65; report[2]=0xB9; report[7]=0x11;
        } else {
            // Preserve the established F-15 throttle and F-16 joystick reports.
            report[1]=0x01;
            report[2]=(byte)(d.Role==0 ? 0xBF : 0x00);
        }
        report[5]=0x03; report[6]=0x49; report[8]=level;
        return report;
    }
    static void Motor(SafeFileHandle h, Device d, byte level) {
        byte[] report=BuildMotorReport(d,level);
        uint n;
        if(!WriteFile(h,report,(uint)report.Length,out n,IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if(n!=report.Length) throw new InvalidOperationException("Incomplete HID write.");
    }
    public static void Pulse(Device d) {
        if(d==null || !d.Supported) throw new ArgumentException("Unsupported device/output.");
        using(SafeFileHandle h=CreateFile(d.Path,0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
            if(h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            CheckIdentity(h,d);
            // Prove the zero-output command works before energizing a motor.
            Motor(h,d,0);
            try {
                for(int i=0;i<6;i++) { Motor(h,d,80); Thread.Sleep(65); }
            } finally {
                Motor(h,d,0);
                Thread.Sleep(40);
                Motor(h,d,0);
            }
        }
    }
    // Flight and IntelliVibe layout checked against the supplied BMS 4.38.2 headers.
    public const int EffectCount=11;
    public static readonly string[] EffectNames={
        "Engine RPM","Afterburner","Ground roll / bumps","Landing gear","Touchdown",
        "Speed brake","Aerodynamic buffet","G-force","Gunfire","Missile launch","Bomb release"
    };
    public static readonly string[] EffectKeys={
        "Engine","Afterburner","GroundRoll","Gear","Touchdown","SpeedBrake","Buffet","HighG","Gunfire","Missile","Bomb"
    };
    static int[,] Defaults() { return new int[,] {
        {24,100,48,53,80,48,0,0,100,100,80},
        {0,80,48,37,80,32,73,58,100,85,75}
    }; }
    public sealed class Profile {
        public readonly object Sync=new object();
        public readonly int[,] Levels=Defaults();
        public int Master=100,ThrottleGain=100,StickGain=100;
        public int AbRpm=88,AbNozzle=15,AbFuel=7500,AbRpmOnly=0,AbNozzleScale=1;
        public void Reset() {
            lock(Sync) {
                int[,] d=Defaults(); Array.Copy(d,Levels,d.Length);
                Master=ThrottleGain=StickGain=100; AbRpm=88; AbNozzle=15; AbFuel=7500; AbRpmOnly=0; AbNozzleScale=1;
            }
        }
        static int Value(Dictionary<string,int> values,string key,int old,int min,int max) {
            int v;
            return values.TryGetValue(key,out v) && v>=min && v<=max ? v:old;
        }
        public void Load(string path) {
            if(!File.Exists(path))return;
            var values=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in File.ReadAllLines(path)) {
                if(line.TrimStart().StartsWith("#"))continue;
                int eq=line.IndexOf('='),v;
                if(eq>0 && Int32.TryParse(line.Substring(eq+1).Trim(),out v))values[line.Substring(0,eq).Trim()]=v;
            }
            lock(Sync) {
                Master=Value(values,"Master",Master,0,100);
                ThrottleGain=Value(values,"ThrottleGain",ThrottleGain,0,100);
                StickGain=Value(values,"JoystickGain",StickGain,0,100);
                AbRpm=Value(values,"AB_RPM",AbRpm,60,110);
                AbNozzle=Value(values,"AB_Nozzle",AbNozzle,0,100);
                AbFuel=Value(values,"AB_Fuel",AbFuel,0,200000);
                AbRpmOnly=Value(values,"AB_RpmOnly",AbRpmOnly,0,1);
                AbNozzleScale=Value(values,"AB_NozzleScale",AbNozzleScale,1,100);
                if(AbNozzleScale!=1 && AbNozzleScale!=100)AbNozzleScale=1;
                for(int i=0;i<EffectCount;i++){
                    Levels[0,i]=Value(values,"Throttle_"+EffectKeys[i],Levels[0,i],0,100);
                    Levels[1,i]=Value(values,"Joystick_"+EffectKeys[i],Levels[1,i],0,100);
                }
            }
        }
        public void Save(string path) {
            var lines=new List<string>();
            lock(Sync) {
                lines.Add("# BMS Orion Vibration v0.6 - percent (0..100)");
                lines.Add("Master="+Master); lines.Add("ThrottleGain="+ThrottleGain);
                lines.Add("JoystickGain="+StickGain); lines.Add("AB_RPM="+AbRpm);
                lines.Add("AB_Nozzle="+AbNozzle); lines.Add("AB_Fuel="+AbFuel);
                lines.Add("AB_RpmOnly="+AbRpmOnly); lines.Add("AB_NozzleScale="+AbNozzleScale);
                for(int i=0;i<EffectCount;i++){
                    lines.Add("Throttle_"+EffectKeys[i]+"="+Levels[0,i]);
                    lines.Add("Joystick_"+EffectKeys[i]+"="+Levels[1,i]);
                }
            }
            string tmp=path+".tmp";
            File.WriteAllLines(tmp,lines.ToArray());
            if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        }
    }
    public sealed class EngineSample {
        public readonly double Rpm,Nozzle,Fuel,Rpm2,Nozzle2,Fuel2;
        public readonly DateTime When;
        public EngineSample(double r,double n,double f,double r2,double n2,double f2) {
            Rpm=r;Nozzle=n;Fuel=f;Rpm2=r2;Nozzle2=n2;Fuel2=f2;When=DateTime.Now;
        }
        public string Description {
            get { return String.Format(CultureInfo.InvariantCulture,"RPM {0:0.0}% | Nozzle {1:0.00} | Fuel {2:0} lb/h",Rpm,Nozzle,Fuel); }
        }
    }
    public sealed class State {
        public volatile bool Running,Stop,Muted;
        public volatile int TOutput,SOutput;
        public volatile EngineSample Sample;
        public long TestUntil,InputSuppressUntil;
        public volatile int TestTarget=2;
        public long Heartbeat;
        public volatile string Status="Ready",Devices="Not connected",Telemetry="",Events="",Error="",LogStatus="";
    }
    sealed class Output : IDisposable {
        readonly Device dev;
        SafeFileHandle handle;
        int previous = -1;
        long lastSent;
        public Output(Device d) {
            if(d==null||!d.Supported)throw new InvalidOperationException("Unverified motor interface.");
            dev=d; handle=CreateFile(d.Path,0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
            try {
                if(handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                CheckIdentity(handle,d);
                Motor(handle,dev,0);
            } catch { handle.Dispose(); throw; }
        }
        public int Limit(int n) {return Math.Max(0,Math.Min(dev.MaximumLevel,n));}
        public void Set(int n,long now) {
            n=Limit(n); // experimental ViperAce never exceeds the test pulse level
            if(n!=previous || now-lastSent >= 250) {
                Motor(handle,dev,(byte)n);
                previous=n; lastSent=now;
            }
        }
        public void Dispose() {
            if(handle==null) return;
            try {
                Motor(handle,dev,0); Thread.Sleep(40); Motor(handle,dev,0);
            } catch(Exception ex) {
                Debug.WriteLine("STOP report failed for "+dev.Description+": "+ex.Message);
            } finally { handle.Dispose(); handle=null; }
        }
    }
    sealed class MemoryReader : IDisposable {
        MemoryMappedFile m1,m2,m3;
        MemoryMappedViewAccessor v1,v2,v3;
        long lastVibeAttempt=-1000;
        public MemoryReader() {
            try {
                m1=MemoryMappedFile.OpenExisting("FalconSharedMemoryArea",MemoryMappedFileRights.Read);
                m2=MemoryMappedFile.OpenExisting("FalconSharedMemoryArea2",MemoryMappedFileRights.Read);
                v1=m1.CreateViewAccessor(0,1904,MemoryMappedFileAccess.Read);
                v2=m2.CreateViewAccessor(0,1032,MemoryMappedFileAccess.Read);
            } catch { Dispose(); throw; }
        }
        public int Version1 { get {return v1.ReadInt32(1900);} }
        public int Version2 { get {return v2.ReadInt32(76);} }
        public int Read(byte[] data) {
            if(v1.ReadArray<byte>(0,data,0,data.Length)!=data.Length) throw new IOException("Incomplete shared memory read.");
            return v2.ReadInt32(68);
        }
        public bool ReadVibe(byte[] data,long now) {
            if(v3==null && now-lastVibeAttempt>=1000) {
                lastVibeAttempt=now;
                try {
                    m3=MemoryMappedFile.OpenExisting("FalconIntellivibeSharedMemoryArea",MemoryMappedFileRights.Read);
                    v3=m3.CreateViewAccessor(0,21,MemoryMappedFileAccess.Read);
                } catch { CloseVibe(); }
            }
            if(v3==null)return false;
            try { return v3.ReadArray<byte>(0,data,0,data.Length)==data.Length; }
            catch { CloseVibe(); return false; }
        }
        public double Nozzle2 { get {return v2.ReadSingle(0);} }
        public double Rpm2 { get {return v2.ReadSingle(4);} }
        public double Fuel2 { get {return v2.ReadSingle(80);} }
        public double Bump { get {return v2.ReadSingle(1028);} }
        void CloseVibe() {
            if(v3!=null){v3.Dispose();v3=null;} if(m3!=null){m3.Dispose();m3=null;}
        }
        public void Dispose() {
            CloseVibe();
            if(v1!=null){v1.Dispose();v1=null;} if(v2!=null){v2.Dispose();v2=null;}
            if(m1!=null){m1.Dispose();m1=null;} if(m2!=null){m2.Dispose();m2=null;}
        }
    }
    static double Unit(double v) {
        if(Double.IsNaN(v)||Double.IsInfinity(v))return 0;
        return Math.Max(0,Math.Min(1,v));
    }
    static double F(byte[] data,int at) { return BitConverter.ToSingle(data,at); }
    static bool Range(double v,double min,double max) {
        return !Double.IsNaN(v)&&!Double.IsInfinity(v)&&v>=min&&v<=max;
    }
    static bool Different(byte[] a,byte[] b) {
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return true;
        return false;
    }
    static double Decay(long elapsed,int length) {
        return elapsed>=0 && elapsed<length ? 1.0-(double)elapsed/length : 0;
    }
    static double Wave(long ms,double hz) {
        return .72+.28*Math.Sin(ms*.001*hz*2.0*Math.PI);
    }
    static int CounterDelta(byte current,byte previous,int max) {
        int d=(current-previous+256)&255;
        return d>0 && d<=max ? d:0;
    }
    // BMS has no dedicated exported AB bit; RPM gate plus nozzle/fuel gates.
    // 0 disables either individual nozzle or fuel gate; lower release threshold prevents flutter.
    static bool Reheat(double rpm,double nozzle,double flow,int minRpm,int minNozzle,int minFuel,int mode,int nozzleScale,bool latched) {
        if(!Range(rpm,0,150)||rpm<minRpm-(latched?2:0))return false;
        if(mode==1)return true;
        nozzle*=nozzleScale;
        bool noz=minNozzle>0 && Range(nozzle,0,120) && nozzle>=minNozzle-(latched?3:0);
        bool ff=minFuel>0 && Range(flow,0,250000) && flow>=minFuel*(latched ? .83 : 1);
        return noz||ff;
    }
    static double MissileEnvelope(long age) {
        if(age<0||age>=950)return 0;
        if(age<180)return 1;
        return .9*(1-(age-180)/770.0);
    }
    static int Intensity(double[] factors,Profile profile,int dev) {
        double n=0;
        for(int i=0;i<EffectCount;i++)n=Math.Max(n,Unit(factors[i])*profile.Levels[dev,i]*2.0);
        return (int)Math.Round(Math.Min(200,n*profile.Master/100.0*(dev==0?profile.ThrottleGain:profile.StickGain)/100.0));
    }
    public static Device ChooseMotor(Device[] devices,int role,string selection) {
        if(String.IsNullOrEmpty(selection))return null;
        Device found=null;
        foreach(Device d in devices){
            if(d.Role!=role||!String.Equals(selection,d.Identity,StringComparison.Ordinal))continue;
            if(found!=null)return null;
            found=d;
        }
        return found;
    }
    public static void Run(Profile profile,State state,bool monitor,string logPath,HotasInput hotas,HotasSettings controls) {
        Output throttle=null,stick=null; MemoryReader map=null;
        StreamWriter log=null;long lastLog=-1000;int logRows=0;
        var watch=Stopwatch.StartNew();
        var data=new byte[236]; var old=new byte[236];
        var vibe=new byte[21]; var lastVibe=new byte[21]; var factors=new double[EffectCount];
        int prevTime=-1;
        long lastFresh=-10000,lastConnect=-1000,lastStatus=-1000,lastTouch=-10000,lastGear=-10000;
        long lastGun=-10000,lastMissile=-10000,lastBomb=-10000,lastAB=-10000;
        bool baseline=false,wasFlying=false,wasGround=false,movingBefore=false,vibeBaseline=false,abLatched=false;
        double previousGear=0; int aaEvents=0,agEvents=0,bombEvents=0,gunRounds=0;
        
        state.Running=true;state.Error="";state.Status="Connecting hardware...";state.Devices="Searching USB";
        state.Telemetry="";state.Events="";state.Sample=null;
        Interlocked.Exchange(ref state.TestUntil,0);
        try {
            try {
                log=new StreamWriter(logPath,false);log.AutoFlush=true;
                log.WriteLine("LocalTime,Live,Paused,AB,RPM,Nozzle,FuelFlow,RPM2,Nozzle2,FuelFlow2,ThrottleOutput,JoystickOutput");
                state.LogStatus="Logging AB-Telemetry.csv";
            } catch(Exception ex){state.LogStatus="Log unavailable: "+ex.Message;}
            if(!monitor) {
                Device[] motors=Enumerate();string tSelection,jSelection;
                lock(controls.Sync){tSelection=controls.Throttle;jSelection=controls.Stick;}
                Device tDevice=ChooseMotor(motors,0,tSelection),jDevice=ChooseMotor(motors,1,jSelection);
                if(tDevice!=null)throttle=new Output(tDevice);
                if(jDevice!=null)stick=new Output(jDevice);
                if(throttle==null && stick==null)
                    throw new InvalidOperationException("No tested motor saved or connected. Open Devices, choose, Test and save a motor, then Start.");
            }
            state.Devices=monitor?"Monitor only - no USB writes":
                "Throttle: "+(throttle!=null?"Connected":"Not found")+"   |   Joystick: "+(stick!=null?"Connected":"Not found");
            while(!state.Stop) {
                long now=watch.ElapsedMilliseconds;
                Interlocked.Exchange(ref state.Heartbeat,DateTime.UtcNow.Ticks);
                bool inputSuppressed=DateTime.UtcNow.Ticks<Interlocked.Read(ref state.InputSuppressUntil);
                if(map==null && now-lastConnect>=1000) {
                    lastConnect=now;
                    try { map=new MemoryReader(); baseline=false; prevTime=-1; lastFresh=-10000; }
                    catch(FileNotFoundException) {}
                    catch(Exception ex) {state.Status="Waiting for shared memory: "+ex.Message;}
                }
                string status="Waiting for BMS - enter the 3D cockpit";
                string telemetry=state.Telemetry;
                int t=0,j=0;
                if(map!=null) {
                    int v1=map.Version1,v2=map.Version2;
                    if(v1!=118 || v2!=24) {
                        status=String.Format("Waiting for compatible data: FD={0}, FD2={1} (expect 118/24)",v1,v2);
                        baseline=false;wasFlying=false;vibeBaseline=false;abLatched=false;
                    } else {
                        int clock=map.Read(data);
                        if(baseline && (Different(data,old)||clock!=prevTime))lastFresh=now;
                        if(!baseline)lastFresh=-10000;
                        Array.Copy(data,old,data.Length);prevTime=clock;baseline=true;
                        bool active=(BitConverter.ToUInt32(data,232)&0x80000000u)!=0;
                        bool ground=(BitConverter.ToUInt32(data,108)&0x10u)!=0;
                        bool iv=map.ReadVibe(vibe,now);
                        bool ivStopped=iv&&(vibe[13]!=0||vibe[14]!=0||vibe[15]==0||vibe[16]!=0||vibe[17]!=0||vibe[20]!=0);
                        double xdot=F(data,12),ydot=F(data,16),zDot=F(data,20),alpha=F(data,24),kias=F(data,52),g=F(data,60);
                        double nozzle=F(data,68),flow=F(data,80),rpm=F(data,84),gear=F(data,92),brake=F(data,96);
                        double rpm2=map.Rpm2,nozzle2=map.Nozzle2,flow2=map.Fuel2,bump=map.Bump;
                        bool plausible=Range(rpm,0,150)&&Range(kias,-50,2000)&&Range(g,-20,25)&&Range(alpha,-180,180)&&Range(gear,-.1,1.1)&&Range(brake,-.1,1.1)&&Range(xdot,-5000,5000)&&Range(ydot,-5000,5000)&&Range(zDot,-5000,5000);
                        bool live=active&&plausible&&!ivStopped&&now-lastFresh<=1800;
                        if(active && plausible) {
                            telemetry=String.Format(CultureInfo.InvariantCulture,
                                "RPM {0:0.0}% | Nozzle {1:0.00} | Fuel {2:0} lb/h | KIAS {3:0} | G {4:0.0}",
                                rpm,nozzle,flow,kias,g);
                            if(rpm2>20)telemetry+=String.Format(CultureInfo.InvariantCulture," | Eng2 {0:0.0}% / {1:0.00} / {2:0}",rpm2,nozzle2,flow2);
                            if(live)state.Sample=new EngineSample(rpm,nozzle,flow,rpm2,nozzle2,flow2);
                        }
                        if(live) {
                            double groundSpeed=Math.Sqrt(xdot*xdot+ydot*ydot)*.592484;
                            if(!wasFlying) {
                                wasGround=ground;previousGear=gear;movingBefore=false;
                                lastTouch=lastGear=lastGun=lastMissile=lastBomb=lastAB=-10000;
                                vibeBaseline=false;abLatched=false;
                            }
                            bool movement=gear>.025&&gear<.975;
                            if(wasFlying&&!wasGround&&ground&&groundSpeed>35)lastTouch=now;
                            if(wasFlying&&movingBefore&&!movement&&Math.Abs(gear-previousGear)<.3)lastGear=now;
                            wasGround=ground;previousGear=gear;movingBefore=movement;wasFlying=true;
                            double rr=Math.Max(rpm,Range(rpm2,0,150)?rpm2:0);
                            bool ab,axisConfigured;
                            bool detent=controls.AxisGate(hotas,abLatched,out axisConfigured);
                            lock(profile.Sync) {
                                if(axisConfigured){
                                    // Calibrated physical detent plus a running engine: requested AB,
                                    // not a claim that the real simulated burner has ignited.
                                    ab=detent && !inputSuppressed && rr>=Math.Max(60,profile.AbRpm-5);
                                }else{
                                    ab=Reheat(rpm,nozzle,flow,profile.AbRpm,profile.AbNozzle,profile.AbFuel,profile.AbRpmOnly,profile.AbNozzleScale,abLatched)||
                                       Reheat(rpm2,nozzle2,flow2,profile.AbRpm,profile.AbNozzle,profile.AbFuel,profile.AbRpmOnly,profile.AbNozzleScale,abLatched);
                                }
                            }
                            if(ab&&!abLatched)lastAB=now;
                            abLatched=ab;
                            if(iv) {
                                if(vibeBaseline) {
                                    int aa=CounterDelta(vibe[0],lastVibe[0],16);
                                    int ag=CounterDelta(vibe[1],lastVibe[1],16);
                                    int bombs=CounterDelta(vibe[2],lastVibe[2],16);
                                    int rounds=CounterDelta(vibe[5],lastVibe[5],100);
                                    if(aa+ag>0){lastMissile=now;aaEvents+=aa;agEvents+=ag;}
                                    if(bombs>0){lastBomb=now;bombEvents+=bombs;}
                                    if(rounds>0){lastGun=now;gunRounds+=rounds;}
                                }
                                if(vibe[12]!=0)lastGun=now;
                                Array.Copy(vibe,lastVibe,vibe.Length);vibeBaseline=true;
                            } else {vibeBaseline=false;lastGun=lastMissile=lastBomb=-10000;}
                            factors[0]=rr>20?Unit((rr-20)/85)*Wave(now,12):0;
                            factors[1]=ab?(now-lastAB<250?1:.90+.10*Math.Sin(now*.001*6*2*Math.PI)):0;
                            factors[2]=ground&&groundSpeed>3?Math.Max(Unit(bump),.35*Unit(groundSpeed/110))*Wave(now,15):0;
                            factors[3]=movement?Wave(now,7):Decay(now-lastGear,350);
                            factors[4]=Decay(now-lastTouch,600);
                            factors[5]=!ground?Unit(brake)*Unit(kias/350)*Wave(now,11):0;
                            factors[6]=!ground?Math.Max(Unit((alpha-12)/12),Unit((Math.Abs(g-1)-3)/5))*Wave(now,13):0;
                            factors[7]=!ground?Unit((Math.Abs(g-1)-3)/5)*Wave(now,8):0;
                            factors[8]=now-lastGun<=160 ? .85+.15*Math.Sin(now*.001*10*2*Math.PI):0;
                            factors[9]=MissileEnvelope(now-lastMissile);
                            factors[10]=Decay(now-lastBomb,480);
                            lock(profile.Sync){t=Intensity(factors,profile,0);j=Intensity(factors,profile,1);}
                            if(state.Muted||monitor){t=j=0;}
                            status="LIVE - "+(ground?"GROUND":"AIR")+" | IntelliVibe "+(iv?"CONNECTED":"NOT FOUND")+" | AB "+(ab?"ON":"OFF")+(axisConfigured?" (detent)":"");
                            state.Events=String.Format("Gun: {0} | Rounds: {1} | AA: {2} | AG: {3} | Bombs: {4}",
                                factors[8]>0?"FIRING":"IDLE",gunRounds,aaEvents,agEvents,bombEvents);
                        } else {
                            wasFlying=false;vibeBaseline=false;abLatched=false;
                            status=!active?"BMS open - waiting for 3D cockpit":ivStopped?"BMS PAUSED / FROZEN - motors off (last values retained)":!plausible?"Invalid telemetry - inhibited":"No fresh flight data - motors off";
                        }
                        if(log!=null && active && plausible && now-lastLog>=500 && logRows<36000) {
                            try {
                                log.WriteLine(String.Format(CultureInfo.InvariantCulture,
                                    "{0:yyyy-MM-dd HH:mm:ss.fff},{1},{2},{3},{4:F3},{5:F3},{6:F1},{7:F3},{8:F3},{9:F1},{10},{11}",
                                    DateTime.Now,live?1:0,ivStopped?1:0,abLatched?1:0,rpm,nozzle,flow,rpm2,nozzle2,flow2,t,j));
                                lastLog=now;logRows++;
                            } catch {try{log.Dispose();}catch{} log=null;state.LogStatus="Telemetry logging failed";}
                        }
                        if(now-lastFresh>6000 && baseline && now-lastConnect>6000){map.Dispose();map=null;baseline=false;}
                    }
                }
                bool testing=Interlocked.Read(ref state.TestUntil)>DateTime.UtcNow.Ticks;
                if(testing && !state.Muted && !monitor) {
                    lock(profile.Sync) {
                        t=(int)Math.Round(profile.Levels[0,1]*2.0*profile.Master/100.0*profile.ThrottleGain/100.0);
                        j=(int)Math.Round(profile.Levels[1,1]*2.0*profile.Master/100.0*profile.StickGain/100.0);
                    }
                    int target=state.TestTarget;
                    if(target==0){t=60;j=0;}else if(target==1){t=0;j=60;}
                    status=target==0?"TEST THROTTLE - brief pulse":target==1?"TEST JOYSTICK - brief pulse":"TEST AB - manual vibration pulse";
                }
                if(state.Muted||monitor){t=j=0;}
                if(throttle!=null){t=throttle.Limit(t);throttle.Set(t,now);}
                if(stick!=null){j=stick.Limit(j);stick.Set(j,now);}
                state.TOutput=throttle==null?0:(int)Math.Round(t/2.0);
                state.SOutput=stick==null?0:(int)Math.Round(j/2.0);
                if(now-lastStatus>=180) {
                    state.Status=status+(state.Muted?" | MUTED":"");
                    state.Telemetry=telemetry;lastStatus=now;
                }
                Thread.Sleep(25);
            }
        } catch(Exception ex) {
            state.Error=ex.GetBaseException().Message;
            
        } finally {
            if(throttle!=null)throttle.Dispose();
            if(stick!=null)stick.Dispose();
            if(map!=null)map.Dispose();
            if(log!=null)try{log.Dispose();}catch{}
            state.TOutput=state.SOutput=0;
            state.Status=String.IsNullOrEmpty(state.Error)?"Stopped":"Error: "+state.Error;
            state.Running=false;
        }
    }

    public sealed class MainWindow : Form {
        readonly Profile profile=new Profile();
        readonly State state=new State();
        readonly HotasInput hotas=new HotasInput();
        readonly HotasSettings controls=new HotasSettings();
        readonly string filePath,logPath,bindingsPath,devicePath;
        TabControl tabs;
        TabPage hotasTab;
        HotasPanel hotasPanel;
        EngineSample milSample;
        Label calibrationLabel;
        CheckBox rpmOnly,topmostToggle;
        Button captureMil,captureAb,testAb,openLogs;
        readonly bool monitor;
        readonly TrackBar[,] effectSliders = new TrackBar[2,EffectCount];
        readonly Label[,] effectValues = new Label[2,EffectCount];
        TrackBar master,throttle,stick;
        Label masterVal,throttleVal,stickVal,deviceLabel,statusLabel,telemetryLabel,eventLabel,outputT,outputS;
        ProgressBar tMeter,sMeter;
        Button startButton,stopButton,muteButton,saveButton,resetButton;
        NumericUpDown rpmInput,nozzleInput,fuelInput;
        System.Windows.Forms.Timer uiTimer;
        Thread worker;
        bool loading;
        readonly Color bg=Color.FromArgb(22,27,34),panel=Color.FromArgb(32,39,48),fg=Color.FromArgb(232,239,247),
                       secondary=Color.FromArgb(161,179,197),accent=Color.FromArgb(77,203,166);
        public MainWindow(string settingsPath,bool monitorOnly) {
            filePath=settingsPath;monitor=monitorOnly;
            logPath=Path.Combine(Path.GetDirectoryName(filePath),"AB-Telemetry.csv");
            bindingsPath=Path.Combine(Path.GetDirectoryName(filePath),"ABDetent.ini");
            devicePath=Path.Combine(Path.GetDirectoryName(filePath),"Devices.ini");
            Text="BMS Orion Vibration Bridge v"+typeof(OrionBmsBridge).Assembly.GetName().Version.ToString(3)+" Beta";
            try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            BackColor=bg;ForeColor=fg;
            Font=new Font("Segoe UI",10f);
            StartPosition=FormStartPosition.CenterScreen;
            ClientSize=new Size(990,850);
            MinimumSize=new Size(820,680);
            AutoScroll=false;
            profile.Load(filePath);controls.Load(File.Exists(bindingsPath)?bindingsPath:Path.Combine(Path.GetDirectoryName(filePath),"HotasBindings.ini"));controls.LoadDevices(devicePath);
            BuildUi(); LoadControls();
            uiTimer=new System.Windows.Forms.Timer();uiTimer.Interval=120;
            uiTimer.Tick+=delegate{
                RefreshState();
                if(hotasPanel!=null){
                    if(hotas.RescanRequested){hotasPanel.CancelCapture();hotas.Scan();hotasPanel.ReloadDevices();}
                    hotasPanel.Tick();
                }
            };uiTimer.Start();
            Activated+=delegate{RefreshState();Invalidate(true);};
            Resize+=delegate{if(WindowState!=FormWindowState.Minimized)RefreshState();};
            Shown+=delegate{
                hotas.Register(Handle);hotas.Scan();hotasPanel.ReloadDevices();
                if(monitor||hotasPanel.HasSavedMotor())StartWorker();else {tabs.SelectedTab=hotasTab;state.Status="Select and test your motors in Devices";}
            };
            FormClosing+=OnClosing;
        }
        protected override void WndProc(ref Message m){
            try{
                if(hotas!=null){
                    if(m.Msg==0x00FF)hotas.HandleMessage(m.LParam);
                    else if(m.Msg==0x00FE)hotas.RequestRescan();
                }
            }catch(Exception ex){if(hotas!=null)hotas.Error=ex.Message;}
            base.WndProc(ref m);
        }
        void SaveAll(){
            try {profile.Save(filePath);controls.Save(bindingsPath);MessageBox.Show(this,"Profile and optional AB calibration saved.","Orion bridge",MessageBoxButtons.OK,MessageBoxIcon.Information);}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Save error");}
        }
        Label MakeLabel(string value,Color color, float size=10f, bool bold=false) {
            return new Label {Text=value,ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(3),Dock=DockStyle.Fill};
        }
        Button MakeButton(string text,int width,Color back) {
            var b=new Button{Text=text,Width=width,Height=33,BackColor=back,ForeColor=fg,FlatStyle=FlatStyle.Flat,Margin=new Padding(0,0,8,0),Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.FromArgb(64,78,92);return b;
        }
        TrackBar MakeSlider() {
            return new TrackBar{Minimum=0,Maximum=100,TickStyle=TickStyle.None,SmallChange=1,LargeChange=5,
                AutoSize=false,Height=30,Dock=DockStyle.Fill,BackColor=panel,Margin=new Padding(0,2,0,2)};
        }
        void AddSliderCell(TableLayoutPanel parent,int col,int row,TrackBar slider,Label value) {
            var cell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),BackColor=panel};
            cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));cell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,49));
            value.TextAlign=ContentAlignment.MiddleRight;
            cell.Controls.Add(slider,0,0);cell.Controls.Add(value,1,0);parent.Controls.Add(cell,col,row);
        }
        NumericUpDown MakeNumber(int min,int max,int increment) {
            return new NumericUpDown{Minimum=min,Maximum=max,Increment=increment,Width=82,Height=28,
                BackColor=Color.FromArgb(44,53,65),ForeColor=fg,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(4,4,12,4)};
        }
        void BuildUi() {
            var root=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,MinimumSize=new Size(780,0),ColumnCount=1,RowCount=9,Padding=new Padding(22,12,22,12),BackColor=bg};
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,45));root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,58));root.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,68));root.RowStyles.Add(new RowStyle(SizeType.Absolute,420));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            tabs=new TabControl{Dock=DockStyle.Fill};
            var effectsTab=new TabPage("Vibration effects"){BackColor=bg,AutoScroll=true};
            hotasTab=new TabPage("Devices"){BackColor=bg};
            tabs.TabPages.Add(effectsTab);tabs.TabPages.Add(hotasTab);
            Controls.Add(tabs);effectsTab.Controls.Add(root);
            hotasPanel=new HotasPanel(hotas,controls,state,delegate{return worker!=null&&worker.IsAlive;},devicePath,bindingsPath,delegate{StartWorker();tabs.SelectedIndex=0;},monitor);
            hotasTab.Controls.Add(hotasPanel);
            root.Controls.Add(MakeLabel("ORION 2   /   BMS VIBRATION",fg,19,true),0,0);
            deviceLabel=MakeLabel("Connecting devices...",secondary,10,true);root.Controls.Add(deviceLabel,0,1);
            var stat=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,BackColor=panel,Margin=new Padding(0,0,0,7),Padding=new Padding(10,0,10,0)};
            stat.RowStyles.Add(new RowStyle(SizeType.Absolute,27));stat.RowStyles.Add(new RowStyle(SizeType.Percent,100));stat.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            statusLabel=MakeLabel("Waiting",accent,11,true);telemetryLabel=MakeLabel("",fg,9);
            stat.Controls.Add(statusLabel,0,0);stat.Controls.Add(telemetryLabel,0,1);root.Controls.Add(stat,0,2);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=new Padding(0)};
            startButton=MakeButton("Start",85,Color.FromArgb(38,109,88));
            stopButton=MakeButton("Stop",85,panel);muteButton=MakeButton("Mute",100,panel);
            saveButton=MakeButton("Save profile",123,panel);resetButton=MakeButton("Defaults",100,panel);
            startButton.Click+=delegate{StartWorker();};stopButton.Click+=delegate{state.Stop=true;};
            muteButton.Click+=delegate{state.Muted=!state.Muted;RefreshState();};
            saveButton.Click+=delegate{SaveAll();};
            resetButton.Click+=delegate{if(MessageBox.Show(this,"Restore all default intensities?","Orion bridge",MessageBoxButtons.YesNo)==DialogResult.Yes){profile.Reset();LoadControls();}};
            topmostToggle=new CheckBox{Text="Always on top",ForeColor=secondary,AutoSize=true,Margin=new Padding(8,7,0,0)};
            topmostToggle.CheckedChanged+=delegate{TopMost=topmostToggle.Checked;};
            buttons.Controls.AddRange(new Control[]{startButton,stopButton,muteButton,saveButton,resetButton,topmostToggle});root.Controls.Add(buttons,0,3);
            var gains=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,BackColor=panel,Margin=new Padding(0,0,0,9),Padding=new Padding(9,0,9,0)};
            for(int i=0;i<3;i++)gains.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333f));
            gains.RowStyles.Add(new RowStyle(SizeType.Absolute,24));gains.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            string[] names={"MASTER","THROTTLE GAIN","JOYSTICK GAIN"};
            master=MakeSlider();throttle=MakeSlider();stick=MakeSlider();
            masterVal=MakeLabel("",accent);throttleVal=MakeLabel("",accent);stickVal=MakeLabel("",accent);
            TrackBar[] bars={master,throttle,stick};Label[] labels={masterVal,throttleVal,stickVal};
            for(int i=0;i<3;i++){gains.Controls.Add(MakeLabel(names[i],secondary,9,true),i,0);AddSliderCell(gains,i,1,bars[i],labels[i]);}
            master.ValueChanged+=delegate{masterVal.Text=master.Value+"%";if(!loading)lock(profile.Sync){profile.Master=master.Value;}};
            throttle.ValueChanged+=delegate{throttleVal.Text=throttle.Value+"%";if(!loading)lock(profile.Sync){profile.ThrottleGain=throttle.Value;}};
            stick.ValueChanged+=delegate{stickVal.Text=stick.Value+"%";if(!loading)lock(profile.Sync){profile.StickGain=stick.Value;}};
            root.Controls.Add(gains,0,4);
            var effects=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=EffectCount+1,BackColor=panel,Padding=new Padding(10,0,10,0),Margin=new Padding(0,0,0,7)};
            effects.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,194));effects.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));effects.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            effects.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            effects.Controls.Add(MakeLabel("EFFECT",secondary,10,true),0,0);
            effects.Controls.Add(MakeLabel("THROTTLE",accent,10,true),1,0);
            effects.Controls.Add(MakeLabel("JOYSTICK",accent,10,true),2,0);
            for(int i=0;i<EffectCount;i++) {
                int n=i;effects.RowStyles.Add(new RowStyle(SizeType.Percent,100f/EffectCount));
                effects.Controls.Add(MakeLabel(EffectNames[i],fg,10,i>=8),0,i+1);
                for(int d=0;d<2;d++) {
                    int device=d;var bar=MakeSlider();var val=MakeLabel("",secondary,10,true);
                    effectSliders[d,i]=bar;effectValues[d,i]=val;
                    AddSliderCell(effects,d+1,i+1,bar,val);
                    bar.ValueChanged+=delegate{val.Text=bar.Value+"%";if(!loading)lock(profile.Sync){profile.Levels[device,n]=bar.Value;}};
                }
            }
            root.Controls.Add(effects,0,5);
            var advanced=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=panel,Margin=new Padding(0,0,0,5),Padding=new Padding(9,5,0,0)};
            var abHeading=MakeLabel("AB detection",secondary,9,true);abHeading.Dock=DockStyle.None;abHeading.Size=new Size(108,30);advanced.Controls.Add(abHeading);
            rpmInput=MakeNumber(60,110,1);nozzleInput=MakeNumber(0,100,1);fuelInput=MakeNumber(0,200000,500);
            string[] keys={"RPM %","Nozzle %","Fuel lb/h"};NumericUpDown[] num={rpmInput,nozzleInput,fuelInput};
            for(int i=0;i<3;i++){var l=MakeLabel(keys[i],secondary,9);l.Dock=DockStyle.None;l.Size=new Size(76,30);advanced.Controls.Add(l);advanced.Controls.Add(num[i]);}
            rpmInput.ValueChanged+=delegate{if(!loading)lock(profile.Sync){profile.AbRpm=(int)rpmInput.Value;}};
            nozzleInput.ValueChanged+=delegate{if(!loading)lock(profile.Sync){profile.AbNozzle=(int)nozzleInput.Value;}};
            fuelInput.ValueChanged+=delegate{if(!loading)lock(profile.Sync){profile.AbFuel=(int)fuelInput.Value;}};
            rpmOnly=new CheckBox{Text="RPM only",ForeColor=secondary,AutoSize=true,Margin=new Padding(6,7,0,0)};
            rpmOnly.CheckedChanged+=delegate{if(!loading)lock(profile.Sync){profile.AbRpmOnly=rpmOnly.Checked?1:0;}};
            advanced.Controls.Add(rpmOnly);
            root.Controls.Add(advanced,0,6);
            var cal=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,BackColor=panel,Padding=new Padding(9,3,9,3),Margin=new Padding(0,0,0,4)};
            cal.RowStyles.Add(new RowStyle(SizeType.Absolute,35));cal.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var cb=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};
            captureMil=MakeButton("Capture MIL",120,panel);captureAb=MakeButton("Capture AB",120,panel);
            testAb=MakeButton("Test AB",100,Color.FromArgb(38,109,88));openLogs=MakeButton("Open log folder",142,panel);
            captureMil.Click+=delegate{CaptureMil();};captureAb.Click+=delegate{CaptureAb();};
            testAb.Click+=delegate{if(state.Running&&!monitor&&!state.Muted){state.TestTarget=2;Interlocked.Exchange(ref state.TestUntil,DateTime.UtcNow.AddMilliseconds(850).Ticks);}};
            openLogs.Click+=delegate{try{Process.Start("explorer.exe",Path.GetDirectoryName(logPath));}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
            cb.Controls.AddRange(new Control[]{captureMil,captureAb,testAb,openLogs});
            calibrationLabel=MakeLabel("AB calibration: capture max dry power (MIL), then minimum afterburner (AB).",secondary,9);
            cal.Controls.Add(cb,0,0);cal.Controls.Add(calibrationLabel,0,1);root.Controls.Add(cal,0,7);
            var bottom=new TableLayoutPanel{ColumnCount=5,RowCount=1,Dock=DockStyle.Fill,Margin=new Padding(0)};
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,67));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,67));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,88));
            eventLabel=MakeLabel("",secondary,9);bottom.Controls.Add(eventLabel,0,0);
            outputT=MakeLabel("T 0%",accent,9,true);outputS=MakeLabel("J 0%",accent,9,true);
            tMeter=new ProgressBar{Minimum=0,Maximum=100,Height=14,Dock=DockStyle.Fill,Margin=new Padding(2,10,7,10)};
            sMeter=new ProgressBar{Minimum=0,Maximum=100,Height=14,Dock=DockStyle.Fill,Margin=new Padding(2,10,7,10)};
            bottom.Controls.Add(outputT,1,0);bottom.Controls.Add(tMeter,2,0);bottom.Controls.Add(outputS,3,0);bottom.Controls.Add(sMeter,4,0);
            root.Controls.Add(bottom,0,8);
        }
        void LoadControls() {
            loading=true;
            lock(profile.Sync) {
                master.Value=profile.Master;throttle.Value=profile.ThrottleGain;stick.Value=profile.StickGain;
                masterVal.Text=master.Value+"%";throttleVal.Text=throttle.Value+"%";stickVal.Text=stick.Value+"%";
                rpmInput.Value=profile.AbRpm;nozzleInput.Value=profile.AbNozzle;fuelInput.Value=profile.AbFuel;rpmOnly.Checked=profile.AbRpmOnly!=0;
                for(int d=0;d<2;d++)for(int i=0;i<EffectCount;i++) {
                    effectSliders[d,i].Value=profile.Levels[d,i];effectValues[d,i].Text=profile.Levels[d,i]+"%";
                }
            }
            loading=false;
        }
        void StartWorker() {
            if(worker!=null&&worker.IsAlive)return;
            if(hotasPanel!=null&&hotasPanel.TestBusy)return;
            if(!monitor && hotasPanel!=null&&!hotasPanel.HasSavedMotor()){tabs.SelectedTab=hotasTab;state.Status="Select and test at least one motor, then save";return;}
            state.Stop=false;state.Muted=false;state.Error="";state.Status="Starting...";
            worker=new Thread(delegate(){Run(profile,state,monitor,logPath,hotas,controls);});
            worker.IsBackground=true;worker.Start();RefreshState();
        }
        void RefreshState() {
            deviceLabel.Text=state.Devices;
            long hb=Interlocked.Read(ref state.Heartbeat);
            bool stalled=state.Running&&hb>0&&(DateTime.UtcNow.Ticks-hb)>TimeSpan.FromSeconds(3).Ticks;
            statusLabel.Text=(stalled?"USB / telemetry worker stalled - ":state.Status)+"  |  UI "+DateTime.Now.ToString("HH:mm:ss");
            statusLabel.ForeColor=state.Status.StartsWith("LIVE")?accent:state.Status.StartsWith("Error")?Color.Salmon:secondary;
            telemetryLabel.Text=state.Telemetry;
            eventLabel.Text=state.Events;
            outputT.Text="T "+state.TOutput+"%";outputS.Text="J "+state.SOutput+"%";
            tMeter.Value=Math.Max(0,Math.Min(100,state.TOutput));sMeter.Value=Math.Max(0,Math.Min(100,state.SOutput));
            bool busy=worker!=null&&worker.IsAlive;
            startButton.Enabled=!busy;stopButton.Enabled=busy&&!state.Stop;muteButton.Enabled=busy;
            muteButton.Text=state.Muted?"Unmute":"Mute";
            testAb.Enabled=busy&&!state.Muted&&!monitor&&!state.Stop;
            captureMil.Enabled=state.Sample!=null;
            captureAb.Enabled=state.Sample!=null&&milSample!=null;
        }
        void CaptureMil() {
            EngineSample sample=state.Sample;if(sample==null)return;
            milSample=sample;calibrationLabel.Text="MIL saved: "+sample.Description;
        }
        void CaptureAb() {
            EngineSample sample=state.Sample;if(sample==null||milSample==null)return;
            // Prefer engine 1 unless engine 2 shows the only clear change.
            double dryR=milSample.Rpm,dryN=milSample.Nozzle,dryF=milSample.Fuel;
            double wetR=sample.Rpm,wetN=sample.Nozzle,wetF=sample.Fuel;
            if(sample.Rpm2>70 && (wetF-dryF)<500 && sample.Fuel2-milSample.Fuel2>500) {
                dryR=milSample.Rpm2;dryN=milSample.Nozzle2;dryF=milSample.Fuel2;
                wetR=sample.Rpm2;wetN=sample.Nozzle2;wetF=sample.Fuel2;
            }
            if(!Range(dryR,60,150)||!Range(wetR,60,150)||!Range(dryN,0,120)||!Range(wetN,0,120)||!Range(dryF,0,250000)||!Range(wetF,0,250000)){
                calibrationLabel.Text="Invalid/low RPM sample. Repeat at MIL and AB.";return;
            }
            int scale=(dryN<=1.2&&wetN<=1.2&&wetN-dryN>=.03)?100:1;
            double nDelta=(wetN-dryN)*scale,fDelta=wetF-dryF,rDelta=wetR-dryR;
            bool nozzleGood=nDelta>=4,fuelGood=fDelta>=500;
            if(!nozzleGood&&!fuelGood&&rDelta<2){
                calibrationLabel.Text="AB and MIL samples are too similar. Repeat at distinctly different power settings.";return;
            }
            lock(profile.Sync) {
                profile.AbRpm=Math.Max(60,Math.Min(110,(int)Math.Floor(Math.Min(dryR,wetR)-3)));
                profile.AbNozzleScale=scale;
                profile.AbRpmOnly=0;
                // Prefer the more reliable nozzle gate when its difference is clear.
                profile.AbNozzle=nozzleGood?Math.Max(1,Math.Min(100,(int)Math.Round((dryN+wetN)*scale/2))):0;
                profile.AbFuel=!nozzleGood&&fuelGood?Math.Max(1,Math.Min(200000,(int)Math.Round((dryF+wetF)/2))):0;
                if(!nozzleGood&&!fuelGood){profile.AbRpmOnly=1;profile.AbRpm=Math.Max(60,Math.Min(110,(int)Math.Ceiling((dryR+wetR)/2)));}
            }
            LoadControls();
            calibrationLabel.Text="AB calibrated: "+sample.Description+" | Save profile to retain.";
        }
        void OnClosing(object sender,FormClosingEventArgs e) {
            state.Stop=true;
            if(hotasPanel!=null&&hotasPanel.TestBusy){e.Cancel=true;MessageBox.Show(this,"Wait for the motor test to finish. If vibration continues, disconnect the affected USB device.","Orion bridge");return;}
            if(worker!=null&&worker.IsAlive&&!worker.Join(2500)) {
                e.Cancel=true;
                MessageBox.Show(this,"Waiting for USB output to stop. If a motor continues, unplug its USB cable and then close the window.","Orion bridge");
                return;
            }
            uiTimer.Stop();hotas.Dispose();
        }
    }
    static void AssertCheck(bool condition,string name) {
        if(!condition)throw new InvalidOperationException("Self-test failed: "+name);
    }
    static void SelfTest() {
        var v=new Device{Path="test-viper",Name="WINCTRL Orion Throttle Base II + ViperAce Throttle Grip Metal 2",Vendor=0x4098,Pid=0xBF65,Revision=1,ReportLength=14,UsagePage=1,Usage=4};
        var t=new Device{Path="test-throttle",Name="WINCTRL Orion Throttle Base II + F15EX HANDLE L + F15EX HANDLE R",Vendor=0x4098,Pid=123,ReportLength=14,UsagePage=1,Usage=4};
        var j=new Device{Path="test-joystick",Name="WINCTRL Orion Joystick Base Metal 2 + JGRIP-F16",Vendor=0x4098,Pid=456,ReportLength=14,UsagePage=1,Usage=4};
        AssertCheck(v.Role==0&&v.ExperimentalViperAce&&v.MaximumLevel==80,"ViperAce candidate");
        AssertCheck(t.Role==0&&j.Role==1&&!t.ExperimentalViperAce&&t.MaximumLevel==200&&j.MaximumLevel==200,"legacy roles");
        AssertCheck(Device.ModelRole("WINCTRL Orion Throttle Base II + ViperAce Throttle Grip Metal")==-1,"older grip remains unsupported");
        AssertCheck(Device.ModelRole("WINCTRL ViperAce ICP")==-1&&Device.ModelRole("WINCTRL CarrierAce PTO 2")==-1&&Device.ModelRole("WINCTRL Orion Combat Rudder Pedals Metal")==-1,"input-only devices");
        AssertCheck(Device.ModelRole("WINCTRL Orion FFB Throttle Base II + ViperAce Throttle Grip Metal 2")==-1,"force feedback excluded");
        string identity=v.Identity;
        AssertCheck(identity.EndsWith("|ViperAce-B965-M17",StringComparison.Ordinal),"ViperAce command identity revision");
        string oldViperIdentity=identity.Substring(0,identity.LastIndexOf('|'));
        AssertCheck(ChooseMotor(new Device[]{v},0,oldViperIdentity)==null,"v0.6.2 ViperAce approval must not carry over");
        AssertCheck(!t.Identity.EndsWith("|ViperAce-B965-M17")&&!j.Identity.EndsWith("|ViperAce-B965-M17"),"legacy approval identity unchanged");
        AssertCheck(ChooseMotor(new Device[]{v},0,"")==null,"unapproved output blocked");
        AssertCheck(ChooseMotor(new Device[]{v},0,identity)==v,"explicit approved identity");
        AssertCheck(ChooseMotor(new Device[]{v,v},0,identity)==null,"ambiguous identity");
        v.Pid=0x1234;AssertCheck(v.Role==0&&ChooseMotor(new Device[]{v},0,identity)==null,"PID change requires test, not a compatibility rule");
        v.Pid=0xBF65;v.ReportLength=13;AssertCheck(v.Role==-1,"incorrect report length");
        v.ReportLength=14;v.Usage=5;AssertCheck(v.Role==-1,"incorrect HID usage");
        v.Usage=4;v.UsagePage=2;AssertCheck(v.Role==-1,"incorrect HID usage page");
        v.UsagePage=1;v.Vendor=0x1234;AssertCheck(v.Role==-1,"incorrect vendor");
        v.Vendor=0x4098;
        byte[] pulse=BuildMotorReport(v,80),stop=BuildMotorReport(v,0);
        byte[] expectedViperOn={0x02,0x65,0xB9,0,0,0x03,0x49,0x11,80,0,0,0,0,0};
        byte[] expectedViperOff={0x02,0x65,0xB9,0,0,0x03,0x49,0x11,0,0,0,0,0,0};
        AssertCheck(pulse.Length==14&&stop.Length==14&&!Different(pulse,expectedViperOn)&&!Different(stop,expectedViperOff),"ViperAce motor 17 pulse and stop");
        byte[] throttle=BuildMotorReport(t,200),joystick=BuildMotorReport(j,200);
        byte[] expectedThrottle={0x02,0x01,0xBF,0,0,0x03,0x49,0,200,0,0,0,0,0};
        byte[] expectedJoystick={0x02,0x01,0x00,0,0,0x03,0x49,0,200,0,0,0,0,0};
        AssertCheck(throttle.Length==14&&joystick.Length==14&&!Different(throttle,expectedThrottle)&&!Different(joystick,expectedJoystick),"legacy report profiles byte-for-byte unchanged");
        expectedThrottle[8]=0;expectedJoystick[8]=0;
        AssertCheck(!Different(BuildMotorReport(t,0),expectedThrottle)&&!Different(BuildMotorReport(j,0),expectedJoystick),"legacy stop reports unchanged");
        bool rejected=false;try{BuildMotorReport(v,81);}catch(ArgumentException){rejected=true;}
        AssertCheck(rejected,"experimental intensity ceiling");
        SettingsImport.SelfTest();
    }
    [STAThread]
    public static void Main(string[] args) {
        if(args.Length==2&&args[0]=="--selftest"){
            try{SelfTest();File.WriteAllText(args[1],"PASS: ViperAce B965 motor 17 pulse/stop reports, approval invalidation, legacy reports, intensity ceiling and settings import");Environment.ExitCode=0;}
            catch(Exception ex){try{File.WriteAllText(args[1],ex.ToString());}catch{}Environment.ExitCode=1;}
            return;
        }
        // Used by Setup when it replaces the separate ViperAce Test application.
        if(args.Length==1&&args[0]=="--import-settings"){
            try{SettingsImport.Run(SettingsImport.DefaultSource(),AppDomain.CurrentDomain.BaseDirectory);Environment.ExitCode=0;}
            catch(Exception){Environment.ExitCode=1;}
            return;
        }
        bool first;
        using(Mutex mutex=new Mutex(true,@"Local\BMSOrionVibrationBridge",out first)) {
            if(!first){MessageBox.Show("The Orion vibration bridge is already running.","Orion bridge");return;}
            try {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool monitor=Array.IndexOf(args,"--monitor")>=0;
                string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Profile.ini");
                Application.Run(new MainWindow(path,monitor));
            } catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Orion bridge error");}
            finally{mutex.ReleaseMutex();}
        }
    }
}
