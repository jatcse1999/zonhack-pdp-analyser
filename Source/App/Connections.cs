using static PDP.FieldsUI;
namespace PDP;
static class Theme{
 public static Color Ink=Color.FromArgb(22,48,66),Teal=Color.FromArgb(0,117,104),Slate=Color.FromArgb(78,102,123),Pale=Color.FromArgb(239,244,247),Line=Color.FromArgb(219,229,234),Rust=Color.FromArgb(172,61,39);
 public static Font F(float pt=10,bool bold=false)=>new("Segoe UI",pt,bold?FontStyle.Bold:FontStyle.Regular);
 public static Label L(Control p,string text,int x,int y,int w,int h=25,float pt=10,bool bold=false,Color? c=null){
    var a=new Label{Text=text,Bounds=new(x,y,w,h),Font=F(pt,bold),ForeColor=c??Ink,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};p.Controls.Add(a);return a;
 }
 public static Button B(Control p,string text,int x,int y,int w,int h,EventHandler run,bool primary=false){
    string glyph=text switch{
        "Save settings" or "Save project" or "Save selection" or "Save rules" or "Save & sync"=>"save",
        "Browse…" or "Browse" or "Reports"=>"folder","Copy email" or "Copy CHECK"=>"copy",
        "Test connections"=>"globe","Export CSV"=>"export","Connections"=>"settings",_=>""
    };
    var b=new ActionButton(text,glyph,primary?"primary":"",run){Bounds=new(x,y,w,h)};
    p.Controls.Add(b);return b;
 }
 public static Panel Card(Control p,int x,int y,int w,int h){
    var o=new Panel{Bounds=new(x,y,w,h),BackColor=Color.White};p.Controls.Add(o);return o;
 }
 public static void Base(Form f,string name,int w,int h){
    f.Text=name;f.Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath);
    f.StartPosition=FormStartPosition.CenterScreen;f.BackColor=Pale;f.Font=F();f.ClientSize=new(w,h);
    f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
    f.AutoScroll=true;
    f.Shown+=(_,_)=>{
        var area=Screen.FromControl(f).WorkingArea;
        if(f.Width>area.Width||f.Height>area.Height){
            f.Size=new Size(Math.Min(f.Width,area.Width),Math.Min(f.Height,area.Height));
            f.Location=new Point(area.X+(area.Width-f.Width)/2,area.Y+(area.Height-f.Height)/2);
        }
    };
 }
}
class Connections:Form {
 public Config Value;
 readonly TextBox sheet,key,task,users,ws,secret;
 readonly CheckBox notify,runs;readonly Label state,email;
 readonly Button test,save,testSend;bool checking;
 public Connections(Config c,string projectName=""){
    if(projectName=="")projectName=c.Brand;

    Theme.Base(this,"ZonHack   /   Project connections",764,664);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
    Value=c.Clone();if(projectName!="")Value.Brand=projectName;
    var g=Section(this,"Google Sheets","sheet",16,14,732,286);
    runs=StatusSwitch(g,"Run history",c.SaveRuns,456,13,257);
    (sheet,key,email)=Google(g,"Report spreadsheet  ·  Optional for local CSV",c.Sheet,c.Key);
    Theme.L(g,"Give this account Editor access to the report spreadsheet.",19,245,692,30,9.4f,false,Theme.Slate);
    key.TextChanged+=(_,_)=>Email();Email();
    var m=Section(this,"ClickUp","link",16,312,732,253);
    notify=StatusSwitch(m,"Completion reports",c.Notify,493,13,221);
    Caption(m,"Personal API token",19,57,327);Caption(m,"Task URL or ID for comments",371,57,335);
    secret=Input(m,"Personal API token","",c.Encrypted!=""?"Saved • leave blank to keep":"Enter your token",18,81,341,"key");secret.UseSystemPasswordChar=true;
    task=Input(m,"Task URL or ID",c.TaskId,"Paste a task link or ID",370,81,344,"link");
    Caption(m,"Workspace ID",19,132,125);Caption(m,"Member IDs for direct messages",259,132,449);
    ws=Input(m,"Workspace ID",c.Workspace,"Auto-detect from token/task",18,156,229,"brief");
    Theme.B(m,"Detect",151,130,96,26,async(_,_)=>await Detect());
    users=Input(m,"Member IDs",c.Members,"Separate multiple IDs with commas",258,156,456,"user");
    Theme.L(m,"Tokens stay on this Windows account.",19,202,500,39,9.4f,false,Theme.Slate);
    Theme.B(m,"Messages",555,204,159,36,(_,_)=>{
       using var form=new MessageEditor(new Project{Name=c.Brand!=""?c.Brand:"This project",C=Value});
       if(form.ShowDialog(this)==DialogResult.OK){Value.ReportTemplate=form.Value.ReportTemplate;Value.ApprovalTemplate=form.Value.ApprovalTemplate;}
    });
    state=Theme.L(this,"",19,567,726,36,9,false,Theme.Slate);LongHint(state);
    test=Theme.B(this,"Test connections",16,606,178,42,async(_,_)=>await Test());
    testSend=Theme.B(this,"Send test message",205,606,213,42,async(_,_)=>await SendTestMessage(projectName));
    CancelButton=Theme.B(this,"Cancel",473,606,106,42,(_,_)=>Close());
    save=Theme.B(this,"Save settings",589,606,159,42,async(_,_)=>{
       if(checking)return;checking=true;test.Enabled=save.Enabled=testSend.Enabled=false;
       try{
          Read();
          if(Value.UserIds().Length>0&&Value.Workspace==""){state.Text="Detecting ClickUp workspace…";await Api.TestClick(Value);ws.Text=Value.Workspace;}
          if(Value.Notify)Value.CheckNotify();
          checking=false;DialogResult=DialogResult.OK;
       }catch(Exception ex){Error(ex);}finally{checking=false;test.Enabled=save.Enabled=testSend.Enabled=true;}
    },true);
    FormClosing+=(_,a)=>a.Cancel=checking;
 }
 static CheckBox StatusSwitch(Control parent,string label,bool enabled,int x,int y,int w){
    var box=new CheckBox{Bounds=new(x,y,w,34),Appearance=Appearance.Button,FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleCenter,Checked=enabled,Font=Theme.F(9.5f,true),Cursor=Cursors.Hand,UseMnemonic=false};
    void PaintState(){box.Text=label+(box.Checked?" ON":" OFF");box.BackColor=box.Checked?Theme.Teal:Color.FromArgb(239,244,247);box.ForeColor=box.Checked?Color.White:Theme.Slate;box.FlatAppearance.BorderColor=Theme.Line;box.FlatAppearance.CheckedBackColor=Theme.Teal;box.FlatAppearance.MouseOverBackColor=box.Checked?Color.FromArgb(0,105,94):Color.FromArgb(225,239,236);}
    box.CheckedChanged+=(_,_)=>PaintState();PaintState();parent.Controls.Add(box);return box;
 }
 void Email(){
    if(Program.Test){email.Text="project-reports@example.invalid";return;}
    Value.Key=key.Text.Trim();
    try{email.Text=Api.Key(Value).Val("client_email");}catch{email.Text="Choose a service account JSON file to sync.";}
 }
 void Error(Exception ex){state.ForeColor=Theme.Rust;state.Text=Err(ex);}
 void Read(bool validateSheet=true){
    Value.SaveRuns=runs.Checked;Value.Sheet=sheet.Text.Trim();Value.Key=key.Text.Trim();Value.TaskId=task.Text.Trim();Value.Notify=notify.Checked;
    Value.Workspace=ws.Text.Trim();Value.Members=users.Text.Trim();
    if(secret.Text.Trim()!="")Value.Protect(secret.Text.Trim());
    if(validateSheet&&Value.Sheet!=""){Value.SheetId();Api.Key(Value);}
    if(Value.Notify)Value.CheckNotify(true);
    if(Value.TaskId!="")Value.TaskKey();
 }
 async Task SendTestMessage(string projectName){
    if(checking)return;checking=true;test.Enabled=save.Enabled=testSend.Enabled=false;
    try{
       Read(false);state.Text="Sending a ClickUp test message…";state.ForeColor=Theme.Slate;
       var cfg=Value.Clone();await Api.SendTest(cfg,projectName);
       Value.Workspace=ws.Text=cfg.Workspace;
       state.Text="Test message sent. Save settings, then Save project."+(notify.Checked?"":" Completion reports are OFF.");
       state.ForeColor=Theme.Teal;
    }catch(Exception ex){Error(ex);}finally{checking=false;test.Enabled=save.Enabled=testSend.Enabled=true;}
 }
 async Task Detect(){
    if(checking)return;checking=true;test.Enabled=save.Enabled=testSend.Enabled=false;
    try{
       Read();state.Text="Detecting ClickUp workspace…";
       var cfg=Value.Clone();
       if(cfg.UserIds().Length==0){
          if(cfg.Secret()=="")throw new Exception("Enter a ClickUp token first.");
          var teams=(await Api.Request("https://api.clickup.com/api/v2/team",cfg.Secret(),null,true))["teams"]?.AsArray()??new JsonArray();
          string target=cfg.TaskKey()==""?null:(await Api.Request("https://api.clickup.com/api/v2/task/"+cfg.TaskKey(),cfg.Secret(),null,true))["team_id"]?.ToString();
          var match=target!=null?teams.FirstOrDefault(t=>t["id"]?.ToString()==target):teams.Count==1?teams[0]:null;
          if(match==null)throw new Exception("Add a task from the intended workspace or enter its Workspace ID.");
          cfg.Workspace=match["id"].ToString();
       }else await Api.TestClick(cfg);
       ws.Text=Value.Workspace=cfg.Workspace;state.Text="Workspace detected. No message was sent.";state.ForeColor=Theme.Teal;
    }catch(Exception ex){Error(ex);}finally{checking=false;test.Enabled=save.Enabled=testSend.Enabled=true;}
 }
 async Task Test(){
    try{
        checking=true;test.Enabled=save.Enabled=testSend.Enabled=false;Read();state.ForeColor=Theme.Slate;state.Text="Checking read access…";
        var cfg=Value.Clone();var items=new List<string>();
        if(cfg.Sheet!="")items.Add("Google Sheets: "+await new Sheets(cfg).Init(false));
        if(cfg.Notify||cfg.TaskId!=""||cfg.UserIds().Length>0){await Api.TestClick(cfg);ws.Text=Value.Workspace=cfg.Workspace;items.Add("ClickUp access confirmed");}
        state.Text=items.Count>0?string.Join("  •  ",items):"Local mode. Paste a sheet URL or enable ClickUp to test a connection.";state.ForeColor=Theme.Teal;
    }catch(Exception ex){Error(ex);}finally{checking=false;test.Enabled=save.Enabled=testSend.Enabled=true;}
 }
}
