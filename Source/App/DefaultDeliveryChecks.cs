using System.IO.Compression;
using Microsoft.Data.Sqlite;
using static PDP.Diagnostics;
namespace PDP;
static class DefaultDeliveryChecks {
 public static async Task Run(){
    string folder=Path.Combine(Home,"default-migration");string id;Config automatic=null;
    using(var state=new Vault(folder)){
       var p=new Project{Name="Existing project",ChangesOnly=true};p.C.Notify=false;p.C.SaveRuns=false;p.C.TaskId="task123";p.Own(state.Pc.Id);id=p.Id;
       p.Add(DateTime.UtcNow).State="Done";state.Pc.For(p).Trust(p);state.SavePc();state.Save(p);
       var json=JsonSerializer.SerializeToNode(p).AsObject();json.Remove("DeliveryDefaultsVersion");
       using var bytes=new MemoryStream();using(var gzip=new GZipStream(bytes,CompressionLevel.Fastest,true))JsonSerializer.Serialize(gzip,json);
       using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"workspace.db"),Pooling=false}.ToString());db.Open();
       using var cmd=db.CreateCommand();cmd.CommandText="UPDATE projects SET body=$body WHERE id=$id";cmd.Parameters.AddWithValue("$body",bytes.ToArray());cmd.Parameters.AddWithValue("$id",id);cmd.ExecuteNonQuery();
    }
    using(var state=new Vault(folder)){
       var p=state.Projects.Single();
       Check(p.C.Notify&&p.C.SaveRuns&&!p.ChangesOnly&&p.DeliveryDefaultsVersion==1,"Existing projects get automatic completion reports and per-run history");
       Check(new Engine(state).Trusted(p),"Default migration preserves an already reviewed connection");
       Check(!p.Jobs[0].NeedsSheet&&!p.Jobs[0].NeedsMessage,"Default migration does not resend previous completed reports");
       Check(Directory.GetFiles(Path.Combine(folder,"Backups"),"*.db").Length==1,"Automatic defaults keep a workspace backup");
       p.C.Notify=false;p.ChangesOnly=true;state.Save(p);
       using var editor=new EditProject(state,new Project(),true){Opacity=0,ShowInTaskbar=false};editor.Show();
       Check(editor.Value.C.Notify&&editor.Value.C.SaveRuns&&!editor.Value.ChangesOnly,"New project UI defaults to automatic delivery");
       automatic=editor.Value.C.Clone();Program.Capture(editor,"automatic-defaults");editor.Close();
    }
    using(var again=new Vault(folder))Check(!again.Projects[0].C.Notify&&again.Projects[0].ChangesOnly,"A later explicit opt-out is preserved on restart");
    int sent=0,reads=0;
    Api.Fake=(url,token,body)=>{
       if(body==null){reads++;if(url.Contains("/task/"))return JsonSerializer.SerializeToNode(new{team_id="100"});return JsonSerializer.SerializeToNode(new{teams=new[]{new{id="100",members=new[]{new{user=new{id=234}}}}}});}
       if(url.EndsWith("direct_message"))return JsonSerializer.SerializeToNode(new{id="test-channel"});
       string text=JsonSerializer.SerializeToNode(body)["comment_text"]?.ToString()??JsonSerializer.SerializeToNode(body)["content"]?.ToString()??"";
       Check(text.Contains("TEST MESSAGE")&&text.Contains("Demo project")&&!text.Contains("Checked"),"Test notification is clearly identified");
       sent++;return JsonSerializer.SerializeToNode(new{id=999});
    };
    try{
       var config=new Config{TaskId="task123",Members="234",Sheet="invalid-sheet-on-purpose",Notify=false};config.Protect("test-only-value");
       using var form=new Connections(config,"Demo project"){Opacity=0,ShowInTaskbar=false};form.Show();
       Check(sent==0,"Opening Connections never sends a test notification");
       var button=form.Controls.OfType<Button>().Single(b=>b.Text=="Send test message");button.PerformClick();
       for(int i=0;i<100&&!button.Enabled;i++)await Task.Delay(10);
       Check(sent==2&&reads==2&&form.Value.Workspace=="100","Test button sends to task and DM without a Google Sheet or ASIN run");
       Program.Capture(form,"send-test-message");form.Close();
       using var autoDb=new Vault(Path.Combine(Home,"auto-run-delivery"));
       using(var preview=new Connections(automatic,"WavesRx"){Opacity=0,ShowInTaskbar=false}){preview.Show();Program.Capture(preview,"connections-defaults");preview.Close();}
       automatic.Sheet=new string('S',35);automatic.TaskId="task123";automatic.Protect("test-only-value");
       var autoProject=new Project{Name="Automatic project",Items=["B000000001"],C=automatic};autoProject.Own(autoDb.Pc.Id);autoDb.Pc.For(autoProject).Trust(autoProject);autoDb.Save(autoProject);
       int messages=0,sheets=0;
       Api.Fake=(url,token,body)=>{if(body!=null)messages++;return JsonSerializer.SerializeToNode(new{id=999});};
       var runner=new Engine(autoDb){Probe=()=>Task.FromResult(true),TestRead=(asin,c)=>{var result=Record(asin,c);result["Buy Box"]="Winning";result["PDP Price"]=19.99;return Task.FromResult(result);},TestDeliverSheet=(job,c)=>{Check(c.SaveRuns,"Automatic report retains each run in history");sheets++;return Task.FromResult(c.Link());}};
       var job=autoProject.Add(DateTime.UtcNow,true);autoDb.Save(autoProject);await runner.Tick(true);
       Check(job.State=="Done"&&job.SheetDelivered&&job.MessageDelivered&&sheets==1&&messages==1,"A completed run automatically updates the Sheet and sends ClickUp");
       await runner.Tick(true);Check(sheets==1&&messages==1,"An already delivered run is not automatically sent again");
       var second=autoProject.Add(DateTime.UtcNow,true);autoDb.Save(autoProject);await runner.Tick(true);
       Check(second.SheetDelivered&&second.MessageDelivered&&second.Alerts==""&&sheets==2&&messages==2,"A later unchanged run is also automatically delivered");
    }finally{Api.Fake=null;}
 }
}
