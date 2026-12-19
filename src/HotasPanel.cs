using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public sealed class HotasPanel : UserControl {
    readonly HotasInput input;
    readonly HotasSettings settings;
    readonly OrionBmsBridge.State state;
    readonly Func<bool> busy;
    readonly Action save;
    readonly bool monitor;
    readonly Color bg=Color.FromArgb(22,27,34), panel=Color.FromArgb(32,39,48), fg=Color.FromArgb(232,239,247),
        secondary=Color.FromArgb(161,179,197), accent=Color.FromArgb(77,203,166);
    readonly Dictionary<string,Label> bindingLabels=new Dictionary<string,Label>();
    readonly Dictionary<string,Label> liveLabels=new Dictionary<string,Label>();
    readonly ListView devices=new ListView();
    readonly ComboBox throttleInput=new ComboBox(),stickInput=new ComboBox(),throttleMotor=new ComboBox(),stickMotor=new ComboBox();
    Label notice,detentLabel;
    CheckBox fallback,detentIncreasing,mouseEnabled,mouseInvert;
    Button captureDetent,clearDetent,scan,testT,testJ;
    HotasInput.Capture capture;
    string captureKey;
    DateTime captureDeadline;
    bool updating;
    sealed class Choice {
        public string Key,Text;
        public Choice(string k,string t){Key=k;Text=t;}
        public override string ToString(){return Text;}
    }
    public HotasPanel(HotasInput h,HotasSettings p,OrionBmsBridge.State s,Func<bool> isBusy,Action saveSettings,bool monitorMode){
        input=h;settings=p;state=s;busy=isBusy;save=saveSettings;monitor=monitorMode;
        Dock=DockStyle.Fill;BackColor=bg;ForeColor=fg;Font=new Font("Segoe UI",9.5f);
        Build();ReloadDevices();RefreshLabels();
    }
    Label L(string text,Color color,bool bold=false,int size=10){
        return new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Margin=new Padding(5,1,5,1)};
    }
    Button B(string text,int width=100){
        var b=new Button{Text=text,Width=width,Height=30,Margin=new Padding(4,3,4,3),FlatStyle=FlatStyle.Flat,ForeColor=fg,BackColor=panel,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderColor=Color.FromArgb(63,80,96);return b;
    }
    TableLayoutPanel Table(int columns,int rows){
        var t=new TableLayoutPanel{ColumnCount=columns,RowCount=rows,Dock=DockStyle.Top,AutoSize=true,Margin=new Padding(0,0,0,8),Padding=new Padding(6),BackColor=panel};
        return t;
    }
    void AddRow(TableLayoutPanel t,int height){t.RowStyles.Add(new RowStyle(SizeType.Absolute,height));}
    void Build(){
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=bg};Controls.Add(scroll);
        var body=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=10,Padding=new Padding(18,12,18,14),BackColor=bg,MinimumSize=new Size(780,0)};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<10;i++)body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        scroll.Controls.Add(body);
        var heading=L("HOTAS DEVICE MANAGER",fg,true,17);heading.Height=35;body.Controls.Add(heading,0,0);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,4)};
        scan=B("Scan devices",120);scan.Click+=delegate{CancelCapture();input.Scan();ReloadDevices();};
        var identify=B("Identify device",125);identify.Click+=delegate{Begin("Identify",false);};
        var cancel=B("Cancel binding",115);cancel.Click+=delegate{CancelCapture();};
        var saveBtn=B("Save bindings",125);saveBtn.BackColor=Color.FromArgb(38,109,88);saveBtn.Click+=delegate{save();};
        buttons.Controls.AddRange(new Control[]{scan,identify,cancel,saveBtn});body.Controls.Add(buttons,0,1);
        devices.View=View.Details;devices.FullRowSelect=true;devices.MultiSelect=false;devices.Dock=DockStyle.Top;devices.Height=120;
        devices.BackColor=panel;devices.ForeColor=fg;devices.BorderStyle=BorderStyle.FixedSingle;
        devices.Columns.Add("Detected controller",435);devices.Columns.Add("Buttons",80);devices.Columns.Add("Axes",70);devices.Columns.Add("Input role",110);
        body.Controls.Add(devices,0,2);
        var roles=Table(4,3);
        roles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));roles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        roles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));roles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        AddRow(roles,36);AddRow(roles,36);AddRow(roles,36);
        SetupChoice(throttleInput);SetupChoice(stickInput);SetupChoice(throttleMotor);SetupChoice(stickMotor);
        roles.Controls.Add(L("Throttle input",secondary,true),0,0);roles.Controls.Add(throttleInput,1,0);roles.Controls.Add(L("Joystick input",secondary,true),2,0);roles.Controls.Add(stickInput,3,0);
        roles.Controls.Add(L("Throttle motor",secondary,true),0,1);roles.Controls.Add(throttleMotor,1,1);roles.Controls.Add(L("Joystick motor",secondary,true),2,1);roles.Controls.Add(stickMotor,3,1);
        throttleInput.SelectedIndexChanged+=delegate{if(!updating){lock(settings.Sync)settings.ThrottleInput=Selected(throttleInput);UpdateRoles();}};
        stickInput.SelectedIndexChanged+=delegate{if(!updating){lock(settings.Sync)settings.StickInput=Selected(stickInput);UpdateRoles();}};
        throttleMotor.SelectedIndexChanged+=delegate{if(!updating&&!busy())lock(settings.Sync)settings.Throttle=Selected(throttleMotor);};
        stickMotor.SelectedIndexChanged+=delegate{if(!updating&&!busy())lock(settings.Sync)settings.Stick=Selected(stickMotor);};
        testT=B("Test throttle motor",145);testJ=B("Test joystick motor",145);testT.Dock=testJ.Dock=DockStyle.Fill;
        testT.Click+=delegate{TestMotor(0);};testJ.Click+=delegate{TestMotor(1);};
        var motorHint=L("Only verified motor protocols are enabled. Stop the bridge to change outputs.",secondary);
        roles.Controls.Add(testT,0,2);roles.SetColumnSpan(testT,1);roles.Controls.Add(testJ,1,2);
        roles.Controls.Add(motorHint,2,2);roles.SetColumnSpan(motorHint,2);
        body.Controls.Add(roles,0,3);
        notice=L("Select a binding and press the desired control. Background input is captured locally.",accent,true,9);notice.Height=28;
        body.Controls.Add(notice,0,4);
        var bindings=Table(5,HotasSettings.Actions.Length+1);
        bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,156));bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,92));bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,86));bindings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,76));AddRow(bindings,30);
        bindings.Controls.Add(L("ACTION",secondary,true),0,0);bindings.Controls.Add(L("ASSIGNED CONTROL",secondary,true),1,0);bindings.Controls.Add(L("LIVE",secondary,true),2,0);
        string[] labels={"Mute / unmute","Test vibration","Gun trigger","Weapon release","Bomb release","Speed brake","Afterburner axis","Mouse X axis","Mouse Y axis","Mouse enable (hold)"};
        for(int i=0;i<HotasSettings.Actions.Length;i++){
            string key=HotasSettings.Actions[i];int row=i+1;bool axis=key=="ABAxis"||key=="MouseX"||key=="MouseY";AddRow(bindings,34);
            bindings.Controls.Add(L(labels[i],fg),0,row);
            var label=L("Not assigned",secondary);bindingLabels.Add(key,label);bindings.Controls.Add(label,1,row);
            var live=L("-",accent,true,9);liveLabels.Add(key,live);bindings.Controls.Add(live,2,row);
            var bind=B(axis?"Learn axis":"Bind",78);bind.Dock=DockStyle.Fill;bind.Click+=delegate{Begin(key,axis);};
            var clear=B("Clear",66);clear.Dock=DockStyle.Fill;clear.Click+=delegate{CancelCapture();settings.Set(key,null);RefreshLabels();notice.Text="Binding cleared. Save bindings to keep changes.";};
            bindings.Controls.Add(bind,3,row);bindings.Controls.Add(clear,4,row);
        }
        body.Controls.Add(bindings,0,5);
        var ab=Table(4,2);ab.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));ab.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,124));ab.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));ab.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        AddRow(ab,36);AddRow(ab,30);
        captureDetent=B("Capture detent",145);captureDetent.Click+=delegate{CaptureDetent();};
        clearDetent=B("Use telemetry",117);clearDetent.Click+=delegate{lock(settings.Sync)settings.DetentEnabled=false;RefreshLabels();notice.Text="AB telemetry detection selected.";};
        detentIncreasing=new CheckBox{Text="Forward = higher",AutoSize=true,ForeColor=fg,Dock=DockStyle.Fill};detentIncreasing.CheckedChanged+=delegate{if(!updating)lock(settings.Sync)settings.DetentIncreasing=detentIncreasing.Checked;};
        detentLabel=L("Telemetry AB detection",accent,true,9);
        ab.Controls.Add(captureDetent,0,0);ab.Controls.Add(clearDetent,1,0);ab.Controls.Add(detentIncreasing,2,0);ab.Controls.Add(detentLabel,3,0);
        var instructions=L("Learn AB axis; move throttle exactly to max dry / detent, then Capture detent. Set direction correctly.",secondary, false,9);ab.Controls.Add(instructions,0,1);ab.SetColumnSpan(instructions,4);
        body.Controls.Add(ab,0,6);
        fallback=new CheckBox{Text="Optional input feedback if IntelliVibe is missing (not confirmation of a fired weapon)",AutoSize=true,ForeColor=fg,Margin=new Padding(6),Dock=DockStyle.Top};
        fallback.CheckedChanged+=delegate{if(!updating)lock(settings.Sync)settings.InputFallback=fallback.Checked;};body.Controls.Add(fallback,0,7);
        var mouse=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,BackColor=panel,Margin=new Padding(0,2,0,0)};
        mouseEnabled=new CheckBox{Text="Enable optional mouse movement (only while assigned hold button is down)",ForeColor=fg,AutoSize=true,Margin=new Padding(7)};
        mouseInvert=new CheckBox{Text="Invert mouse Y",ForeColor=fg,AutoSize=true,Margin=new Padding(7)};
        mouseEnabled.CheckedChanged+=delegate{if(!updating)lock(settings.Sync)settings.MouseEnabled=mouseEnabled.Checked;};
        mouseInvert.CheckedChanged+=delegate{if(!updating)lock(settings.Sync)settings.MouseInvertY=mouseInvert.Checked;};mouse.Controls.Add(mouseEnabled);mouse.Controls.Add(mouseInvert);body.Controls.Add(mouse,0,8);
        var safe=L("Input recognition does not guarantee haptic output. Unknown controllers remain input-only; no firmware or BMS bindings are changed.",secondary,false,9);safe.Height=34;body.Controls.Add(safe,0,9);
    }
    void SetupChoice(ComboBox c){
        c.DropDownStyle=ComboBoxStyle.DropDownList;c.Dock=DockStyle.Fill;c.BackColor=panel;c.ForeColor=fg;c.Margin=new Padding(3,5,3,3);
    }
    static string Selected(ComboBox c){var x=c.SelectedItem as Choice;return x==null?"":x.Key;}
    static void SetChoices(ComboBox box,List<Choice> choices,string selected){
        box.BeginUpdate();try{box.Items.Clear();int index=-1;
            foreach(var x in choices){int i=box.Items.Add(x);if(String.Equals(x.Key,selected,StringComparison.OrdinalIgnoreCase))index=i;}
            if(index<0&&!String.IsNullOrEmpty(selected)){index=box.Items.Add(new Choice(selected,"Saved device - disconnected"));}
            box.SelectedIndex=index>=0?index:(box.Items.Count>0?0:-1);
        }finally{box.EndUpdate();}
    }
    public void ReloadDevices(){
        updating=true;
        try{
            var inputChoices=new List<Choice>();inputChoices.Add(new Choice("","Not assigned"));
            devices.BeginUpdate();devices.Items.Clear();
            foreach(var d in input.Devices()){
                var item=new ListViewItem(d.Name);item.SubItems.Add(d.Buttons.ToString());item.SubItems.Add(d.Axes.ToString());item.SubItems.Add("");item.Tag=d.Path;item.ToolTipText=d.Path;devices.Items.Add(item);
                inputChoices.Add(new Choice(d.Path,d.ToString()+" ["+ShortPath(d.Path)+"]"));
            }
            devices.EndUpdate();devices.ShowItemToolTips=true;
            var t=new List<Choice>{new Choice("AUTO","Auto (verified only)"),new Choice("NONE","Disabled")};
            var j=new List<Choice>{new Choice("AUTO","Auto (verified only)"),new Choice("NONE","Disabled")};
            try{foreach(var d in OrionBmsBridge.Enumerate()){
                if(!d.Supported)continue;
                if(d.Pid==0xBD64)t.Add(new Choice(d.Path,d.Description+" ["+ShortPath(d.Path)+"]"));
                if(d.Pid==0xBEA8)j.Add(new Choice(d.Path,d.Description+" ["+ShortPath(d.Path)+"]"));
            }}catch(Exception ex){notice.Text="Motor scan: "+ex.Message;}
            lock(settings.Sync){
                SetChoices(throttleInput,inputChoices,settings.ThrottleInput);SetChoices(stickInput,inputChoices,settings.StickInput);
                SetChoices(throttleMotor,t,settings.Throttle);SetChoices(stickMotor,j,settings.Stick);
                fallback.Checked=settings.InputFallback;detentIncreasing.Checked=settings.DetentIncreasing;mouseEnabled.Checked=settings.MouseEnabled;mouseInvert.Checked=settings.MouseInvertY;
            }
            UpdateRoles();RefreshLabels();
            if(!String.IsNullOrEmpty(input.Error))notice.Text=input.Error;
            else notice.Text=devices.Items.Count+" controller collection(s) detected. Unknown hardware is input-only.";
        }finally{updating=false;}
    }
    static string ShortPath(string path){string[] parts=path.Split('#');string id=parts.Length>2?parts[2]:path;return id.Length<=24?id:id.Substring(id.Length-24);}
    void UpdateRoles(){
        string t,j;lock(settings.Sync){t=settings.ThrottleInput;j=settings.StickInput;}
        foreach(ListViewItem item in devices.Items){
            string path=item.Tag as string;bool a=String.Equals(t,path,StringComparison.OrdinalIgnoreCase),b=String.Equals(j,path,StringComparison.OrdinalIgnoreCase);
            item.SubItems[3].Text=a&&b?"Both":a?"Throttle":b?"Joystick":"";
        }
    }
    void Begin(string key,bool axis){
        CancelCapture();captureKey=key;captureDeadline=DateTime.UtcNow.AddSeconds(15);
        string pathFilter="";
        lock(settings.Sync){if(key=="ABAxis")pathFilter=settings.ThrottleInput;else if(key=="MouseX"||key=="MouseY")pathFilter=settings.StickInput;}
        capture=input.BeginCapture(axis,pathFilter);
        Interlocked.Exchange(ref state.InputSuppressUntil,captureDeadline.Ticks);
        notice.Text=axis?(String.IsNullOrEmpty(pathFilter)?"Move the intended axis substantially within 15 seconds.":"Move the axis on the selected input device within 15 seconds."):"Press the intended controller button within 15 seconds.";
    }
    public void CancelCapture(){
        if(capture!=null){capture=null;captureKey=null;Interlocked.Exchange(ref state.InputSuppressUntil,DateTime.UtcNow.AddSeconds(1).Ticks);notice.Text="Binding cancelled.";}
    }
    void RefreshLabels(){
        foreach(string key in HotasSettings.Actions){
            var r=settings.Get(key);bindingLabels[key].Text=r==null?"Not assigned":r.Text;
            var value=input.Read(r);
            liveLabels[key].Text=r==null?"-":!value.Connected?"Offline":!value.Valid?"Waiting":r.Axis?(value.Value*100).ToString("0.0",CultureInfo.InvariantCulture)+"%":value.Pressed?"Pressed":"Released";
        }
        bool enabled,increasing;double valueAtDetent;lock(settings.Sync){enabled=settings.DetentEnabled;increasing=settings.DetentIncreasing;valueAtDetent=settings.Detent;}
        detentLabel.Text=enabled?String.Format(CultureInfo.InvariantCulture,"Detent {0:0.0}% | AB toward {1}",valueAtDetent*100,increasing?"higher":"lower"):"Telemetry AB detection";
        captureDetent.Enabled=settings.Get("ABAxis")!=null;
    }
    void CaptureDetent(){
        var reading=input.Read(settings.Get("ABAxis"));
        if(!reading.Valid){notice.Text="Move the learned throttle axis first; no valid input yet.";return;}
        lock(settings.Sync){settings.Detent=reading.Value;settings.DetentEnabled=true;settings.DetentIncreasing=detentIncreasing.Checked;}
        RefreshLabels();notice.Text="Detent calibrated. Check direction and save bindings.";
    }
    void TestMotor(int target){
        if(!busy()||monitor||state.Stop||state.Muted){notice.Text="Start and unmute the vibration bridge to test motors.";return;}
        state.TestTarget=target;Interlocked.Exchange(ref state.TestUntil,DateTime.UtcNow.AddMilliseconds(600).Ticks);notice.Text="Testing selected motor briefly.";
    }
    public void Tick(){
        throttleMotor.Enabled=stickMotor.Enabled=!busy()&&!monitor;
        testT.Enabled=testJ.Enabled=busy()&&!monitor&&!state.Stop&&!state.Muted;
        if(capture!=null){
            if(DateTime.UtcNow>=captureDeadline){CancelCapture();notice.Text="No movement detected. Try binding again.";}
            else {
                var found=input.PollCapture(capture);
                if(found!=null){
                    string key=captureKey;capture=null;captureKey=null;
                    Interlocked.Exchange(ref state.InputSuppressUntil,DateTime.UtcNow.AddSeconds(1).Ticks);
                    if(key=="Identify"){
                        foreach(ListViewItem item in devices.Items)if(String.Equals(item.Tag as string,found.Path,StringComparison.OrdinalIgnoreCase)){item.Selected=true;item.EnsureVisible();break;}
                        notice.Text="Identified: "+found.Text;
                    }else{
                        settings.Set(key,found);
                        notice.Text="Bound "+key+" to "+found.Text+". Save bindings to retain.";
                    }
                }
            }
        }
        RefreshLabels();
    }
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int dx,int dy,uint data,UIntPtr extra);
    static int MouseDelta(double v){double x=v*2-1;double a=Math.Abs(x);if(a<.16)return 0;return (int)Math.Round(Math.Sign(x)*Math.Pow((a-.16)/.84,1.7)*15);}
    public void TickMouse(){
        if(DateTime.UtcNow.Ticks<Interlocked.Read(ref state.InputSuppressUntil)||monitor)return;
        bool enable,invert;lock(settings.Sync){enable=settings.MouseEnabled;invert=settings.MouseInvertY;}
        if(!enable)return;
        var hold=input.Read(settings.Get("MouseHold"));if(!hold.Valid||!hold.Pressed||hold.PressTicks<=0)return;
        var x=input.Read(settings.Get("MouseX"));var y=input.Read(settings.Get("MouseY"));
        if(!x.Valid||!y.Valid)return;
        int dx=MouseDelta(x.Value),dy=MouseDelta(y.Value)*(invert?-1:1);
        if(dx!=0||dy!=0)mouse_event(1,dx,dy,0,UIntPtr.Zero);
    }
}
