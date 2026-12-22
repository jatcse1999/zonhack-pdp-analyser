using static PDP.Theme;
namespace PDP;
sealed class ReportView:Form{
 public ReportView(Job j){
    Base(this,"ZonHack   /   "+j.Title+"   /   "+j.Code,1030,600);
    var q=FieldsUI.Input(this,"Search","","Search selected columns",18,12,277,"search");var f=FieldsUI.Choice(this,"Filter results",305,12,163);
    f.Items.AddRange(["All results","Winning","Not Winning","Offer found","No Buy Box","CHECK"]);f.SelectedIndex=0;
    var fields=j.Options.Active();
    var grid=new SmoothGrid{Bounds=new(18,63,993,431),Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right,ReadOnly=true,AllowUserToAddRows=false,RowHeadersVisible=false,AllowUserToDeleteRows=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,ColumnHeadersHeight=42,EnableHeadersVisualStyles=false};
    grid.ColumnHeadersDefaultCellStyle.BackColor=Art.Navy;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
    foreach(var k in fields)grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=k,Width=k=="PDP Title"?360:Math.Max(k.Length*9,135),Frozen=k=="ASIN"});
    Controls.Add(grid);
    void Fill(){
       grid.Rows.Clear();foreach(var row in j.Results)if((f.SelectedIndex==0||row.Val("Buy Box")==f.Text)&&fields.Any(k=>row.Display(k).Contains(q.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
          int i=grid.Rows.Add(fields.Select(k=>(object)row.Display(k)).ToArray());grid.Rows[i].Tag=row;
       }
    }
    grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex<0)return;var row=(JsonObject)grid.Rows[e.RowIndex].Tag;
       using var detail=new Form();Base(detail,row.Val("ASIN"),685,535);
       detail.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,BackColor=Color.White,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,Text=string.Join("\r\n\r\n",fields.Select(k=>k+"    "+row.Display(k)))});
       detail.ShowDialog(this);
    };
    q.TextChanged+=(_,_)=>Fill();f.SelectedIndexChanged+=(_,_)=>Fill();Fill();
    B(this,"Copy CHECK",480,12,143,40,(_,_)=>{var s=string.Join("\r\n",j.Results.Where(r=>r.Val("Buy Box")=="CHECK").Select(x=>x.Val("ASIN")));if(s!="")Clipboard.SetText(s);});
    B(this,"Export CSV",636,12,136,40,(_,_)=>{using var d=new SaveFileDialog{Filter="CSV|*.csv",FileName=j.Code+".csv"};if(d.ShowDialog()==DialogResult.OK)Csv(d.FileName,j.Results,j.Options);},true);
    var notes=FieldsUI.Input(this,"Run notes",(j.Log+" "+j.Reason+"\r\n"+(j.Alerts==""?"No detected changes":j.Alerts.Replace("\n","\r\n"))).Trim(),"",18,507,993,"",76,true);
    notes.ReadOnly=true;notes.Font=F(10);notes.Parent.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
 }
}
static class Program {
 public static bool Test;
 public static readonly UpdateFeed UpdateFeed=new();
 public static bool InstallAfterExit,SignOutRequested;
 [STAThread]
 static void Main(string[] args){
    ApplicationConfiguration.Initialize();
    Test=args.Contains("--diagnose");
    if(!Test)ClientLog.Mark("Launching "+Updates.VersionText+" / "+System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
    if(Test){
       Home=Path.Combine(AppContext.BaseDirectory,"test-files",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Home);
       var window=new Form{Opacity=0,ShowInTaskbar=false};
       window.Shown+=async (_,_)=>{try{
          File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"diagnostic.txt"),"ZonHack "+Updates.VersionText+" tests\n");
          await Diagnostics.Run(args);
          await Checks.Run();
       }catch(Exception ex){Diagnostics.Log(ex.ToString());Environment.ExitCode=1;}finally{window.Close();}};
       Application.Run(window);return;
    }
    try{
       if(args.FirstOrDefault()=="--finish-update"){Updates.Install(args);return;}
       Directory.CreateDirectory(Home);
       using var single=new Mutex(true,@"Local\ZonHackPDP4",out bool created);
       if(!created){MessageBox.Show("ZonHack is already running. To switch versions, use Exit in the system tray and reopen this app.","ZonHack");return;}
       Application.ThreadException+=(_,ev)=>ClientLog.Show(ev.Exception);
       AppDomain.CurrentDomain.UnhandledException+=(_,ev)=>ClientLog.Error(ev.ExceptionObject as Exception??new Exception("Unhandled native error"));
       bool hidden=args.Contains("--tray");
       if(!hidden){using var splash=new Splash();splash.ShowDialog();}
       while(true){
       if(!Test)_=UpdateFeed.Check();
       Session account;
       while(true){
          ClientLog.Mark("Opening account store");account=new Session(Home);
          if(Task.Run(account.Restore).GetAwaiter().GetResult())break;
          ClientLog.Mark("Showing login");using var login=new SignIn(account);var answer=login.ShowDialog();ClientLog.Mark("Login result "+answer);
          if(answer==DialogResult.Retry)continue;
          if(answer==DialogResult.Abort&&InstallAfterExit){Updates.Launch();return;}
          if(answer!=DialogResult.OK)return;break;
       }
       ClientLog.Mark("Opening workspace");
       using(var db=new Vault(Home)){ClientLog.Mark("Creating dashboard");var main=new Dashboard(db,hidden,account);ClientLog.Mark("Starting dashboard message loop");Application.Run(main);ClientLog.Mark("Dashboard message loop exited");}
       if(InstallAfterExit){Updates.Launch();return;}
       if(SignOutRequested||!account.Remembered)Task.Run(account.Logout).GetAwaiter().GetResult();
       if(!SignOutRequested)return;SignOutRequested=false;
       }
    }catch(Exception ex){ClientLog.Show(ex);}
 }
 public static void BackupForUpdate(){
    if(File.Exists(Path.Combine(Home,"workspace.db"))){using var vault=new Vault(Home);vault.Backup();}
 }
 public static void Capture(Form window,string name){
    window.Update();using var image=new Bitmap(window.ClientSize.Width,window.ClientSize.Height);
    using var full=new Bitmap(window.Width,window.Height);
    window.DrawToBitmap(full,new Rectangle(Point.Empty,window.Size));
    Point start=window.PointToScreen(Point.Empty)-new Size(window.Location);
    using(var g=Graphics.FromImage(image))g.DrawImageUnscaled(full,-start.X,-start.Y);
    image.Save(Path.Combine(AppContext.BaseDirectory,name+".png"));
 }
}
