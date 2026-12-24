using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Installer {
    const string Product="BMS Orion Vibration Bridge ViperAce Test";
    const string Version="0.6.3 beta";
    const string ExeName="BMS-Orion-Vibration.exe";
    const string RegPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BMSOrionVibrationViperAceTest";
    static string AppDir {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Product);}}
    static readonly string[] SourceNames = {"OrionBridge.cs","HotasInput.cs","HotasPanel.cs"};
    static readonly string[] EmbeddedSources = {"__ORIONBRIDGE_BASE64__","__HOTASINPUT_BASE64__","__HOTASPANEL_BASE64__"};
    static readonly string EmbeddedIcon = "__ICON_BASE64__";
    [STAThread]
    public static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(Array.IndexOf(args,"--uninstall")>=0){Uninstall();return;}
            if(MessageBox.Show("Install "+Product+" v"+Version+"?\n\nClose any earlier Orion bridge and SimAppPro before continuing.\n\nInstallation is for your current Windows user; no administrator access is required.",
                Product+" Setup",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            Install();
        } catch(Exception ex) {
            MessageBox.Show(ex.GetBaseException().Message,Product+" Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
    static string Q(string value){return "\""+value+"\"";}
    static string Compiler() {
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string c=Path.Combine(win,@"Microsoft.NET\Framework64\v4.0.30319\csc.exe");
        if(File.Exists(c))return c;
        c=Path.Combine(win,@"Microsoft.NET\Framework\v4.0.30319\csc.exe");
        if(File.Exists(c))return c;
        throw new FileNotFoundException("The built-in Windows .NET Framework C# compiler was not found.");
    }
    static void Install() {
        string dir=AppDir;
        Directory.CreateDirectory(dir);
        string exe=Path.Combine(dir,ExeName),next=Path.Combine(dir,"BMS-Orion-Vibration-new.exe"),old=Path.Combine(dir,"BMS-Orion-Vibration-old.exe");
        string log=Path.Combine(dir,"Setup-log.txt");
        string work=Path.Combine(Path.GetTempPath(),"OrionBridgeBuild-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        string icon=Path.Combine(work,"orion.ico");
        string sources="";
        for(int i=0;i<SourceNames.Length;i++){
            string source=Path.Combine(work,SourceNames[i]);
            File.WriteAllBytes(source,Convert.FromBase64String(EmbeddedSources[i]));
            sources+=" "+Q(source);
        }
        File.WriteAllBytes(icon,Convert.FromBase64String(EmbeddedIcon));
        if(File.Exists(next))File.Delete(next);
        var psi=new ProcessStartInfo(Compiler(),
            "/nologo /target:winexe /platform:anycpu /optimize+ /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /win32icon:"+Q(icon)+" /out:"+Q(next)+sources);
        psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;
        var logText=new StringBuilder();int code;
        using(var p=new Process()){
            p.StartInfo=psi;
            p.OutputDataReceived+=delegate(object x,DataReceivedEventArgs e){if(e.Data!=null)lock(logText){logText.AppendLine(e.Data);}};
            p.ErrorDataReceived+=delegate(object x,DataReceivedEventArgs e){if(e.Data!=null)lock(logText){logText.AppendLine(e.Data);}};
            p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
            p.WaitForExit(); p.WaitForExit();code=p.ExitCode;
        }
        try{File.WriteAllText(log,"Compiler exit code: "+code+Environment.NewLine+logText.ToString());}catch{}
        try{Directory.Delete(work,true);}catch{}
        if(code!=0||!File.Exists(next))throw new Exception("The application could not be compiled. Your previous installation was not replaced.\n\nSend the diagnostic file:\n"+log);
        string report=Path.Combine(dir,"Self-test.txt");
        if(File.Exists(report))File.Delete(report);
        using(var check=Process.Start(new ProcessStartInfo(next,"--selftest "+Q(report)){UseShellExecute=false,CreateNoWindow=true})){
            if(!check.WaitForExit(30000)){try{check.Kill();}catch{}throw new Exception("Application self-test timed out. No installation was replaced.");}
            if(check.ExitCode!=0||!File.Exists(report)||!File.ReadAllText(report).StartsWith("PASS:"))
                throw new Exception("Application self-test failed. No installation was replaced. Send: "+report);
        }
        if(File.Exists(old))File.Delete(old);
        if(File.Exists(exe)){
            try{File.Move(exe,old);}catch{throw new Exception("Close the existing Orion Vibration application, then run Setup again.");}
        }
        try { File.Move(next,exe); }
        catch {if(File.Exists(old)&&!File.Exists(exe))File.Move(old,exe);throw;}
        if(File.Exists(old))try{File.Delete(old);}catch{}
        // Retain existing Profile.ini automatically.
        string uninstall=Path.Combine(dir,"Uninstall.exe");
        // Do not introduce another uninstall entry if upgrading an Inno installation.
        string innoKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{C67F269C-B985-42C0-9A27-0A78308FF9CF}_is1";
        bool inno=false;
        using(var k=Registry.CurrentUser.OpenSubKey(innoKey,true)){
            if(k!=null&&File.Exists(Path.Combine(dir,"unins000.exe"))){
                inno=true;try{k.SetValue("DisplayVersion",Version);}catch{}
            }
        }
        if(!inno&&!String.Equals(Application.ExecutablePath,uninstall,StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath,uninstall,true);
        string programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Product);
        var issues=new List<string>();
        try{Directory.CreateDirectory(programs);}catch(Exception e){issues.Add(e.Message);}
        try{Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Product+".lnk"),exe,"",dir);}catch(Exception e){issues.Add("Desktop shortcut: "+e.Message);}
        try{Shortcut(Path.Combine(programs,Product+".lnk"),exe,"",dir);Shortcut(Path.Combine(programs,"Monitor Only.lnk"),exe,"--monitor",dir);if(!inno)Shortcut(Path.Combine(programs,"Uninstall.lnk"),uninstall,"--uninstall",dir);}catch(Exception e){issues.Add("Start Menu: "+e.Message);}
        try{
            if(!inno)using(var k=Registry.CurrentUser.CreateSubKey(RegPath)){
                k.SetValue("DisplayName",Product);k.SetValue("DisplayVersion",Version);
                k.SetValue("InstallLocation",dir);k.SetValue("DisplayIcon",exe);
                k.SetValue("UninstallString",Q(uninstall)+" --uninstall");
                k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);
            }
        }catch(Exception e){issues.Add("Windows uninstall registration: "+e.Message);}
        string message="Installation complete.\n\n"+exe;
        if(issues.Count>0)message+="\n\nOptional setup warnings:\n"+String.Join("\n",issues.ToArray());
        if(MessageBox.Show(message+"\n\nLaunch now?",Product+" Setup",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
            Process.Start(new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=true});
    }
    static void Uninstall(){
        if(MessageBox.Show("Remove "+Product+"?\n\nClose the app first. Your profile and telemetry log will be kept.",Product+" Uninstall",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        string dir=AppDir,exe=Path.Combine(dir,ExeName);
        if(File.Exists(exe))try{File.Delete(exe);}catch{throw new Exception("Close the application, then run Uninstall again.");}
        string desk=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Product+".lnk");
        string programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Product);
        try{if(File.Exists(desk))File.Delete(desk);}catch{}
        try{if(Directory.Exists(programs))Directory.Delete(programs,true);}catch{}
        foreach(string name in new string[]{"OrionBridge.cs","BMS-Orion-Vibration-new.exe","BMS-Orion-Vibration-old.exe"}){
            try{string p=Path.Combine(dir,name);if(File.Exists(p))File.Delete(p);}catch{}
        }
        try{Registry.CurrentUser.DeleteSubKeyTree(RegPath,false);}catch{}
        MessageBox.Show("The app and shortcuts have been removed.\n\nProfile, telemetry/log files and the uninstaller remain in:\n"+dir,Product+" Uninstall");
    }

    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink {}
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count,IntPtr findData,uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder name,int count);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string name);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder dir,int count);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string dir);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder args,int count);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
        void Resolve(IntPtr hwnd,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
    static void Shortcut(string linkPath,string target,string args,string dir){
        var obj=new ShellLink();
        try{
            IShellLinkW link=(IShellLinkW)obj;
            link.SetPath(target);link.SetArguments(args);link.SetWorkingDirectory(dir);link.SetDescription(Product);link.SetShowCmd(1);link.SetIconLocation(target,0);
            ((IPersistFile)obj).Save(linkPath,true);
        }finally{Marshal.FinalReleaseComObject(obj);}
    }
}
