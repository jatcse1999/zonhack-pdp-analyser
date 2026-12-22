using static PDP.FieldsUI;
using static PDP.Theme;
using Microsoft.Win32;
namespace PDP;
sealed class PCSetup:Form {
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Run";
 public PCSetup(Vault db,Project selected){
   Base(this,"ZonHack   /   Drive & PC",764,638);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
   var pc=db.Pc;
   var card=Section(this,"Google Drive sync","sheet",16,16,732,309);
   string seed=Path.Combine(AppContext.BaseDirectory,"sync-link.txt");
   string url=pc.Sheet!=""?pc.Sheet:!Program.Test&&File.Exists(seed)?File.ReadAllText(seed).Trim():"";
   var sync=Switch(card,"Sync projects",pc.Connected,557,13,155);
   var (sheet,key,email)=Google(card,"Project sync spreadsheet",url,pc.Key);
   void Email(){
      if(Program.Test){email.Text="project-sync@example.invalid";return;}
      try{email.Text=Api.Key(new Config{Key=key.Text.Trim()}).Val("client_email");}catch{email.Text="Choose a service account JSON file.";}
   }
   key.TextChanged+=(_,_)=>Email();Email();
   L(card,"Use this spreadsheet on every PC. Give the account above Editor access.",19,248,538,48,9.5f,false,Slate);
   B(card,"Open sync file",565,253,149,38,(_,_)=>{try{Data.Open(new Config{Sheet=sheet.Text}.Link());}catch(Exception ex){email.Text=Err(ex);}});
   var local=Section(this,"This PC","pc",16,338,732,211);
   var cap=Caption(local,"PC role for "+(selected?.Name??"the selected project"),20,55,688);
   var role=Choice(local,"PC role",18,79,333,"pc");role.Enabled=selected!=null;
   role.Items.AddRange(["Viewer","Backup • take over after 8 min offline","Primary • run on this PC"]);
   role.SelectedIndex=selected==null?0:pc.For(selected).Viewer?0:selected.Owner==pc.Id?2:pc.For(selected).Backup?1:0;
   L(local,"On a new PC, add local credentials and review the project before running it.",368,72,346,55,9.3f,false,Slate);
   using var existing=Program.Test?null:Registry.CurrentUser.OpenSubKey(Reg);
   string oldStartup=existing?.GetValue("ZonHackPDP4") as string;
   var start=Switch(local,"Start in the system tray when I sign in to Windows",oldStartup!=null,19,130,686);
   var tray=Switch(local,"Keep scheduling in the tray when I close the window",pc.Background,19,164,686);
   var status=L(this,"Save & sync tests access. Credentials stay on this PC.",18,555,437,72,9.4f,false,Slate);
   LongHint(status);
   CancelButton=B(this,"Cancel",469,571,110,42,(_,_)=>DialogResult=DialogResult.Cancel);
   var save=B(this,"Save & sync",589,571,159,42,(_,_)=>{},true);bool testing=false;
   FormClosing+=(_,e)=>e.Cancel=testing;
   save.Click+=async(_,_)=>{
     save.Enabled=false;testing=true;
     try{
        var c=new Config{Sheet=sheet.Text.Trim(),Key=key.Text.Trim()};
        bool on=sync.Checked;int mode=role.SelectedIndex;
        if(pc.Connected&&!on&&db.Projects.Any(x=>x.Enabled||x.Jobs.Any(j=>!j.Finished)))throw new Exception("Pause schedules and finish queued work before disconnecting.");
        if(on){
           if(pc.Sheet!=""&&new Config{Sheet=pc.Sheet}.SheetId()!=c.SheetId()&&db.AllProjects.Any(x=>x.Revision!=""))throw new Exception("Use the original workbook for this workspace.");
           if(db.Projects.Any(x=>x.C.Sheet!=""&&x.C.SheetId()==c.SheetId()))throw new Exception("Choose a sync file separate from product reports.");
           status.Text="Checking service account access…";
           await Api.Request("https://sheets.googleapis.com/v4/spreadsheets/"+c.SheetId()+Drive.Meta,await Api.Authenticate(c));
        }
        if(selected!=null&&selected.Running&&mode==2&&selected.Owner!=pc.Id&&DateTime.UtcNow-selected.Beat<TimeSpan.FromMinutes(15))throw new Exception("Another PC has an active run. Wait until the run finishes.");
        if(start.Checked?oldStartup!="\""+Environment.ProcessPath+"\" --tray":oldStartup!=null){
           using var k=Registry.CurrentUser.CreateSubKey(Reg);
           if(start.Checked)k.SetValue("ZonHackPDP4","\""+Environment.ProcessPath+"\" --tray");
           else k.DeleteValue("ZonHackPDP4",false);
        }
        pc.Background=tray.Checked;pc.Connected=on;pc.Key=c.Key;if(on)pc.Sheet=c.Link();
        if(selected!=null){
           var a=pc.For(selected);a.Viewer=mode==0;a.Backup=mode==1;
           if(mode==2&&selected.Owner!=pc.Id){
              foreach(var j in selected.Jobs.Where(x=>x.State is "Running" or "Queued" or "Approved"))j.Wait("PC changed");
              selected.Own(pc.Id);selected.Log("Primary PC changed");db.Save(selected);
           }
           if(mode!=2&&selected.Owner==pc.Id){selected.Owner="";selected.Machine="Unassigned";selected.Beat=DateTime.UtcNow;db.Save(selected);}
        }
        db.SavePc();testing=false;DialogResult=DialogResult.OK;
     }catch(Exception ex){status.Text=Err(ex);status.ForeColor=Rust;}finally{testing=false;save.Enabled=true;}
   };
 }
}
