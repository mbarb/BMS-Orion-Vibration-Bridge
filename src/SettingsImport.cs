using System;
using System.Collections.Generic;
using System.IO;

// v0.6.2 and v0.6.3 were installed as a separate "ViperAce Test" application.
// Setup runs this once to bring the settings from that folder into the regular one.
// The most recently saved copy of each file wins, a replaced file is kept as a
// backup, and the old folder is never modified.
public static class SettingsImport {
    public const string OldProduct="BMS Orion Vibration Bridge ViperAce Test";
    public const string Marker="ViperAce-Test-import.txt";
    const string BackupSuffix=".before-import";
    static readonly string[] Files={"Profile.ini","Devices.ini","ABDetent.ini"};

    public static string DefaultSource() {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),OldProduct);
    }
    // A failed motor test clears the saved approval. Such a file has nothing to import
    // and must not replace motors that are already confirmed in the regular application.
    static bool HasMotor(string path) {
        foreach(string line in File.ReadAllLines(path)){
            int i=line.IndexOf('=');if(i<=0)continue;
            string key=line.Substring(0,i);
            if((key=="Throttle"||key=="Joystick")&&line.Substring(i+1).Trim().Length>0)return true;
        }
        return false;
    }
    public static string[] Run(string source,string target) {
        var imported=new List<string>();
        string marker=Path.Combine(target,Marker);
        if(File.Exists(marker)||!Directory.Exists(source))return imported.ToArray();
        if(String.Equals(Path.GetFullPath(source).TrimEnd('\\','/'),Path.GetFullPath(target).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase))return imported.ToArray();
        foreach(string name in Files){
            string from=Path.Combine(source,name),to=Path.Combine(target,name);
            if(!File.Exists(from)||(name=="Devices.ini"&&!HasMotor(from)))continue;
            if(File.Exists(to)){
                if(File.GetLastWriteTimeUtc(from)<=File.GetLastWriteTimeUtc(to))continue;
                File.Copy(to,to+BackupSuffix,true);
            }
            File.Copy(from,to,true);
            imported.Add(name);
        }
        File.WriteAllText(marker,"Settings checked in: "+source+Environment.NewLine+
            "Imported: "+(imported.Count==0?"none":String.Join(", ",imported.ToArray()))+Environment.NewLine);
        return imported.ToArray();
    }

    static void Check(bool condition,string name) {
        if(!condition)throw new InvalidOperationException("Self-test failed: settings import, "+name);
    }
    static void Put(string dir,string name,string text,int day) {
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,name);
        File.WriteAllText(path,text);File.SetLastWriteTimeUtc(path,new DateTime(2026,1,day,0,0,0,DateTimeKind.Utc));
    }
    public static void SelfTest() {
        string root=Path.Combine(Path.GetTempPath(),"OrionImportTest-"+Guid.NewGuid().ToString("N"));
        try{
            string old=Path.Combine(root,"old"),app=Path.Combine(root,"app");
            Directory.CreateDirectory(app);
            Check(Run(old,app).Length==0&&!File.Exists(Path.Combine(app,Marker)),"no test installation");

            Put(old,"Profile.ini","Master=40",5);Put(app,"Profile.ini","Master=90",2);
            Put(old,"ABDetent.ini","old",1);Put(app,"ABDetent.ini","app",3);
            Put(old,"Devices.ini","Throttle=QQ==\r\nJoystick=",5);
            Check(Run(old,app).Length==2,"imported file count");
            Check(File.ReadAllText(Path.Combine(app,"Profile.ini"))=="Master=40","newer file wins");
            Check(File.ReadAllText(Path.Combine(app,"Profile.ini"+BackupSuffix))=="Master=90","replaced file kept");
            Check(File.ReadAllText(Path.Combine(app,"ABDetent.ini"))=="app","older file ignored");
            Check(HasMotor(Path.Combine(app,"Devices.ini")),"missing file filled in");
            Check(File.ReadAllText(Path.Combine(old,"Profile.ini"))=="Master=40","old folder unchanged");

            Put(old,"Profile.ini","Master=10",9);
            Check(Run(old,app).Length==0&&File.ReadAllText(Path.Combine(app,"Profile.ini"))=="Master=40","runs only once");

            string second=Path.Combine(root,"second");
            Put(second,"Devices.ini","Throttle=QQ==\r\nJoystick=",1);
            Put(old,"Devices.ini","# local\r\nThrottle=\r\nJoystick=",9);
            Run(old,second);
            Check(HasMotor(Path.Combine(second,"Devices.ini")),"cleared approval does not replace confirmed motors");
        }finally{try{Directory.Delete(root,true);}catch{}}
    }
}
