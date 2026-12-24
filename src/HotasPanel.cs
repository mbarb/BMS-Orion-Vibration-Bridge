using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

// The only required setup is choosing and physically confirming each motor.
// No input or simulator button mappings are part of normal operation.
public sealed class HotasPanel : UserControl {
    readonly HotasInput input;
    readonly HotasSettings settings;
    readonly OrionBmsBridge.State state;
    readonly Func<bool> busy;
    readonly string devicePath,axisPath;
    readonly Action start;
    readonly bool monitor;
    readonly Color bg=Color.FromArgb(22,27,34),panel=Color.FromArgb(32,39,48),fg=Color.FromArgb(232,239,247),
        secondary=Color.FromArgb(161,179,197),accent=Color.FromArgb(77,203,166);
    readonly ComboBox[] choices={new ComboBox(),new ComboBox()};
    readonly Button[] tests=new Button[2];
    readonly Label[] verdicts=new Label[2];
    readonly string[] confirmed={"",""};
    readonly ListView detected=new ListView();
    Button scan,stop,save,learn,captureDetent,clearDetent,saveDetent;
    Label notice,detentLabel;
    CheckBox direction;
    HotasInput.Capture capture;
    DateTime deadline;
    OrionBmsBridge.Device[] motors=new OrionBmsBridge.Device[0];
    bool updating,testing,reloadPending,initialized;
    public bool TestBusy {get{return testing;}}
    sealed class Choice {
        public OrionBmsBridge.Device Device;
        public string Key,Text;
        public Choice(OrionBmsBridge.Device d,string k,string t){Device=d;Key=k;Text=t;}
        public override string ToString(){return Text;}
    }
    public HotasPanel(HotasInput inputReader,HotasSettings local,OrionBmsBridge.State status,Func<bool> workerBusy,string config,string abConfig,Action startWorker,bool monitorOnly){
        input=inputReader;settings=local;state=status;busy=workerBusy;devicePath=config;axisPath=abConfig;start=startWorker;monitor=monitorOnly;
        Dock=DockStyle.Fill;BackColor=bg;ForeColor=fg;Font=new Font("Segoe UI",10f);
        lock(settings.Sync){confirmed[0]=settings.Throttle;confirmed[1]=settings.Stick;}
        Build();
    }
    Label L(string text,Color color,bool bold=false,int size=10){
        return new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Margin=new Padding(5,1,5,1)};
    }
    Button B(string text,int width=130,bool primary=false){
        var b=new Button{Text=text,Width=width,Height=34,Margin=new Padding(4,3,4,3),FlatStyle=FlatStyle.Flat,ForeColor=fg,BackColor=primary?Color.FromArgb(38,109,88):panel,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=Color.FromArgb(63,80,96);return b;
    }
    void Build(){
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=bg};Controls.Add(scroll);
        var body=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=8,Padding=new Padding(20,14,20,16),BackColor=bg,MinimumSize=new Size(750,0)};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int h in new int[]{48,48,48,164,72,42,152,120})body.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        scroll.Controls.Add(body);
        body.Controls.Add(L("VIBRATION DEVICES",fg,true,19),0,0);
        body.Controls.Add(L("Choose your throttle and joystick, test each motor, then Save & Start. No button bindings required.",secondary),0,1);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};
        scan=B("Scan devices");stop=B("Stop bridge");save=B("Save & Start",160,true);
        scan.Click+=delegate{if(!testing){CancelCapture();input.Scan();ReloadDevices();}};
        stop.Click+=delegate{state.Stop=true;};
        save.Click+=delegate{SaveAndStart();};
        actions.Controls.AddRange(new Control[]{scan,stop,save});body.Controls.Add(actions,0,2);
        var roles=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=4,BackColor=panel,Padding=new Padding(10,4,10,4),Margin=new Padding(0,0,0,8)};
        roles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));roles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));roles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,142));
        for(int i=0;i<4;i++)roles.RowStyles.Add(new RowStyle(SizeType.Absolute,i%2==0?40:32));
        string[] labels={"Throttle","Joystick"};
        for(int i=0;i<2;i++){
            int role=i;int row=i*2;
            roles.Controls.Add(L(labels[i],fg,true),0,row);
            var cb=choices[i];cb.DropDownStyle=ComboBoxStyle.DropDownList;cb.Dock=DockStyle.Fill;cb.Margin=new Padding(4,8,4,3);
            cb.SelectedIndexChanged+=delegate{if(!updating){CancelCapture();RefreshVerdicts();}};
            roles.Controls.Add(cb,1,row);
            tests[i]=B("Test vibration",134);tests[i].Dock=DockStyle.Fill;tests[i].Click+=delegate{Test(role);};roles.Controls.Add(tests[i],2,row);
            verdicts[i]=L("Not tested",secondary);roles.Controls.Add(verdicts[i],1,row+1);roles.SetColumnSpan(verdicts[i],2);
        }
        body.Controls.Add(roles,0,3);
        notice=L("Close SimApp Pro before testing. If a motor keeps running, unplug that USB device.",accent,true,10);
        body.Controls.Add(notice,0,4);
        body.Controls.Add(L("OPTIONAL  /  AFTERBURNER DETENT",secondary,true),0,5);
        var ab=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(10,2,10,2),BackColor=panel,Margin=new Padding(0,0,0,8)};
        ab.RowStyles.Add(new RowStyle(SizeType.Absolute,32));ab.RowStyles.Add(new RowStyle(SizeType.Absolute,68));ab.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        detentLabel=L("Telemetry detection (default)",accent,true,10);ab.Controls.Add(detentLabel,0,0);
        var abControls=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,Margin=new Padding(0)};
        learn=B("Learn axis",110);captureDetent=B("Capture detent",125);clearDetent=B("Use telemetry",117);saveDetent=B("Save AB",80);
        direction=new CheckBox{Text="Forward = higher",AutoSize=true,ForeColor=fg,Margin=new Padding(6,10,4,0)};
        learn.Click+=delegate{Learn();};captureDetent.Click+=delegate{CaptureDetent();};
        clearDetent.Click+=delegate{CancelCapture();lock(settings.Sync)settings.DetentEnabled=false;SaveAb();notice.Text="Afterburner uses BMS telemetry.";};
        saveDetent.Click+=delegate{SaveAb();};
        direction.CheckedChanged+=delegate{if(!updating)lock(settings.Sync)settings.DetentIncreasing=direction.Checked;};
        lock(settings.Sync)direction.Checked=settings.DetentIncreasing;
        abControls.Controls.AddRange(new Control[]{learn,captureDetent,clearDetent,direction,saveDetent});ab.Controls.Add(abControls,0,1);
        ab.Controls.Add(L("Only needed if AB starts too early. Learn the main throttle axis, move to max dry and capture the physical detent.",secondary,false,9),0,2);
        body.Controls.Add(ab,0,6);
        detected.View=View.Details;detected.FullRowSelect=true;detected.Dock=DockStyle.Fill;detected.BackColor=panel;detected.ForeColor=fg;
        detected.Columns.Add("Detected WINWING / WINCTRL device",475);detected.Columns.Add("Motor profile / status",300);detected.ShowItemToolTips=true;
        body.Controls.Add(detected,0,7);
    }
    Choice Selected(int role){return choices[role].SelectedItem as Choice;}
    string SelectedKey(int role){var c=Selected(role);return c==null?"":c.Key;}
    OrionBmsBridge.Device SelectedDevice(int role){var c=Selected(role);return c==null?null:c.Device;}
    static string Suffix(string path){string[] p=path.Split('#');string id=p.Length>2?p[2]:path;return id.Length<=12?id:id.Substring(id.Length-12);}
    public bool HasSavedMotor(){
        string t,j;lock(settings.Sync){t=settings.Throttle;j=settings.Stick;}
        return OrionBmsBridge.ChooseMotor(motors,0,t)!=null||OrionBmsBridge.ChooseMotor(motors,1,j)!=null;
    }
    public void ReloadDevices(){
        if(testing){reloadPending=true;return;}
        string[] selection={initialized?SelectedKey(0):confirmed[0],initialized?SelectedKey(1):confirmed[1]};
        try{motors=OrionBmsBridge.Enumerate();}catch(Exception ex){motors=new OrionBmsBridge.Device[0];notice.Text="Device scan failed: "+ex.Message;}
        updating=true;
        try{
            detected.BeginUpdate();detected.Items.Clear();
            foreach(var d in motors){
                var row=new ListViewItem(d.Description);row.SubItems.Add(d.ExperimentalViperAce?"ViperAce Metal 2 - experimental motor 17":d.Role==0?"Orion F-15 throttle candidate":d.Role==1?"Orion F-16 stick candidate":"Unsupported / input-only");
                row.ToolTipText=String.Format("PID {0:X4}; output {1} bytes; usage {2:X4}:{3:X4}",d.Pid,d.ReportLength,d.UsagePage,d.Usage);
                detected.Items.Add(row);
            }
            detected.EndUpdate();
            for(int i=0;i<2;i++){
                var cb=choices[i];cb.BeginUpdate();cb.Items.Clear();cb.Items.Add(new Choice(null,"","None / disabled"));
                int match=-1,one=-1,count=0;
                foreach(var d in motors)if(d.Role==i){
                    int index=cb.Items.Add(new Choice(d,d.Identity,d.Description+" ["+Suffix(d.Path)+"]"));one=index;count++;
                    if(String.Equals(d.Identity,selection[i],StringComparison.Ordinal))match=index;
                }
                if(match<0&&!String.IsNullOrEmpty(selection[i]))match=cb.Items.Add(new Choice(null,selection[i],"Saved/selected device disconnected - select again"));
                if(match<0)match=!initialized&&!System.IO.File.Exists(devicePath)&&count==1?one:0;
                cb.SelectedIndex=match;cb.EndUpdate();
            }
            initialized=true;
            notice.Text=motors.Length==0?"No WINWING / WINCTRL device detected. Connect devices and scan.":"Select the motor(s), test vibration and confirm each result.";
        }finally{updating=false;}
        RefreshVerdicts();
    }
    bool Confirmed(int role){
        var device=SelectedDevice(role);return device!=null&&String.Equals(confirmed[role],device.Identity,StringComparison.Ordinal);
    }
    void RefreshVerdicts(){
        bool running=busy();
        for(int i=0;i<2;i++){
            bool selected=SelectedDevice(i)!=null,ok=Confirmed(i);
            choices[i].Enabled=!testing&&!running&&!monitor;
            tests[i].Enabled=selected&&!testing&&!running&&!monitor;
            verdicts[i].Text=ok?"Test confirmed - ready":selected?"Not tested - press Test vibration":String.IsNullOrEmpty(SelectedKey(i))?"Disabled":"Disconnected - select again";
            verdicts[i].ForeColor=ok?accent:secondary;
        }
        scan.Enabled=!testing&&!running;stop.Enabled=running&&!state.Stop;
        save.Enabled=!testing&&!running&&!monitor&&(Confirmed(0)||Confirmed(1))&&
            (String.IsNullOrEmpty(SelectedKey(0))||Confirmed(0))&&(String.IsNullOrEmpty(SelectedKey(1))||Confirmed(1));
        string s=state.Status;
        if(!testing&&s.StartsWith("Error"))notice.Text=s;
        learn.Enabled=!testing;captureDetent.Enabled=!testing&&input.Read(settings.GetAxis()).Valid;clearDetent.Enabled=saveDetent.Enabled=!testing;
    }
    void Test(int role){
        if(testing||busy()||monitor)return;
        var d=SelectedDevice(role);if(d==null)return;
        if(d.ExperimentalViperAce&&MessageBox.Show(this,
            "Experimental ViperAce Metal 2 motor test. The vendor protocol has not been verified.\n\nClose SimApp Pro first. This sends the dedicated ViperAce motor 17 pulse at a limited level. If vibration does not stop, unplug the throttle USB cable.\n\nContinue with this one test?",
            "ViperAce experimental test",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        CancelCapture();
        // An unsuccessful repeat test must not leave the old saved approval active.
        try{
            string t,j;lock(settings.Sync){t=settings.Throttle;j=settings.Stick;}
            if((role==0?t:j)==d.Identity){settings.SaveDevices(devicePath,role==0?"":t,role==1?"":j);}
        }catch(Exception ex){notice.Text="Could not revoke the previous motor approval: "+ex.Message;return;}
        confirmed[role]="";testing=true;RefreshVerdicts();
        notice.Text="Sending one brief, low-intensity vibration pulse...";
        var testThread=new Thread(delegate(){
            string error=null;
            try{OrionBmsBridge.Pulse(d);}catch(Exception ex){error=ex.GetBaseException().Message;}
            try{
                BeginInvoke((Action)delegate{
                    try{
                        if(error!=null){notice.Text="Test failed: "+error+". If vibration continues, disconnect USB.";return;}
                        var answer=MessageBox.Show(this,"Did you physically feel the vibration on the selected "+(role==0?"throttle":"joystick")+", and did it stop?\n\nChoose No if you did not feel it or if a motor is still running.","Confirm vibration test",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
                        if(answer==DialogResult.Yes){confirmed[role]=d.Identity;notice.Text="Motor confirmed. Test the other device or Save & Start.";}
                        else{notice.Text="Motor NOT enabled. If it is still running, unplug its USB cable. Check compatibility.";}
                    }finally{testing=false;if(reloadPending){reloadPending=false;ReloadDevices();}RefreshVerdicts();}
                });
            }catch{}
        });testThread.IsBackground=true;testThread.Start();
    }
    void SaveAndStart(){
        if(!save.Enabled)return;
        try{
            string t=SelectedKey(0),j=SelectedKey(1);
            // Disabled is explicit; never silently accept an untested device.
            if((t!=""&&!Confirmed(0))||(j!=""&&!Confirmed(1)))return;
            var oldAxis=settings.GetAxis();
            var chosenThrottle=SelectedDevice(0);
            if(oldAxis!=null&&chosenThrottle!=null&&!String.Equals(chosenThrottle.Path,oldAxis.Path,StringComparison.OrdinalIgnoreCase)){
                // Do not use a detent captured from a different motor/controller.
                settings.SetAxis(null);
            }
            settings.SaveDevices(devicePath,t,j);SaveAb();
            notice.Text="Motor selection saved. Starting the bridge.";
            start();
        }catch(Exception ex){notice.Text="Save failed: "+ex.Message;}
    }
    void Learn(){
        CancelCapture();
        var d=SelectedDevice(0);
        // Prefer the selected throttle collection. If there is no motor,
        // allow a separate throttle axis (e.g. another brand) for AB.
        capture=input.BeginCapture(true,d==null?null:d.Path);
        deadline=DateTime.UtcNow.AddSeconds(15);Interlocked.Exchange(ref state.InputSuppressUntil,deadline.Ticks);
        notice.Text="Move the main throttle axis substantially within 15 seconds.";
    }
    public void CancelCapture(){
        if(capture!=null){capture=null;Interlocked.Exchange(ref state.InputSuppressUntil,DateTime.UtcNow.AddSeconds(1).Ticks);}
    }
    void CaptureDetent(){
        var r=input.Read(settings.GetAxis());if(!r.Valid)return;
        lock(settings.Sync){settings.Detent=r.Value;settings.DetentEnabled=true;settings.DetentIncreasing=direction.Checked;}
        SaveAb();notice.Text="Physical AB detent saved. Check direction and test in BMS.";
    }
    void SaveAb(){try{settings.Save(axisPath);}catch(Exception ex){notice.Text="AB settings save failed: "+ex.Message;}}
    public void Tick(){
        if(capture!=null){
            if(DateTime.UtcNow>=deadline){CancelCapture();notice.Text="No axis movement detected. Try again.";}
            else{var axis=input.PollCapture(capture);if(axis!=null){CancelCapture();settings.SetAxis(axis);notice.Text="Axis learned. Move to the max dry detent and press Capture detent.";}}
        }
        var a=settings.GetAxis();var reading=input.Read(a);
        bool enabled;double detent;lock(settings.Sync){enabled=settings.DetentEnabled;detent=settings.Detent;}
        detentLabel.Text=(enabled?String.Format(CultureInfo.InvariantCulture,"Detent {0:0.0}% ",detent*100):"Telemetry detection ")+(a==null?"":(" | "+a.ControlName+": "+(reading.Valid?(reading.Value*100).ToString("0.0")+"%":"Waiting / offline")));
        RefreshVerdicts();
    }
}
