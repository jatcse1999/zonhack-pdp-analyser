using static PDP.Theme;
using static PDP.FieldsUI;
namespace PDP;
sealed class SignIn:Form {
 public SignIn(Session session){
    bool first=session.Setup;bool working=false;
    Base(this,"ZonHack   /   Sign in",474,first?524:460);
    FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
    var box=Section(this,first?"Create administrator":"Welcome back","user",16,16,442,first?432:368);
    L(box,first?"Choose the first admin for this PC.":"Sign in to continue.",20,51,399,32,10,false,Slate);
    Caption(box,"Username",20,95,390);
    var name=Input(box,"Username","","Your username",19,120,404,"user");name.MaxLength=80;
    Caption(box,"Password",20,171,390);
    var password=Input(box,"Password","",first?"At least 12 characters":"Your password",19,196,404,"key");password.UseSystemPasswordChar=true;password.MaxLength=256;
    TextBox repeat=null;
    if(first){
       Caption(box,"Confirm password",20,247,390);
       repeat=Input(box,"Confirm password","","Repeat your password",19,272,404,"key");repeat.UseSystemPasswordChar=true;repeat.MaxLength=256;
       B(box,"Use team server",19,377,164,38,(_,_)=>{
          using var f=new Form();Base(f,"ZonHack   /   Team server",554,220);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=f.MinimizeBox=false;
          Caption(f,"Team server address",20,17,508);
          var address=Input(f,"Team server","","https://accounts.yourcompany.com",18,44,518,"link");
          var error=L(f,"",20,94,510,59,9,false,Rust);
          B(f,"Connect",376,161,160,40,(_,_)=>{
             try{
                Session.SaveAddress(address.Text);DialogResult=DialogResult.Retry;f.Close();
             }catch(Exception ex){error.Text=Err(ex);}
          },true);
          f.ShowDialog(this);
       });
    }
    var keep=Switch(box,"Keep me signed in on this PC",false,19,first?321:251,404,30);
    var status=L(this,"",18,first?450:390,436,62,9.4f,false,Rust);
    var enter=B(box,first?"Create admin":"Sign in",first?223:263,first?377:307,first?200:160,40,async(_,_)=>{
       if(working)return;
       working=true;box.Enabled=false;status.Text="";
       try{
          if(first&&password.Text!=repeat.Text)throw new Exception("Passwords do not match.");
          await session.Login(name.Text,password.Text,first,keep.Checked);
          password.Clear();repeat?.Clear();DialogResult=DialogResult.OK;
       }catch(Exception ex){status.Text=Err(ex);}finally{working=false;box.Enabled=true;}
    },true);
    AcceptButton=enter;
    FormClosing+=(_,e)=>e.Cancel=working&&DialogResult!=DialogResult.OK;
    var update=new UpdateStrip(Program.UpdateFeed,async()=>{
       if(working)throw new Exception("Wait until sign-in finishes.");
       working=true;box.Enabled=false;
       try{await Updates.Download(Program.UpdateFeed.Available);Program.BackupForUpdate();Program.InstallAfterExit=true;working=false;DialogResult=DialogResult.Abort;}
       catch{working=false;box.Enabled=true;throw;}
    });
    Controls.Add(update);update.Bounds=new(16,16,442,112);
    void UpdateLayout(){
       float scale=DeviceDpi/96f;int D(int n)=>(int)Math.Round(n*scale);
       int offset=update.Visible?126:0;box.Top=D(16+offset);status.Top=D((first?450:390)+offset);
       var area=Screen.FromControl(this).WorkingArea;
       ClientSize=new Size(D(474),Math.Min(D((first?524:460)+offset),area.Height-SystemInformation.CaptionHeight-20));
    }
    update.VisibleChanged+=(_,_)=>UpdateLayout();UpdateLayout();
    var updateTimer=new System.Windows.Forms.Timer{Interval=30000};
    updateTimer.Tick+=(_,_)=>_=Program.UpdateFeed.Check();
    FormClosed+=(_,_)=>updateTimer.Dispose();
    Shown+=(_,_)=>{name.Focus();if(!Program.Test){_=Program.UpdateFeed.Check();updateTimer.Start();}};
 }
}
sealed class AccountPanel:Form {
 readonly Session session;
 readonly Label state;
 readonly DataGridView people;
 readonly TextBox username,password,repo;
 readonly ComboBox role;
 readonly Button toggle,reset,promote,create,check,download;
 ReleaseInfo release;
 bool busy;
 public bool InstallRequested,SignOutRequested;
 Member Selected=>people?.CurrentRow?.Tag as Member;
 async Task Perform(Func<Task> action){
    if(busy)return;busy=true;state.ForeColor=Slate;state.Text="Working…";
    foreach(Control c in Controls)if(c is TabControl)c.Enabled=false;
    try{await action();if(state.Text=="Working…")state.Text="Saved.";}
    catch(Exception ex){state.Text=Err(ex);state.ForeColor=Rust;}
    finally{busy=false;foreach(Control c in Controls)if(c is TabControl)c.Enabled=true;Selection();}
 }
 public AccountPanel(Session session){
    this.session=session;
    Base(this,"ZonHack   /   Account",826,642);MaximizeBox=false;MinimizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
    L(this,session.Actor.Name,21,13,500,33,16,true);
    L(this,session.Admin?"Administrator":"User",584,16,218,29,10,true,Teal).TextAlign=ContentAlignment.MiddleRight;
    var tabs=new TabControl{Bounds=new(16,61,794,504),Font=F(10)};
    Controls.Add(tabs);
    TabPage Page(string name){var p=new TabPage(name){BackColor=Color.White,Padding=Padding.Empty};tabs.TabPages.Add(p);return p;}
    if(session.Admin){
       var users=Page("Users");
       L(users,"Manage access",18,6,676,33,13,true);
       Caption(users,"Username",19,47,239);Caption(users,"Password",273,47,260);Caption(users,"Role",551,47,211);
       username=Input(users,"Username","","New username",17,71,244,"user");username.MaxLength=80;
       password=Input(users,"Password","","12+ characters",272,71,269,"key");password.UseSystemPasswordChar=true;password.MaxLength=256;
       role=Choice(users,"Role",551,71,217,"user");role.Items.AddRange(["User","Admin"]);role.SelectedIndex=0;
       create=B(users,"Create user",616,123,152,39,async(_,_)=>await Perform(async()=>{
          await session.Call(new("create",username.Text.Trim(),password.Text,role.SelectedIndex==1));password.Clear();username.Clear();await LoadUsers();
       }),true);
       L(users,"Accounts",19,126,500,30,10,true);
       people=new SmoothGrid{Bounds=new(18,176,750,210),AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,ReadOnly=true,MultiSelect=false,RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,ColumnHeadersHeight=36,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,EnableHeadersVisualStyles=false};
       people.ColumnHeadersDefaultCellStyle.BackColor=Theme.Pale;people.ColumnHeadersDefaultCellStyle.ForeColor=Ink;
       people.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;people.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;people.GridColor=Theme.Pale;people.ColumnHeadersDefaultCellStyle.SelectionBackColor=Theme.Pale;people.ColumnHeadersDefaultCellStyle.Font=F(9.5f,true);
       people.DefaultCellStyle.SelectionBackColor=Color.FromArgb(225,245,240);people.DefaultCellStyle.SelectionForeColor=Ink;people.RowTemplate.Height=36;
       people.Columns.Add("name","Username");people.Columns.Add("role","Role");people.Columns.Add("status","Status");users.Controls.Add(people);
       people.SelectionChanged+=(_,_)=>Selection();
       toggle=B(users,"Disable user",18,402,165,40,async(_,_)=>await Perform(async()=>{
          var user=Selected;if(user==null)return;await session.Call(new(user.Enabled?"disable":"enable",user.Name));await LoadUsers();
       }));
       promote=B(users,"Change role",194,402,165,40,async(_,_)=>await Perform(async()=>{
          var user=Selected;if(user==null)return;await session.Call(new("role",user.Name,"",!user.Admin));await LoadUsers();
       }));
       reset=B(users,"Reset password",370,402,182,40,async(_,_)=>await Perform(()=>{
          var user=Selected;if(user==null)return Task.CompletedTask;
          using var edit=new Form();Base(edit,"ZonHack   /   Reset password",450,218);edit.FormBorderStyle=FormBorderStyle.FixedDialog;edit.MaximizeBox=edit.MinimizeBox=false;
          Caption(edit,"New password for "+user.Name,20,19,412);
          var input=Input(edit,"New password","","12+ characters",18,49,414,"key");input.UseSystemPasswordChar=true;input.MaxLength=256;
          var error=L(edit,"",20,95,408,56,9,false,Rust);
          var save=B(edit,"Save password",261,160,171,40,(_,_)=>{},true);bool saving=false;
          save.Click+=async(_,_)=>{
             if(saving)return;saving=true;save.Enabled=false;
             try{await session.Call(new("reset",user.Name,input.Text));input.Clear();saving=false;edit.DialogResult=DialogResult.OK;}
             catch(Exception ex){error.Text=Err(ex);}finally{saving=false;save.Enabled=true;}
          };
          edit.FormClosing+=(_,e)=>e.Cancel=saving;
          edit.ShowDialog(this);return Task.CompletedTask;
       }));
       B(users,"Refresh",620,402,148,40,async(_,_)=>await Perform(LoadUsers));
    }
    var me=Page("My password");
    L(me,"Change password",20,14,706,36,14,true);
    Caption(me,"New password",21,77,700);
    var next=Input(me,"New password","","At least 12 characters",19,103,747,"key");next.UseSystemPasswordChar=true;next.MaxLength=256;
    Caption(me,"Confirm password",21,162,700);
    var again=Input(me,"Confirm password","","Repeat your new password",19,188,747,"key");again.UseSystemPasswordChar=true;again.MaxLength=256;
    B(me,"Save password",586,253,180,42,async(_,_)=>await Perform(async()=>{
       if(next.Text!=again.Text)throw new Exception("Passwords do not match.");
       await session.Call(new("password","",next.Text));next.Clear();again.Clear();
    }),true);
    var update=Page("App updates");
    L(update,"ZonHack PDP Analyser",20,14,710,38,16,true);
    L(update,"Version "+Updates.VersionText,21,57,710,27,10,true,Teal);
    Caption(update,"GitHub repository",21,106,704);
    repo=Input(update,"GitHub repository",Updates.Repo,"https://github.com/owner/repository",19,132,747,"link");repo.ReadOnly=!session.Admin;
    if(session.Admin)B(update,"Save repository",586,190,180,40,async(_,_)=>await Perform(async()=>{
       await session.Call(new("me"));Updates.SetRepo(repo.Text);repo.Text=Updates.Repo;await Program.UpdateFeed.Check(true);
    }));
    L(update,"Download the latest version and restart when your runs are finished.",21,249,713,51,10,false,Slate);
    check=B(update,"Check updates",19,326,183,42,async(_,_)=>await Perform(async()=>{
       release=await Updates.Check();download.Enabled=release!=null;state.Text=release==null?"You have the latest version.":"Version "+release.version+" is ready to download.";
    }));
    download=B(update,"Install and restart",216,326,211,42,async(_,_)=>await Perform(async()=>{
       if(release==null)return;
       await Updates.Download(release);InstallRequested=true;DialogResult=DialogResult.OK;
    }),true);download.Enabled=false;
    state=L(this,"",20,568,603,60,9.4f,false,Slate);LongHint(state);
    B(this,"Sign out",20,587,140,40,(_,_)=>{if(!busy){SignOutRequested=true;DialogResult=DialogResult.OK;}});
    state.SetBounds(174,568,470,61);
    B(this,"Close",666,587,144,40,(_,_)=>Close());
    FormClosing+=(_,e)=>e.Cancel=busy&&DialogResult!=DialogResult.OK;
    Shown+=async(_,_)=>{if(Program.Test)return;await Perform(LoadUsers);};
 }
 void Selection(){
    if(toggle==null)return;
    var user=Selected;bool allowed=user!=null&&!user.Name.Equals(session.Actor.Name,StringComparison.OrdinalIgnoreCase)&&!busy;
    toggle.Enabled=reset.Enabled=promote.Enabled=allowed;toggle.Text=user?.Enabled==false?"Enable user":"Disable user";
 }
 public async Task LoadUsers(){
    if(!session.Admin)return;
    var reply=await session.Call(new("list"));people.Rows.Clear();
    foreach(var user in reply.Members??[]){int i=people.Rows.Add(user.Name,user.Admin?"Admin":"User",user.Enabled?"Active":"Disabled");people.Rows[i].Tag=user;}
    Selection();
 }
}
