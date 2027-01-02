using static PDP.Diagnostics;
namespace PDP;
static class OfflineChecks {
 public static async Task Run(){
    using var db=new Vault(Path.Combine(Home,"offline-guard"));
    var p=new Project{Name="Offline guard",Enabled=true,Items=["B000000001"],Marketplaces=new(){{"US","90210"},{"CA","M5A 1A1"},{"UK","SW1A 1AA"}},Approvers="123"};
    p.C.TaskId="offline-demo";p.C.Protect("test-offline-key");p.C.Notify=true;p.C.Sheet=new string('S',30);p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);db.SavePc();db.Save(p);
    bool online=false,approve=false;int reads=0,sheets=0,access=0,prompts=0,reports=0;
    var engine=new Engine(db){Probe=()=>Task.FromResult(online),AccessCheck=()=>{access++;return Task.CompletedTask;}};
    engine.TestRead=(asin,c)=>{reads++;var row=Record(asin,c);row["Buy Box"]="Winning";return Task.FromResult(row);};
    engine.TestDeliverSheet=(j,c)=>{sheets++;return Task.FromResult(c.Link()+"#gid="+p.Jobs.IndexOf(j));};
    p.Add(DateTime.UtcNow,true);db.Save(p);
    var previous=Api.Fake;
    Api.Fake=(url,token,body)=>{
       if(body!=null){
          string message=JsonSerializer.SerializeToNode(body)["comment_text"]?.ToString()??"";
          if(message.Contains("Run approval"))prompts++;else reports++;
          return JsonSerializer.SerializeToNode(new{id=1000+prompts,date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
       }
       return JsonSerializer.SerializeToNode(new{comments=approve?p.Jobs.Select(j=>new{user=new{id=123},date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),comment_text="RUN "+j.Code}).ToArray():[]});
    };
    try{
       await engine.Tick(true);
       Check(engine.Offline&&engine.Current.StartsWith("OFFLINE")&&p.Jobs.All(j=>j.State=="Missed")&&p.Enabled,"Offline mode holds all marketplaces and keeps the saved schedule enabled");
       Check(reads==0&&sheets==0&&prompts==0&&reports==0&&access==0,"Offline mode performs no ASIN reads, cloud deliveries, approval posts or remote account checks");
       var pending=new Project{C=p.C.Clone()};var job=pending.Add(DateTime.UtcNow,true);job.State="Done";job.Results.Add(Record(job.Items.FirstOrDefault()??"B000000001",job.Options));job.NeedsSheet=job.NeedsMessage=true;
       await engine.Outbox(pending);
       Check(job.NeedsSheet&&job.NeedsMessage&&sheets==0&&reports==0,"Direct delivery requests retain their pending flags while known offline");
       online=true;await engine.Tick(true);
       Check(!engine.Offline&&p.Jobs.All(j=>j.State=="Awaiting")&&prompts==3&&reads==0,"Reconnection requests marketplace approvals without silently starting scans");
       approve=true;for(int i=0;i<3;i++)await engine.Tick(true);
       Check(p.Jobs.All(j=>j.State=="Done")&&reads==3&&sheets==3&&reports==1,"Approval resumes the held markets and sends one combined summary after completion");
       await engine.Tick(true);Check(reports==1,"Reconnect polling does not duplicate an already delivered combined report");
       engine.Probe=()=>throw new HttpRequestException("mock disconnected");await engine.Tick(true);
       Check(engine.Offline&&reads==3&&reports==1,"A failing connectivity probe fails closed into offline mode");
       using(var ui=new Dashboard(db){Opacity=0,ShowInTaskbar=false}){
          ui.Show();ui.Demo(0);
          var runner=(Engine)typeof(Dashboard).GetField("engine",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui);runner.Probe=()=>Task.FromResult(false);await runner.Tick(true);
          var buttons=(Dictionary<string,Button>)typeof(Dashboard).GetField("buttons",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui);
          Check(!buttons["run"].Enabled&&!buttons["all"].Enabled&&!buttons["sync"].Enabled&&buttons["edit"].Enabled,"Offline dashboard disables run and sync controls while keeping project editing available");
          var grid=(DataGridView)typeof(Dashboard).GetField("table",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui);
          Check(grid.Rows[0].Cells[7].Value.ToString()=="Offline • Runs off","Project status identifies that runs are off while offline");
          Program.Capture(ui,"offline-dashboard");ui.Close();
       }
       using(var edit=new EditProject(db,p,canRun:false){Opacity=0,ShowInTaskbar=false}){
          IEnumerable<Control> All(Control root)=>root.Controls.Cast<Control>().SelectMany(c=>new[]{c}.Concat(All(c)));
          edit.Show();Check(!All(edit).OfType<Button>().Single(b=>b.Text=="Save and run").Enabled&&All(edit).OfType<Button>().Single(b=>b.Text=="Save project").Enabled,"Offline project editor allows Save project but disables Save and run");edit.Close();
       }
    }finally{Api.Fake=previous;}
    await MidRun();
 }
 static async Task MidRun(){
    using var db=new Vault(Path.Combine(Home,"offline-mid-run"));
    var p=new Project{Name="Mid-run guard",Items=Enumerable.Range(1,6).Select(i=>"B"+i.ToString("D9")).ToArray()};p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);db.Save(p);
    bool online=true;var seen=new List<string>();
    var engine=new Engine(db){Probe=()=>Task.FromResult(online)};
    engine.TestRead=(asin,c)=>{seen.Add(asin);var row=Record(asin,c);row["Buy Box"]="Winning";if(seen.Count==1)online=false;return Task.FromResult(row);};
    var job=p.Add(DateTime.UtcNow,true);db.Save(p);await engine.Tick(true);
    Check(engine.Offline&&seen.Count==1&&job.Results.Count==1&&job.State=="Missed"&&File.ReadAllLines(job.CsvPath(p.Id)).Length==2,"Internet loss after one valid ASIN stops before the next ASIN and saves the completed observation");
    var restored=Vault.Decode(Vault.Encode(p));Check(restored.Jobs[0].Results.Count==1&&restored.Jobs[0].Items.Length==6,"Interrupted run checkpoint preserves the remaining ASIN list");
    online=true;await engine.Tick(true);Check(seen.Count==1&&job.State=="Missed","Internet returning alone does not resume an unapproved interrupted run");
    job.State="Approved";job.Ready=DateTime.UtcNow;db.Save(p);await engine.Tick(true);
    Check(job.State=="Done"&&seen.Count==6&&seen.Distinct().Count()==6&&job.Results.Count==6,"An approved resume processes only the remaining ASINs without duplicating saved results");
 }
}
