using static PDP.Theme;
using static PDP.Art;
namespace PDP;
sealed class Dashboard:Form {
 readonly Vault db;
 readonly Session auth;
 readonly UpdateStrip update;
 bool installing;
 bool Allowed(string id)=>auth==null?Program.Test:auth.Allowed(id);
 readonly Engine engine;
 readonly NotifyIcon tray=new();
 readonly ContextMenuStrip moreMenu=new();
 readonly System.Windows.Forms.Timer timer=new(){Interval=15000};
 readonly Dictionary<string,Button> buttons=new();
 readonly Dictionary<string,Image> icons=new();
 readonly Label[] counts=new Label[4];
 readonly Label status,hint,blank;
 readonly DataGridView table;
 readonly TextBox search;
 readonly Panel host,body,header,commands;
 readonly ToolTip tips=new(){AutoPopDelay=20000};
 bool quitting,editing,drawing;
 int screen;
 string lastNotice="";
 string chosen="";
 Project Selected=>db.Projects.FirstOrDefault(p=>p.Id==chosen);
 Job SelectedJob=>table.CurrentRow?.Tag is ValueTuple<Project,Job> pair?pair.Item2:null;
 Color Surface=>db.Pc.Dark?Color.FromArgb(29,47,66):Color.White;
 Color LightInk=>db.Pc.Dark?Color.FromArgb(229,239,247):Ink;
 Color Secondary=>db.Pc.Dark?Color.FromArgb(181,202,223):Slate;
 Color Green=>db.Pc.Dark?Mint:Teal;
 void ThemeMode(){
    body.BackColor=db.Pc.Dark?Color.FromArgb(13,28,44):Color.FromArgb(242,246,250);
    void Style(Control parent){
       foreach(Control c in parent.Controls){
          if(c==header||c is Button||c==table)continue;
          if(c is Panel)c.BackColor=c is Pane&&c.Parent==body?body.BackColor:Surface;
          if(c is Label||c is TextBox){c.ForeColor=Secondary;c.BackColor=c==status?body.BackColor:Surface;}
          if(c is TextBox && c.Parent is EntryFrame){c.BackColor=db.Pc.Dark?Color.FromArgb(19,39,58):Color.White;c.ForeColor=LightInk;}
          if(c is Panel)Style(c);
       }
    }
    Style(body);
    var fills=new[]{Color.FromArgb(138,190,255),Mint,Color.FromArgb(204,176,255),Color.FromArgb(255,198,112)};
    var day=new[]{Color.FromArgb(47,90,156),Teal,Color.FromArgb(102,77,166),Color.FromArgb(180,102,11)};
    for(int i=0;i<4;i++)counts[i].ForeColor=(db.Pc.Dark?fills:day)[i];
    table.BackgroundColor=Surface;table.GridColor=db.Pc.Dark?Navy:Pale;
    table.DefaultCellStyle.ForeColor=LightInk;table.DefaultCellStyle.BackColor=Surface;
    table.DefaultCellStyle.SelectionBackColor=db.Pc.Dark?Color.FromArgb(30,82,89):Color.FromArgb(222,244,239);
    table.DefaultCellStyle.SelectionForeColor=LightInk;
    table.AlternatingRowsDefaultCellStyle.BackColor=db.Pc.Dark?Color.FromArgb(34,54,73):Color.FromArgb(249,251,253);
    table.ColumnHeadersDefaultCellStyle.BackColor=db.Pc.Dark?Navy:Pale;table.ColumnHeadersDefaultCellStyle.ForeColor=Secondary;
    table.ColumnHeadersDefaultCellStyle.SelectionBackColor=table.ColumnHeadersDefaultCellStyle.BackColor;
    table.ColumnHeadersDefaultCellStyle.SelectionForeColor=Secondary;
    blank.ForeColor=LightInk;
    body.Invalidate(true);
 }
 public Dashboard(Vault vault,bool hidden=false,Session account=null){
    if(!Program.Test)ClientLog.Mark("Dashboard constructor");auth=account;
    db=vault;engine=new(db);engine.Refresh=PaintStatus;
    engine.AccessCheck=async()=>{if(auth!=null)await auth.Call(new("me"));};
    Text="ZonHack PDP Analyser "+Updates.VersionText;Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath);
    StartPosition=FormStartPosition.CenterScreen;Font=F();BackColor=Pale;AutoScaleMode=AutoScaleMode.None;
    var area=Screen.FromPoint(Cursor.Position).WorkingArea;
    ClientSize=new(Math.Min(Px(1160),area.Width-38),Math.Min(Px(704),area.Height-68));
    MinimumSize=new(Math.Min(Px(850),area.Width),Math.Min(Px(515),area.Height));
    host=new Panel{Dock=DockStyle.Fill,AutoScroll=true};Controls.Add(host);
    body=new Panel{BackColor=Color.FromArgb(242,246,250)};host.Controls.Add(body);
    header=new Pane{BackColor=Navy,Sketch=(g,w,h)=>{
       Box(g,20,16,42,42,10,Teal);for(int i=0;i<3;i++)Box(g,29+i*8,40-i*6,6,9+i*6,2,i==2?Mint:Color.White);
    }};body.Controls.Add(header);
    update=new UpdateStrip(Program.UpdateFeed,InstallStartupUpdate);body.Controls.Add(update);
    var brand=LabelOf(header,"ZonHack",16,true,Color.White);
    var edition=LabelOf(header,"PDP ANALYSER    /    "+Updates.VersionText,8,true,Mint);
    Button Btn(Control parent,string id,string title,string glyph,Action click,string kind=""){
        var btn=new ActionButton(title,glyph,kind,async(_,_)=>{
           try{if(!Allowed(id))throw new Denied("Administrator access required.");if(auth!=null&&id!="account")await auth.Call(new("me"));click();}
           catch(Exception ex){Notice(Err(ex));}
        });
        parent.Controls.Add(btn);buttons[id]=btn;return btn;
    }
    Btn(header,"pc","Drive & PC","settings",PC,"nav");
    Btn(header,"sync","Sync now","retry",()=>_=Tick(true),"nav");
    Btn(header,"all","Run all","play",()=>Queue(true),"nav");
    Btn(header,"new","New project","plus",()=>Edit(null),"primary");
    Btn(header,"account","Account","user",()=>_=Account(),"nav");
    var appearance=new ContextMenuStrip();
    appearance.Items.Add("Switch theme",null,(_,_)=>{db.Pc.Dark=!db.Pc.Dark;db.SavePc();ThemeMode();Render();});
    buttons["account"].ContextMenuStrip=appearance;
    string[] texts=["Projects","Saved ASINs","Scheduled","Need approval"];
    string[] glyphs=["folder","list","checked","check"];
    Color[] inks=[Color.FromArgb(47,90,156),Teal,Color.FromArgb(102,77,166),Color.FromArgb(180,102,11)];
    var tiles=new Pane[4];var captions=new Label[4];
    for(int i=0;i<4;i++){
       int k=i;tiles[i]=new Pane{BackColor=body.BackColor,Sketch=(g,w,h)=>{
          Box(g,0,0,w,h,10,Surface,db.Pc.Dark?Navy:Border);
          var color=db.Pc.Dark?counts[k]?.ForeColor??Mint:inks[k];
          Box(g,w-62,24,39,39,10,Color.FromArgb(24,color));Mark(g,glyphs[k],w-53,33,21,color);
       }};body.Controls.Add(tiles[i]);
       captions[i]=LabelOf(tiles[i],texts[i],9.5f,true,Slate);counts[i]=LabelOf(tiles[i],"0",19,true,inks[i]);captions[i].BackColor=counts[i].BackColor=Color.White;
    }
    var tabs=Card(body,0,0,1,1);
    var names=new[]{"Projects","Run queue","History","Activity"};
    for(int i=0;i<4;i++){int k=i;Btn(tabs,"tab"+i,names[i],"",()=>Change(k));}
    var searchLabel=LabelOf(tabs,"Search",9.5f,true,Slate);
    search=FieldsUI.Input(tabs,"Search","","Search projects or runs",0,0,260,"search",38);search.TextChanged+=(_,_)=>Render();
    var wrap=Card(body,0,0,1,1);
    table=new SmoothGrid{BackgroundColor=Color.White,BorderStyle=BorderStyle.None,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,
       ColumnHeadersHeight=Px(40),AllowUserToAddRows=false,AllowUserToResizeRows=false,AllowUserToDeleteRows=false,ReadOnly=true,MultiSelect=false,
       EnableHeadersVisualStyles=false,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,
       GridColor=Pale,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing};
    table.RowTemplate.Height=Px(46);
    table.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Pale,ForeColor=Slate,Font=F(9,true),Padding=new Padding(Px(5),0,0,0),WrapMode=DataGridViewTriState.False};
    table.DefaultCellStyle=new DataGridViewCellStyle{SelectionBackColor=Color.FromArgb(222,244,239),SelectionForeColor=Ink,ForeColor=Ink,Font=F(10),Padding=new Padding(Px(5),0,0,0)};
    table.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(249,251,253);
    wrap.Controls.Add(table);
    table.SelectionChanged+=(_,_)=>{if(!drawing)SelectCurrent();};
    table.CellDoubleClick+=async(_,e)=>{
       if(e.RowIndex<0)return;
       try{if(auth!=null)await auth.Call(new("me"));if(screen==0){if(Allowed("edit"))Edit(Selected);}else ShowDetails();}
       catch(Exception ex){Notice(Err(ex));}
    };
    table.CellPainting+=(_,e)=>{
       if(screen!=0||e.ColumnIndex!=0||e.RowIndex<0||table.Rows[e.RowIndex].Tag is not ValueTuple<Project,Job> pair)return;
       var p=pair.Item1;
       e.PaintBackground(e.ClipBounds,true);
       var r=e.CellBounds;int y=r.Y+(r.Height-Px(28))/2;
       if(p.Logo!=""&&!icons.ContainsKey(p.Id))try{using var ms=new MemoryStream(Convert.FromBase64String(p.Logo));using var bmp=Image.FromStream(ms);icons[p.Id]=new Bitmap(bmp);}catch{}
       if(icons.TryGetValue(p.Id,out var logo))e.Graphics.DrawImage(logo,new Rectangle(r.X+Px(7),y,Px(28),Px(28)));
       else {
          using var b=new SolidBrush(Teal);e.Graphics.FillEllipse(b,r.X+Px(7),y,Px(28),Px(28));
          TextRenderer.DrawText(e.Graphics,p.Name.Length>0?p.Name[..1].ToUpperInvariant():"?",table.ColumnHeadersDefaultCellStyle.Font,new Rectangle(r.X+Px(7),y,Px(28),Px(28)),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
       }
       TextRenderer.DrawText(e.Graphics,p.Name,table.DefaultCellStyle.Font,new Rectangle(r.X+Px(40),r.Y,r.Width-Px(43),r.Height),LightInk,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
       e.Handled=true;
    };
    var empty=new Pane{BackColor=Color.White,Sketch=(g,w,h)=>{if(h>154){g.TranslateTransform(0,-35);Art.Empty(g,w,h,screen!=0);}}};wrap.Controls.Add(empty);
    blank=LabelOf(empty,"",12,true,Ink);blank.TextAlign=ContentAlignment.MiddleCenter;
    hint=LabelOf(empty,"",10,false,Slate);hint.TextAlign=ContentAlignment.MiddleCenter;
    commands=Card(body,0,0,1,1);
    Btn(commands,"run","Run now","play",()=>Queue(false),"primary");
    Btn(commands,"edit","Edit","edit",()=>Edit(Selected));
    Btn(commands,"messages","Messages","mail",Messages);
    Btn(commands,"delete","Delete","remove",Delete,"stop");
    Btn(commands,"more","More","down",More);
    Btn(commands,"clone","Clone","copy",Clone);
    Btn(commands,"versions","Versions","clock",Versions);
    Btn(commands,"details","View results","sheet",ShowDetails);
    Btn(commands,"again","Run again","play",Again,"primary");
    Btn(commands,"deliver","Send report","export",Deliver,"primary");
    Btn(commands,"retry","Retry CHECK","retry",Retry);
    Btn(commands,"amazon","Amazon setup","globe",()=>_=Amazon());
    Btn(commands,"pause","Pause run","stop",()=>{engine.Pause=true;Notice("Pausing after the current ASIN.");});
    Btn(commands,"resume","Resume paused","play",Resume);
    Btn(commands,"ask","Request again","retry",Reissue);
    Btn(commands,"cancel","Cancel run","",Skip);
    Btn(commands,"csv","Export CSV","export",Export);
    Btn(commands,"logs","Project log","list",Log);
    Btn(commands,"reports","Reports","folder",()=>{var path=Path.Combine(Home,"Reports");Directory.CreateDirectory(path);Data.Open(path);});
    Btn(commands,"sheet","Open sheet","sheet",()=>Data.Open(Selected.C.Link()));
    status=LabelOf(body,"",9.5f,false,Slate);
    ThemeMode();if(!Program.Test)ClientLog.Mark("Dashboard styled");
    void LayoutNow(){
       if(WindowState==FormWindowState.Minimized)return;
       var mw=Px(972);var mh=Px(584);
       bool small=host.Width<mw||host.Height<mh;
       host.AutoScroll=small;host.AutoScrollMinSize=small?new Size(mw,mh):Size.Empty;
       body.Size=new Size(Math.Max(mw,host.Width-(host.Height<mh?SystemInformation.VerticalScrollBarWidth:0)),Math.Max(mh,host.Height-(host.Width<mw?SystemInformation.HorizontalScrollBarHeight:0)));
       float w=body.Width/ScaleFactor,h=body.Height/ScaleFactor;
       Put(header,0,0,w,74);Put(brand,74,8,233,33);Put(edition,76,42,228,20);
       Put(buttons["account"],w-680,18,98,38);
       Put(buttons["pc"],w-572,18,138,38);Put(buttons["sync"],w-424,18,124,38);Put(buttons["all"],w-290,18,108,38);Put(buttons["new"],w-172,18,152,38);
       int offset=update.Visible?72:0;
       Put(update,20,85,w-40,62);
       float tw=(w-76)/4;
       for(int i=0;i<4;i++){Put(tiles[i],20+i*(tw+12),92+offset,tw,88);Put(captions[i],15,8,tw-77,26);Put(counts[i],14,34,tw-83,44);}
       Put(tabs,20,197+offset,w-40,60);for(int i=0;i<4;i++)Put(buttons["tab"+i],14+116*i,12,108,36);
       Put(searchLabel,w-390,14,66,29);Put(search.Parent,w-319,10,262,38);
       Put(wrap,20,257+offset,w-40,h-374-offset);Put(table,14,0,w-68,h-374-offset);Put(empty,14,40,w-68,h-414-offset);
       float mid=(h-414-offset)/2+(h-414-offset>154?38:0);Put(blank,5,mid-21,w-78,27);Put(hint,5,mid+9,w-78,25);
       Put(commands,20,h-117,w-40,65);Put(status,24,h-49,w-48,40);
       PlaceButtons();
    }
    update.VisibleChanged+=(_,_)=>LayoutNow();
    Program.UpdateFeed.Changed+=NotifyUpdate;
    host.SizeChanged+=(_,_)=>LayoutNow();DpiChanged+=(_,_)=>BeginInvoke(LayoutNow);LayoutNow();
    if(!Program.Test){
       var menu=new ContextMenuStrip();
       menu.Items.Add("Open ZonHack",null,(_,_)=>RestoreWindow());
       menu.Items.Add("Sync now",null,async(_,_)=>await Tick(true));
       menu.Items.Add("Exit",null,(_,_)=>{quitting=true;Close();});
       tray.Icon=Icon;tray.Text=Text;tray.ContextMenuStrip=menu;tray.Visible=true;
       tray.DoubleClick+=(_,_)=>RestoreWindow();tray.BalloonTipClicked+=(_,_)=>RestoreWindow();
       timer.Tick+=async(_,_)=>await Tick();
    }
    Shown+=async(_,_)=>{if(!Program.Test)ClientLog.Mark("Dashboard shown");LayoutNow();Change(0);if(Program.Test)return;if(hidden)Hide();NotifyUpdate();timer.Start();await Tick(true);};
    FormClosing+=(_,e)=>{
       if(Program.Test||e.CloseReason==CloseReason.WindowsShutDown)return;
       if(!quitting&&db.Pc.Background){e.Cancel=true;Hide();tray.ShowBalloonTip(2500,"ZonHack","Scheduler stays active. Use Exit in the tray to quit.",ToolTipIcon.Info);return;}
       if(engine.Busy||editing){e.Cancel=true;engine.Pause=true;quitting=true;Notice("Closing after the current operation.");}
    };
    FormClosed+=(_,_)=>{if(!Program.Test)ClientLog.Mark("Dashboard closed");Program.UpdateFeed.Changed-=NotifyUpdate;moreMenu.Close();moreMenu.Dispose();timer.Dispose();tray.Visible=false;tray.Dispose();tips.Dispose();foreach(var i in icons.Values)i.Dispose();};
 }
 float ScaleFactor=>DeviceDpi/96f;
 int Px(float a)=>(int)Math.Round(a*ScaleFactor);
 void Put(Control c,float x,float y,float w,float h){
    if(c is Pane pane)pane.Factor=ScaleFactor;if(c is ActionButton btn)btn.Factor=ScaleFactor;
    c.SetBounds(Px(x),Px(y),Px(w),Px(h));
 }
 static Label LabelOf(Control p,string t,float size,bool bold,Color col)=>L(p,t,0,0,1,1,size,bold,col);
 void RestoreWindow(){Show();WindowState=FormWindowState.Normal;Activate();}
 void Notice(string msg){
    if(engine.Offline&&!msg.StartsWith("OFFLINE"))msg="OFFLINE • Runs off   |   "+msg;
    status.Text=msg;status.ForeColor=engine.Offline?(db.Pc.Dark?Color.Orange:Rust):Secondary;tips.SetToolTip(status,msg);
 }
 void PaintStatus(string text){
    if(IsDisposed)return;
    Notice(text);Render();
    if(!Visible&&!Program.Test&&engine.LastError!=""&&lastNotice!=engine.LastError){
       lastNotice=engine.LastError;tray.ShowBalloonTip(3000,"ZonHack",Sh(lastNotice,200),ToolTipIcon.Warning);
    }
 }
 async Task Tick(bool force=false){
    if(!Program.Test&&!engine.Offline)_=Program.UpdateFeed.Check();
    if(editing||engine.Busy||installing||Program.Test)return;
    try{await engine.Tick(force);}catch(Exception e){Notice(Err(e));}
    finally{if(quitting&&!IsDisposed)Close();}
 }
 void Change(int n){
    screen=n;
    for(int i=0;i<4;i++){var b=(ActionButton)buttons["tab"+i];b.Enabled=true;b.Active=i==n;b.Invalidate();}
    search.Clear();table.Columns.Clear();
    (string,int)[] titles=n switch{
       0=>[("Project",172),("Market",74),("ASINs",68),("Schedule",112),("Next run",132),("Last result",126),("PC role",93),("Status",132)],
       3=>[("Project",195),("Activity • UTC",750)],
       _=>[("Project",141),("Due • this PC",145),("Code",144),("State",111),("Progress",88),("Details",275)]
    };
    foreach(var (s,w) in titles)table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=s,FillWeight=w,SortMode=DataGridViewColumnSortMode.NotSortable});
    Render();
 }
 void Render(){
    if(table.ColumnCount==0)return;
    drawing=true;string prev=SelectedJob?.Id;var jobs=db.Projects.SelectMany(p=>p.Jobs).ToList();
    int top=table.FirstDisplayedScrollingRowIndex;
    counts[0].Text=db.Projects.Count.ToString();counts[1].Text=db.Projects.Sum(p=>p.Items.Length).ToString();
    counts[2].Text=db.Projects.Count(p=>p.Enabled).ToString();counts[3].Text=jobs.Count(j=>j.State is "Missed" or "Awaiting").ToString();
    table.Rows.Clear();int active=0;
    void Add(Project p,Job j,params string[] data){
       if(search.TextLength>0&&!string.Join(" ",data).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))return;
       int index=table.Rows.Add(data);var row=table.Rows[index];row.Tag=(p,j);
       row.DefaultCellStyle=new DataGridViewCellStyle{BackColor=index%2==1?table.AlternatingRowsDefaultCellStyle.BackColor:Surface,ForeColor=LightInk,
          SelectionBackColor=db.Pc.Dark?Color.FromArgb(30,82,89):Color.FromArgb(222,244,239),SelectionForeColor=LightInk};
       if(prev!=null?j?.Id==prev:chosen==p.Id)active=index;
       if(screen==0)row.Cells[3].ToolTipText=p.Times+" • "+p.Zone;
       if(screen==0)row.Cells[7].Style.ForeColor=p.Trouble!=""||engine.Offline?(db.Pc.Dark?Color.Salmon:Rust):Green;
    }
    if(screen==0)foreach(var p in db.Projects){
       var recent=p.Jobs.LastOrDefault(j=>j.State=="Done");
       string outcome=recent==null?"—":recent.Results.Count+" / "+recent.Results.Count(d=>d.Val("Buy Box")=="CHECK")+" check";
       var open=p.Jobs.LastOrDefault(j=>!j.Finished);
       string state=engine.Offline?"Offline • Runs off":p.Trouble!=""?p.Trouble:open?.State??(p.Jobs.Any(j=>j.NeedsSheet||j.NeedsMessage)?"Pending sync":p.Items.Length==0?"Add ASINs":!engine.Trusted(p)?"Review settings":"Ready");
       Add(p,null,p.Name,p.MarketLabel(),p.ProductCount().ToString(),p.PlanText(),p.Next(),outcome,engine.Owner(p)?"Primary":db.Pc.For(p).Backup?"Backup":"Viewer",state);
    }else if(screen==3){
       foreach(var entry in db.Projects.SelectMany(p=>p.Events.Select(e=>(p,e))).OrderByDescending(a=>a.e))Add(entry.p,null,entry.p.Name,entry.e);
    }else{
       foreach(var pair in db.Projects.SelectMany(p=>p.Jobs.Select(j=>(p,j))).Where(t=>screen==2||!t.j.Finished||t.j.NeedsSheet||t.j.NeedsMessage).OrderByDescending(t=>t.j.Due)){
           var j=pair.j;Add(pair.p,j,pair.p.Name+" · "+j.Options.Market,j.Due.ToLocalTime().ToString("dd MMM yy HH:mm"),j.Code,j.State,j.Results.Count+" / "+j.Items.Length,j.State=="Done"?j.DeliveryStatus()+(j.Log!=""?"  |  "+j.Log:""):j.Log!=""?j.Log:j.State=="Delayed"?"Until "+j.Ready.ToLocalTime():j.Reason!=""?j.Reason:j.Manual?"Manual":"Scheduled");
       }
    }
    if(table.RowCount>0)table.CurrentCell=table.Rows[active].Cells[0];
    if(top>0&&top<table.RowCount)table.FirstDisplayedScrollingRowIndex=top;
    blank.Parent.Visible=table.RowCount==0;blank.Parent.BringToFront();
    blank.Text=search.TextLength>0?"No matching entries":new[]{"Start your first project","Queue is clear","No runs yet","No activity yet"}[screen];
    hint.Text=search.TextLength>0?"Try a different search.":new[]{"Choose New project or connect a workspace in Drive & PC.","Missed runs will wait here for ClickUp approval.","Completed reports and changes will appear here.","Project edits, errors and schedule events will appear here."}[screen];
    drawing=false;SelectCurrent();
 }
 void SelectCurrent(){
    chosen=table.CurrentRow?.Tag is ValueTuple<Project,Job> pair?pair.Item1.Id:"";PlaceButtons();
 }
 Job Latest()=>SelectedJob??Selected?.Jobs.LastOrDefault(j=>j.Results.Count>0);
 void PlaceButtons(){
    string[] actions=screen switch{
      0=>["run","edit","messages","clone","versions","details","delete","more"],
      1=>["pause","resume","ask","cancel","details","logs"],
      2=>["again","details","deliver","csv","more"],
      _=>["logs","reports"]
    };
    var p=Selected;var j=SelectedJob;
    buttons["run"].Text=p?.Jobs.Any(j=>j.State=="Done")==true?"Run again":"Run now";
    tips.SetToolTip(buttons["again"],"Use the ASINs from this completed run with current project settings.");
    tips.SetToolTip(buttons["run"],"Run the current ASIN list once. Scheduled times stay the same.");
    bool ready=!engine.Busy&&!editing&&!installing;
    bool owner=p!=null&&engine.Owner(p);
    foreach(var id in new[]{"pc","new","sync","all"})buttons[id].Enabled=Allowed(id)&&ready&&(!(id is "sync" or "all")||!engine.Offline)&&(id!="all"||db.Projects.Any(x=>engine.Owner(x)&&x.Items.Length>0&&engine.Trusted(x)&&x.CanQueue()));
    float x=13;
    foreach(Control c in commands.Controls)c.Visible=false;
    foreach(var id in actions){
       var b=buttons[id];int width=id switch{"deliver"=>132,"messages"=>116,"delete"=>91,"more"=>94,"clone"=>85,"versions"=>105,"run"=>105,"edit"=>78,"details"=>123,"sheet"=>108,"amazon"=>137,"reports"=>96,_=>141};
       Put(b,x,13,width,39);x+=width+8;b.Visible=true;
       b.Enabled=Allowed(id)&&(!engine.Offline||!(id is "deliver" or "run" or "again" or "resume" or "ask" or "retry" or "amazon"))&&(id switch{
         "deliver"=>owner&&ready&&engine.Trusted(p)&&j?.State=="Done"&&j.Results.Count>0,
         "delete"=>p!=null&&ready&&!p.Running,"messages"=>p!=null&&ready&&!p.Deleted,"more"=>ready,
         "reports"=>true,"logs"=>p!=null,"details" or "csv"=>Latest()!=null,"sheet"=>p?.C.Sheet.Length>0,
         "run"=>owner&&ready&&engine.Trusted(p)&&p.Items.Length>0&&p.CanQueue(),
         "again"=>owner&&ready&&engine.Trusted(p)&&p.CanQueue()&&j?.State=="Done"&&j.Items.Length>0,"pause"=>engine.Running,
         "resume"=>owner&&ready&&j?.State=="Paused","ask"=>owner&&ready&&j?.State is "Awaiting" or "Missed",
         "cancel"=>owner&&ready&&j!=null&&!j.Finished,"retry"=>owner&&ready&&engine.Trusted(p)&&p.CanQueue()&&Latest()?.Results.Any(r=>r.Val("Buy Box")=="CHECK")==true,
         "edit"=>p!=null&&ready&&(owner||db.Pc.For(p).Backup),
         "amazon"=>p!=null&&ready&&p.Items.Length>0,"versions" or "clone"=>ready&&p!=null,_=>false
       });
    }
 }
 void NotifyUpdate(){
    if(IsDisposed||Program.Test)return;
    if(InvokeRequired){BeginInvoke(NotifyUpdate);return;}
    if(!Visible&&Program.UpdateFeed.Available!=null)tray.ShowBalloonTip(5000,"ZonHack update available","Open ZonHack to install version "+Program.UpdateFeed.Available.version+".",ToolTipIcon.Info);
 }
 async Task InstallStartupUpdate(){
    if(engine.Busy||editing||installing)throw new Exception("Finish or pause the current operation before updating.");
    editing=true;PlaceButtons();
    try{
       await Updates.Download(Program.UpdateFeed.Available);
       db.Backup();Program.InstallAfterExit=true;installing=true;quitting=true;timer.Stop();
    }finally{editing=false;PlaceButtons();}
    Close();
 }
 async Task Account(){
    if(editing||engine.Busy||installing){Notice("Wait until the current operation finishes.");return;}
    editing=true;
    try{
       await auth.Call(new("me"));
       using var f=new AccountPanel(auth);f.ShowDialog(this);
       if(f.SignOutRequested){Program.SignOutRequested=true;installing=true;quitting=true;timer.Stop();}
       if(f.InstallRequested){db.Backup();Program.InstallAfterExit=true;installing=true;quitting=true;timer.Stop();}
    }catch(Exception ex){Notice(Err(ex));}
    finally{editing=false;}
    if(installing)Close();else Render();
 }
 void Messages(){
    var p=Selected;if(!Allowed("messages")||p==null||p.Deleted||engine.Busy||editing)return;
    editing=true;
    try{
       using var form=new MessageEditor(p);
       if(form.ShowDialog(this)!=DialogResult.OK)return;
       db.Version(p,"before message edit");p.C.ReportTemplate=form.Value.ReportTemplate;p.C.ApprovalTemplate=form.Value.ApprovalTemplate;
       p.Log("ClickUp messages updated");db.Save(p);Notice("Messages saved for "+p.Name+".");
    }finally{editing=false;}
    Render();_=Tick(true);
 }
 void Delete(){
    var p=Selected;if(!Allowed("delete")||p==null||engine.Busy||editing)return;
    if(p.Running){Notice("Finish or pause the running project before deleting it.");return;}
    editing=true;
    try{
       using var dialog=new DeleteProjectDialog(p);if(dialog.ShowDialog(this)!=DialogResult.OK)return;
       db.Delete(p);if(icons.Remove(p.Id,out var image))image.Dispose();chosen="";Change(0);Notice("Deleted "+p.Name+". Saved CSV reports are kept.");
    }finally{editing=false;}
    _=Tick(true);
 }
 void Deliver(){
    if(engine.Offline){Notice(Engine.OfflineMessage);return;}
    var p=Selected;var j=SelectedJob;
    if(!Allowed("deliver")||p==null||j==null||engine.Busy||editing||!engine.Owner(p))return;
    p.PrepareDelivery(j);db.Save(p);Render();Notice("Sending saved results. ASINs will not be scanned again.");_=Tick(true);
 }
 void More(){
    var menu=moreMenu;
    if(menu.Visible){menu.Close();return;}
    menu.Items.Clear();
    void Item(string title,string permission,Action click,bool enabled=true){
       var item=menu.Items.Add(title);item.Enabled=enabled&&Allowed(permission);
       item.Click+=async(_,_)=>{try{if(!Allowed(permission))return;if(auth!=null)await auth.Call(new("me"));click();}catch(Exception e){Notice(Err(e));}};
    }
    Item("Amazon setup","amazon",()=>_=Amazon(),!engine.Offline&&Selected?.Items.Length>0);
    Item("Open sheet","sheet",()=>Data.Open(Selected.C.Link()),Selected?.C.Sheet.Length>0);
    if(screen==2){
       Item("Retry CHECK","retry",Retry,Selected!=null&&!engine.Offline&&engine.Owner(Selected)&&engine.Trusted(Selected)&&!engine.Busy&&Latest()?.Results.Any(r=>r.Val("Buy Box")=="CHECK")==true);
       Item("Project log","logs",Log,Selected!=null);
    }
    Item("Reports folder","reports",()=>{var path=Path.Combine(Home,"Reports");Directory.CreateDirectory(path);Data.Open(path);});
    menu.Show(buttons["more"],new Point(0,buttons["more"].Height));
 }
 void PC(){if(!Allowed("pc"))return;editing=true;try{using var f=new PCSetup(db,Selected);if(f.ShowDialog(this)!=DialogResult.OK)return;}finally{editing=false;}Render();_=Tick(true);}
 void Edit(Project p,bool clone=false){
    if(!Allowed("edit")||engine.Busy||editing)return;
    bool fresh=p==null||clone;
    if(!fresh&&!engine.Owner(p)&&!db.Pc.For(p).Backup){Notice("Viewer mode. Select a role in Drive & PC.");return;}
    editing=true;
    try{
       var source=p??new Project();if(fresh)source.Own(db.Pc.Id);
       using var f=new EditProject(db,source,p==null,!engine.Offline);
       if(!fresh&&!engine.Owner(p))f.Text="Review backup settings • only credentials are saved locally";
       if(f.ShowDialog(this)!=DialogResult.OK)return;
       var v=f.Value;
       if(!fresh&&!engine.Owner(p)){
          if(Access.Route(v)!=Access.Route(source))throw new Exception("Change the project on its primary PC first.");
          db.Pc.For(v).Trust(v);db.SavePc();Notice("Backup credentials saved. Project settings are managed by its primary PC.");return;
       }
       if(!fresh)db.Version(source,"before edit");
       db.Pc.For(v).Trust(v);db.SavePc();v.C.Key="";v.C.Encrypted="";
       if(icons.Remove(v.Id,out var old))old.Dispose();
       v.Log(fresh?"Project created":"Settings saved");db.Save(v);
       if(f.RunAfterSave){v.Add(DateTime.UtcNow,true);db.Save(v);}
       chosen=v.Id;Change(f.RunAfterSave?1:0);Notice("Saved "+v.Name+" locally.");
    }finally{editing=false;}
    _=Tick(true);
 }
 void Clone()=>Edit(Selected.CloneProject(db.Pc.Id),true);
 void Queue(bool all){
    if(engine.Offline){Notice(Engine.OfflineMessage);return;}
    foreach(var p in db.Projects.Where(p=>(all||p==Selected)&&engine.Owner(p)&&engine.Trusted(p)&&p.Items.Length>0)){
       if(!p.CanQueue()){Notice("An active or paused run exists.");continue;}
       p.Add(DateTime.UtcNow,true);db.Save(p);
    }
    Change(1);_=Tick(true);
 }
 void Resume(){if(engine.Offline){Notice(Engine.OfflineMessage);return;}var j=SelectedJob;j.State="Queued";j.Ready=DateTime.UtcNow;db.Save(Selected);_=Tick(true);}
 void Reissue(){var p=Selected;SelectedJob.Wait("New approval requested");db.Save(p);_=Tick(true);}
 void Skip(){var p=Selected;var j=SelectedJob;j.State="Skipped";j.Reason="Cancelled on this PC";p.Log(j.Code+" cancelled");db.Save(p);Render();}
 void Again(){
    if(engine.Offline){Notice(Engine.OfflineMessage);return;}
    var p=Selected;var prev=SelectedJob;
    if(prev==null||prev.State!="Done"||!p.CanQueue()||!engine.Owner(p)||!engine.Trusted(p))return;
    var j=p.AddMarket(DateTime.UtcNow,prev.Options.Market,prev.Options.Zip,true,reportMarket:prev.Options.ReportMarket);j.Items=prev.Items.ToArray();j.Options.Skus=new(prev.Options.Skus);
    p.Log("Repeated ASIN list from "+prev.Code+" as "+j.Code);
    db.Save(p);Change(1);_=Tick(true);
 }
 void Retry(){
    if(engine.Offline){Notice(Engine.OfflineMessage);return;}
    var p=Selected;if(!engine.Trusted(p)||!p.CanQueue()){Notice("Resolve outstanding runs or review project settings first.");return;}
    var list=Latest().Results.Where(r=>r.Val("Buy Box")=="CHECK").Select(r=>r.Val("ASIN")).ToArray();
    var previous=Latest();var retryJob=p.AddMarket(DateTime.UtcNow,previous.Options.Market,previous.Options.Zip,true,reportMarket:previous.Options.ReportMarket);retryJob.Items=list;retryJob.Options.Skus=new(previous.Options.Skus);db.Save(p);Change(1);_=Tick(true);
 }
 async Task Amazon(){
    editing=true;try{var p=Selected;using var rd=new Reader(p.C);await rd.Start(true);await rd.Manual(p.Products(p.C.Market).Items.FirstOrDefault()??p.Items[0]);}catch(Exception e){Notice(Err(e));}finally{editing=false;}
 }
 void Versions(){
    var p=Selected;using var f=new Form();Base(f,"Restore settings • "+p.Name,580,405);
    var list=new ListBox{Bounds=new(16,16,548,285)};f.Controls.Add(list);list.Items.AddRange(db.History(p).ToArray());
    L(f,"Restores project settings and ASINs. Keeps run history and pauses scheduling.",15,303,555,42,9);
    B(f,"Review version",396,351,166,38,(_,_)=>{if(list.SelectedIndex>=0)f.DialogResult=DialogResult.OK;},true).Enabled=engine.Owner(p);
    editing=true;try{if(f.ShowDialog(this)!=DialogResult.OK)return;}finally{editing=false;}
    var past=db.Load(p,list.SelectedItem.ToString());db.Version(p,"before restore");
    past.Revision=p.Revision;past.Jobs=p.Jobs;past.Events=p.Events;past.Prior=p.Prior;past.Own(db.Pc.Id);past.Enabled=false;
    Edit(past);
 }
 void Log(){var p=Selected;using var f=new Form();Base(f,"Activity   /   "+p.Name,820,520);
    f.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=string.Join("\r\n\r\n",p.Events),Dock=DockStyle.Fill,BackColor=Color.White});f.ShowDialog(this);}
 void Export(){var j=Latest();using var f=new SaveFileDialog{FileName=j.Code+".csv",Filter="CSV|*.csv"};if(f.ShowDialog(this)==DialogResult.OK)Csv(f.FileName,j.Results,j.Options);}
 void ShowDetails(){
    if(screen==3){Log();return;}
    var j=Latest();if(j==null)return;
    using var f=new ReportView(j);f.ShowDialog(this);
 }
 internal void Demo(int n,bool dark=false){db.Pc.Dark=dark;ThemeMode();Change(n);PaintStatus("");}
}
