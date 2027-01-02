using static PDP.Diagnostics;
namespace PDP;
static class Checks {
 public static async Task Run(){
    Updates.Test();await Session.Exercise();
    using var db=new Vault(Home);
    var now=DateTime.UtcNow;
    var p=new Project{Name="WavesRx",Enabled=true,Times="09:00, 14:30",Zone="UTC",Items=["B000000001","B000000002"],Approvers="123"};
    p.Own(db.Pc.Id);p.C.TaskId="demo";p.C.Key="private-key-test";p.C.Protect("demo-secret");db.Pc.For(p).Trust(p);db.SavePc();
    p.Cursor=now.Date.AddDays(-1).AddHours(8);var at=p.Cursor.AddHours(2);
    Check(p.Scan(at,p.Cursor,false)&&p.Jobs.Count==1&&p.Jobs[0].State=="Missed","Offline slot becomes missed");
    Check(!p.Scan(at.AddSeconds(1),at,true)&&p.Jobs.Count==1,"No duplicate on reconnect");
    var j=p.Jobs[0];var packed=Vault.Decode(Vault.Encode(p));
    Check(packed.C.Key==""&&packed.C.Encrypted==""&&packed.Jobs[0].Options.Key=="","Project excludes credentials");
    p.Enabled=false;db.Save(p);db.Version(p,"test");Check(db.History(p).Count>=2,"Backup and versions");
    Check(db.Load(p,db.History(p)[0]).Items.Length==2,"Restore snapshot");
    JsonNode N(object data)=>JsonSerializer.SerializeToNode(data);
    var payload=new List<string>();int sent=0;
    var engine=new Engine(db){Probe=()=>Task.FromResult(true)};
    Api.Fake=(url,token,body)=>{
       if(url.Contains("/reply"))return N(new{comments=new[]{new{id=50,user=new{id=123},date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),comment_text="DELAY "+j.Code+" 30"}}});
       if(body==null)return N(new{comments=Array.Empty<object>()});
       sent++;payload.Add(JsonSerializer.Serialize(body));return N(new{id=444,date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
    };
    await engine.Tick(true);
    Check(j.State=="Awaiting"&&sent==1&&payload[0].Contains(j.Code),"Missed run sends one approval request");
    JsonNode Reply(int id,string text,long date)=>N(new{user=new{id},date,comment_text=text});
    Check(!Approvals.Apply(j,Reply(900,"RUN "+j.Code,j.Asked),DateTime.UtcNow),"Reject unauthorized member");
    Check(!Approvals.Apply(j,Reply(123,"RUN "+j.Code,j.Asked-1),DateTime.UtcNow),"Reject stale reply");
    Check(!Approvals.Apply(j,Reply(123,"RUN WRONG",j.Asked),DateTime.UtcNow),"Reject different ticket");
    await engine.Tick(true);Check(j.State=="Delayed"&&sent==1&&j.Ready>now.AddMinutes(29),"Threaded DELAY keeps job on hold");
    j.State="Awaiting";Check(Approvals.Apply(j,Reply(123,"RUN "+j.Code,j.Asked),DateTime.UtcNow)&&j.State=="Approved","Authorized RUN");
    Check(!Approvals.Apply(j,Reply(123,"SKIP "+j.Code,j.Asked),DateTime.UtcNow),"Cannot reuse approval");
    j.State="Awaiting";Check(Approvals.Apply(j,Reply(123,"SKIP "+j.Code,j.Asked),DateTime.UtcNow)&&j.State=="Skipped","Authorized SKIP");
    var normal=new Project{Times="10:00",Zone="UTC",Cursor=at.AddMinutes(-1),Enabled=true};
    Check(normal.Scan(at,at.AddHours(-2),true)&&normal.Jobs[0].State=="Queued","On-time automatic queue");
    normal.Cursor=at;normal.Scan(at.AddDays(1),at.AddDays(1).AddMinutes(1),true);
    Check(normal.Jobs.Last().State=="Missed","Missed during shutdown");
    var partial=p.Add(now);partial.State="Running";partial.Results.Add(Record(p.Items[0],p.C));db.Save(p);
    var recovered=new Engine(db);
    Check(partial.State=="Missed"&&partial.Results.Count==1,"Recover progress without auto-resuming");
    string guard="";int tab=0;string[][] snapshot=null;
    Api.Fake=(url,token,body)=>{
       if(url.Contains("fields=properties"))return N(new{properties=new{title="Test"},sheets=tab==0?Array.Empty<object>():new object[]{new{properties=new{title="ZP_"+p.Id,sheetId=tab,gridProperties=new{rowCount=snapshot.Length}}}},namedRanges=tab==0?Array.Empty<object>():new object[]{new{name="guard_"+p.Id,namedRangeId=guard}}});
       if(url.Contains("/values/"))return N(new{values=snapshot});
       var req=N(body)["requests"].AsArray();
       foreach(var op in req){
          if(op["addSheet"]!=null)tab=(int)op["addSheet"]["properties"]["sheetId"];
          if(op["deleteNamedRange"]!=null&&op["deleteNamedRange"]["namedRangeId"].ToString()!=guard)throw new Exception("Stale version");
          if(op["addNamedRange"]!=null)guard=op["addNamedRange"]["namedRange"]["namedRangeId"].ToString();
          if(op["updateCells"]!=null)snapshot=op["updateCells"]["rows"].AsArray().Select(r=>r["values"].AsArray().Select(c=>c["userEnteredValue"]["stringValue"].ToString()).ToArray()).ToArray();
       }
       return new JsonObject();
    };
    db.Pc.Connected=true;db.Pc.Sheet=new string('S',35);
    await engine.Drive.Sync();
    using var second=new Vault(Path.Combine(Home,"other"));
    second.Pc.Sheet=db.Pc.Sheet;second.Pc.Connected=true;
    var other=new Engine(second);await other.Drive.Sync();
    var remote=second.Projects.Single();
    Check(remote.Id==p.Id&&remote.Jobs.Last().Results.Count==1&&!other.Owner(remote)&&!other.Trusted(remote),"PC 2 restores project and history as viewer");
    p.Name="WavesRx US";db.Save(p);await engine.Drive.Sync();
    remote.Name="Conflicting edit";second.Save(remote);await other.Drive.Sync();
    Check(second.Projects.Single().Name==p.Name&&second.History(remote).Any(x=>x.Contains("conflict")),"Concurrent edits preserved in Versions");
    Api.Fake=null;
    await EndToEnd();
    await Repeated();
    await ArchiveTest();
    if(Environment.GetEnvironmentVariable("ZH_READ") is string sync){
        try{var c=new Config{Sheet=sync};await Api.Request("https://sheets.googleapis.com/v4/spreadsheets/"+c.SheetId()+Drive.Meta,await Api.Authenticate(c));Log("Dedicated workbook readable");}
        catch(Exception e){Log("Dedicated workbook: "+Err(e));}
    }
    db.Pc.Connected=false;
    p.Name="WavesRx";p.Enabled=true;p.Zone="Bangladesh Standard Time";p.C.Seller="WavesRx";
    p.C.Skus["B000000001"]="WAVES-001";p.C.Skus["B000000002"]="00042";
    p.Items=Enumerable.Range(1,85).Select(i=>"B"+i.ToString("D9")).ToArray();
    var two=p.CloneProject(db.Pc.Id);two.Name="Starbond";two.Items=p.Items.Take(60).ToArray();two.Enabled=true;two.Times="10:00";db.Pc.For(two).Trust(two);db.Save(two);
    var three=p.CloneProject(db.Pc.Id);three.Name="Sample project";three.Items=p.Items.Take(15).ToArray();db.Pc.For(three).Trust(three);db.Save(three);
    using var dash=new Dashboard(db){ShowInTaskbar=false,Opacity=0};dash.Show();dash.Demo(0);Program.Capture(dash,"dashboard");
    dash.Demo(1);Program.Capture(dash,"queue");dash.Demo(0,true);Program.Capture(dash,"dark");
    dash.ClientSize=new Size(972,584);dash.Demo(0);Program.Capture(dash,"small");
    void VerifyLayout(Control root){
       foreach(Control c in root.Controls){
          if(!c.Visible)continue;
          if(c is EntryFrame){
             if(c.Controls[0].Width<30||c.Controls[0].Height<12)throw new Exception("Invalid input size");
             foreach(Control peer in root.Controls)
                if(peer!=c&&peer.Visible&&peer.Bounds.IntersectsWith(c.Bounds))throw new Exception("Field "+c.Controls[0].AccessibleName+" overlaps "+peer.Text);
          }else VerifyLayout(c);
       }
    }
    using(var result=new ReportView(j){ShowInTaskbar=false,Opacity=0}){
       result.Show();VerifyLayout(result);result.Close();
    }
    using var form=new EditProject(db,p){ShowInTaskbar=false,Opacity=0};form.Show();VerifyLayout(form);Program.Capture(form,"project");form.Schedule.TestPlan();VerifyLayout(form);Program.Capture(form,"repeat");
    var save=form.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).OfType<Button>().Single(b=>b.Text=="Save and run");
    save.PerformClick();
    Check(form.RunAfterSave&&form.DialogResult==DialogResult.OK&&form.Value.Times=="08:00, 10:00, 12:00, 14:00, 16:00, 18:00, 20:00","Save and run stores the interval plan");
    form.Close();
    using var again=new EditProject(db,form.Value){ShowInTaskbar=false,Opacity=0};again.Show();
    var draft=new Project();again.Schedule.Apply(draft);Check(draft.Interval==120&&draft.Times==form.Value.Times&&draft.Enabled,"Saved editor restores interval mode");again.Close();
    using(var validate=new EditProject(db,p,true){ShowInTaskbar=false,Opacity=0}){
       validate.Show();
       var submit=validate.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).OfType<Button>().Single(b=>b.Text=="Save project");
       submit.PerformClick();
       var name=validate.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).OfType<EntryFrame>().Single(t=>t.Controls[0].AccessibleName=="Project name");
       Check(name.Invalid&&validate.DialogResult!=DialogResult.OK,"Empty name gets field feedback");
       name.Controls[0].Text="Test";Check(!name.Invalid,"Editing clears field warning");
       validate.Close();
    }
    db.Pc.Sheet="https://docs.google.com/spreadsheets/d/EXAMPLE_project_sync_file_2026/edit";db.Pc.Connected=true;
    using(var drive=new PCSetup(db,p){Opacity=0,ShowInTaskbar=false}){
       drive.Show();drive.Update();VerifyLayout(drive);Program.Capture(drive,"drive");drive.Close();
    }
    using(var links=new Connections(new Config{Sheet="https://docs.google.com/spreadsheets/d/EXAMPLE_product_reports/edit"}){Opacity=0,ShowInTaskbar=false}){
       links.Show();links.Update();VerifyLayout(links);Program.Capture(links,"connections");links.Close();
    }
    Log("PASS • Input bounds in both schedule modes, Drive and connections");
    using var splash=new Splash{Opacity=0};splash.Show();Program.Capture(splash,"splash");splash.Close();dash.Close();
    db.Backup();
    Check(Directory.GetFiles(Path.Combine(Home,"Backups"),"before-update-*.db").Length==1,"Workspace backup before update");
    await FeatureChecks.Run();
    await StartupChecks.Run();
    await ReportChecks.Run();
    await ClickUpChecks.Run();
    await MenuChecks.Run();
    await DeliveryChecks.Run();
    await DefaultDeliveryChecks.Run();
    await MultiMarketChecks.Run();
    await CatalogChecks.Run();
    await OfflineChecks.Run();
    Log("ZonHack tests completed");
 }
 static async Task ArchiveTest(){
    var rows=new List<JsonNode>();var tabs=new List<JsonNode>();
    JsonNode N(object data)=>JsonSerializer.SerializeToNode(data);
    JsonNode Values(JsonNode row)=>N(row.AsArray().Take(3).Select(c=>c["userEnteredValue"]?["stringValue"]?.ToString()??"").ToArray());
    Api.Fake=(url,token,body)=>{
        if(url.Contains("fields=sheets(properties"))return N(new{sheets=tabs});
        if(url.Contains("fields=sheets(data"))return N(new{sheets=new[]{new{data=new[]{new{rowData=new[]{new{values=rows[0].AsArray().Select(c=>new{formattedValue=c["userEnteredValue"]["stringValue"].ToString(),note=c["note"]?.ToString()}).ToArray()}}}}}}});
        if(url.Contains("/values/")){
           var m=Regex.Match(Uri.UnescapeDataString(url),@"!A(\d+):C");
           return N(new{values=rows.Skip(m.Success?int.Parse(m.Groups[1].Value)-1:0).Select(Values).ToArray()});
        }
        foreach(var op in N(body)["requests"].AsArray()){
          if(op["addSheet"]!=null)tabs.Add(op["addSheet"].DeepClone());
          if(op["updateCells"] is JsonNode u){
             if((int)u["start"]["rowIndex"]==0&&(int)u["start"]["columnIndex"]==41){rows[0].AsArray().Add(u["rows"][0]["values"][0].DeepClone());continue;}
             if((int)u["start"]["rowIndex"]!=rows.Count)throw new Exception("Unexpected log overwrite");
             rows.Add(u["rows"][0]["values"].DeepClone());
          }
        }
        return new JsonObject();
    };
    try{
       var p=new Project();p.C.Sheet=new string('S',35);p.C.Columns=["PDP Price"];p.C.SaveRuns=true;
       var sheets=new Sheets(p.C);var now=DateTime.UtcNow.Date;
       for(int i=0;i<2;i++){
          var j=p.Add(now.AddHours(i));var d=Record("B000000001",p.C);d["PDP Price"]=40+i;d["Sold by"]="private";j.Results.Add(d);
          await sheets.Archive(j);await sheets.Archive(j);
       }
       Check(rows.Count==3&&tabs.Count==1&&rows[2][8]["userEnteredValue"]["numberValue"].ToString()=="41"&&rows[1][7]["userEnteredValue"]==null,"Run history keeps both same-day values, filters fields and ignores retries");
       rows[0].AsArray().RemoveAt(41);tabs[0]["properties"]["gridProperties"]["columnCount"]=41;
       await sheets.Archive(p.Jobs.Last());
       Check(rows.Count==3&&rows[0].AsArray().Count==42&&rows[0][41]["userEnteredValue"]["stringValue"].ToString()=="SKU","Legacy run history adds SKU without changing saved rows");
    }finally{Api.Fake=null;}
 }
 static async Task Repeated(){
    using var db=new Vault(Path.Combine(Home,"daily"));
    var d=new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc);
    var p=new Project{Name="Repeated",Zone="Bangladesh Standard Time",Items=["B000000004"],Enabled=true,Days=62,Times=Plan.Generate(480,1200,120),Interval=120,StartMinute=480,EndMinute=1200,Cursor=d};
    var times=p.Slots(d,d.AddDays(1)).ToArray();
    Check(times.Length==7&&times.First()==d.AddHours(2)&&times.Last()==d.AddHours(14),"Multiple daily times in Dhaka");
    Check(p.Slots(d,d.AddDays(7)).Count()==35,"Weekdays exclude weekend");
    Check(Plan.Generate(510,600,60)=="08:30, 09:30","Interval does not run past end");
    bool caught=false;try{Plan.Generate(1300,400,15);}catch{caught=true;}Check(caught,"Reject reversed time range");
    p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);
    var engine=new Engine(db){Probe=()=>Task.FromResult(true)};
    engine.TestRead=(asin,c)=>{var row=Record(asin,c);row["Buy Box"]="Winning";return Task.FromResult(row);};
    p.Scan(times.First(),d,true);p.Scan(times[1],d,true);p.Scan(times[1],d,true);
    Check(p.Jobs.Count==2&&!p.CanQueue(),"Exactly one job per schedule slot");
    p.Enabled=false;db.Save(p);
    await engine.Tick();await engine.Tick();
    Check(p.Jobs.All(j=>j.State=="Done")&&p.CanQueue(),"Independent scheduled runs");
    var held=p.Add(d,false,"Offline");
    Check(p.CanQueue(),"Pending approval stays separate from fresh manual runs");
    p.Add(DateTime.UtcNow,true);await engine.Tick();
    p.Add(DateTime.UtcNow,true);await engine.Tick();
    Check(p.Jobs.Count(j=>j.State=="Done")==4&&held.State=="Missed"&&p.Jobs.Where(j=>j.State=="Done").Select(j=>j.CsvPath(p.Id)).Distinct().Count()==4,"Repeated manual runs preserve history and approval");
    var copy=Vault.Decode(Vault.Encode(p));Check(copy.Interval==120&&copy.Times==p.Times&&copy.EndMinute==1200,"Interval round trip");
 }
 static async Task EndToEnd(){
    string dir=Path.Combine(Home,"recovery");
    int reads=0;
    bool online=true;
    var t=DateTime.UtcNow;
    string id="";
    using(var state=new Vault(dir)){
       var test=new Project{Name="Test",Enabled=true,Times=t.ToString("HH:mm"),Zone="UTC",Cursor=t.AddMinutes(-1),Items=["B000000001","B000000002","B000000003"],Approvers="234"};
       id=test.Id;test.Own(state.Pc.Id);test.C.Protect("fake-test");test.C.TaskId="test123";
       state.Pc.For(test).Trust(test);state.SavePc();state.Save(test);
       var scheduler=new Engine(state){Started=t.AddMinutes(-2),Probe=()=>Task.FromResult(online)};
       scheduler.TestRead=(asin,opts)=>{
          reads++;var d=Record(asin,opts);
          if(reads==1)d["Buy Box"]="Winning";else online=false;
          return Task.FromResult(d);
       };
       await scheduler.Tick();
       Check(test.Jobs.Count==1&&test.Jobs[0].Results.Count==1&&test.Jobs[0].State=="Missed","Scheduled run loses internet and checkpoints ASIN 1");
    }
    using var restored=new Vault(dir);
    var back=restored.Projects.Single();var job=back.Jobs.Single();
    var runner=new Engine(restored){Probe=()=>Task.FromResult(online)};
    var scanned=new List<string>();
    runner.TestRead=(asin,c)=>{
       scanned.Add(asin);var d=Record(asin,c);
       if(scanned.Count==1)d["Check Notes"]="Amazon CAPTCHA";else d["Buy Box"]="Winning";
       return Task.FromResult(d);
    };
    int prompts=0;
    Api.Fake=(url,token,body)=>{
       if(body!=null){prompts++;return JsonNode.Parse("{\"id\":9888}");}
       if(url.Contains("reply"))return JsonSerializer.SerializeToNode(new{comments=new[]{new{user=new{id=234},date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),comment_text="RUN "+job.Code}}});
       return JsonNode.Parse("{\"comments\":[]}");
    };
    try{
       await runner.Tick();Check(prompts==0&&scanned.Count==0,"No request or run offline");
       online=true;await runner.Tick();Check(prompts==1&&scanned.Count==0&&job.State=="Awaiting","Reconnected and waiting for authorization");
       await runner.Tick(true);
       Check(prompts==1&&scanned.SequenceEqual(back.Items.Skip(1))&&job.State=="Done"&&job.Results[1].Val("Buy Box")=="CHECK"&&File.ReadAllLines(job.CsvPath(id)).Length==4,"RUN resumes remaining ASINs and continues after CAPTCHA");
    }finally{Api.Fake=null;}
 }
}
