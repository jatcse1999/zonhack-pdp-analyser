using static PDP.Diagnostics;
namespace PDP;
static class FeatureChecks {
 static JsonNode N(object value)=>JsonSerializer.SerializeToNode(value);
 static bool Reject(Action action){try{action();return false;}catch{return true;}}
 public static async Task Run(){
    await Messages();await Deletion();
 }
 static async Task Messages(){
    using var db=new Vault(Path.Combine(Home,"message-check"));
    var p=new Project{Name="Demo brand",Items=["B000000001","B000000002","B000000003"]};
    p.C.Seller="Demo brand";p.C.TaskId="task1";p.C.Workspace="100";p.C.Members="234";p.C.Notify=true;p.C.Protect("fake-message-token");p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);db.Save(p);
    var j=p.Add(DateTime.UtcNow,true);j.State="Done";j.NeedsMessage=true;j.Alerts="Price changed";j.SheetLink="https://example.invalid/report";
    foreach(var state in new[]{"Winning","CHECK"})j.Results.Add(new JsonObject{["ASIN"]="B000000001",["Buy Box"]=state,["Date"]="2026-12-21",["PDP Price"]="$19.99"});
    p.C.ReportTemplate="Hi {project}: {checked}/{total_asins}; winning {winning}; CHECK {check_count}; {run_id}\n{changes}\n{sheet_url}";
    var sent=new List<string>();
    Api.Fake=(url,token,body)=>{
       var json=N(body);
       if(url.EndsWith("direct_message"))return N(new{id="demo-channel"});
       var text=json["comment_text"]??json["content"];if(text!=null)sent.Add(text.ToString());
       return N(new{id=9988,date=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
    };
    try{
       await new Engine(db).Outbox(p);
       Check(sent.Count==2&&sent.All(s=>s.Contains("\nPrice changed\n")&&s.Contains("Hi Demo brand: 2/3; winning 1; CHECK 1; "+j.Code)&&s.Contains("Price changed")&&s.Contains(j.SheetLink))&&!j.NeedsMessage,"Custom report used for both task and DM, including a pending run");
       p.C.ReportTemplate="{seller} {unknown}";p.C.Seller="{project}";
       Check(MessageText.Completion(p.C,j.Results,"","",p,j)=="{project} {unknown}","Template data inserted once and unknown braces retained");
       p.C.ReportTemplate="";p.C.Seller="Demo brand";
       Check(MessageText.Completion(p.C,j.Results,"")==Api.Summary(p.C,j.Results,"")+"\n\nCHANGES\nNo changes detected.","Empty template keeps the standard report");
       p.Approvers="234";p.C.ApprovalTemplate="Hello team,\nStart {project} now?\nRemaining: {remaining}\nReason: {reason}";
       j.Wait("Internet unavailable");sent.Clear();
       await Approvals.Handle(p,j,db.Pc.Credentials(p));
       var prompt=sent.Single();
       Check(prompt.Contains("Hello team")&&prompt.Contains("Remaining: 1")&&prompt.Contains("RUN "+j.Code)&&prompt.Contains("SKIP "+j.Code)&&prompt.Contains("DELAY "+j.Code+" 30")&&j.State=="Awaiting","Custom approval keeps required run commands");
       p.C.ApprovalTemplate="{project}\n{approval_commands}";
       Check(MessageText.Approval(p,j,p.C).Split("RUN "+j.Code).Length==2,"Approval command placeholder has no duplicate footer");
       var request=N(new{user=new{id=234},date=j.Asked,comment_text="RUN "+j.Code});
       Check(Approvals.Apply(j,request,DateTime.UtcNow)&&j.State=="Approved","Custom approval still accepts the authorized reply");
       var copy=Vault.Decode(Vault.Encode(p));
       Check(copy.C.ApprovalTemplate==p.C.ApprovalTemplate,"Message templates survive project sync");
       using(var form=new MessageEditor(p){Opacity=0,ShowInTaskbar=false}){
          form.Show();form.Demo();Program.Capture(form,"messages");
          var save=form.Controls.OfType<Button>().Single(b=>b.Text=="Save messages");save.PerformClick();
          Check(form.DialogResult==DialogResult.OK&&form.Value.ReportTemplate.Contains("{project}")&&form.Value.ReportTemplate.Contains("\r\n"),"Message editor saves a custom report");
       }
       using(var form=new MessageEditor(p){Opacity=0,ShowInTaskbar=false}){form.Show();form.Demo(true);Program.Capture(form,"approval-message");form.Close();}
       using(var confirm=new DeleteProjectDialog(p){Opacity=0,ShowInTaskbar=false}){confirm.Show();Program.Capture(confirm,"delete");confirm.Close();}
    }finally{Api.Fake=null;}
 }
 static async Task Deletion(){
    using var first=new Vault(Path.Combine(Home,"delete-first"));
    var p=new Project{Name="Delete example",Enabled=true,Items=["B000000001"],Times="10:00",Zone="UTC"};
    p.Own(first.Pc.Id);first.Save(p);first.Pc.For(p).Trust(p);
    var done=p.Add(DateTime.UtcNow,true);done.State="Done";done.Results.Add(new JsonObject{["ASIN"]=p.Items[0],["Buy Box"]="Winning",["Date"]="2026-12-21"});done.Export(p.Id);first.Save(p);
    string csv=done.CsvPath(p.Id);
    string guard="",marker="";int tab=0;string[][] snapshot=null;
    Api.Fake=(url,token,body)=>{
       if(url.Contains("fields=properties"))return N(new{properties=new{title="Test"},sheets=tab==0?Array.Empty<object>():new object[]{new{properties=new{title="ZP_"+p.Id,sheetId=tab,gridProperties=new{rowCount=snapshot.Length}}}},namedRanges=tab==0?Array.Empty<object>():new object[]{new{name=marker,namedRangeId=guard}}});
       if(url.Contains("/values/"))return N(new{values=snapshot});
       var requests=N(body)["requests"].AsArray();
       foreach(var op in requests)if(op["updateNamedRange"]!=null&&op["updateNamedRange"]["namedRange"]["namedRangeId"].ToString()!=guard)throw new Exception("Stale version");
       foreach(var op in requests){
          if(op["addSheet"]!=null)tab=(int)op["addSheet"]["properties"]["sheetId"];
          if(op["addNamedRange"]!=null){guard=op["addNamedRange"]["namedRange"]["namedRangeId"].ToString();marker=op["addNamedRange"]["namedRange"]["name"].ToString();}
          if(op["updateCells"]!=null)snapshot=op["updateCells"]["rows"].AsArray().Select(r=>r["values"].AsArray().Select(c=>c["userEnteredValue"]["stringValue"].ToString()).ToArray()).ToArray();
       }
       return new JsonObject();
    };
    try{
       first.Pc.Connected=true;first.Pc.Sheet=new string('S',35);first.SavePc();await new Drive(first).Sync();
       using var second=new Vault(Path.Combine(Home,"delete-second"));second.Pc.Connected=true;second.Pc.Sheet=first.Pc.Sheet;second.SavePc();await new Drive(second).Sync();
       var remote=second.Projects.Single();remote.Name="Latest remote name";second.Save(remote);await new Drive(second).Sync();
       var stale=remote.Copy();stale.Revision=remote.Revision;
       first.Delete(p);
       Check(first.Projects.Count==0&&p.Deleted&&!p.Enabled&&!p.CanQueue()&&File.Exists(csv)&&first.History(p).Any(s=>s.Contains("before deletion")),"Delete removes project and schedule while preserving CSV and snapshot");
       using var restarted=new Vault(Path.Combine(Home,"delete-first"));
       Check(restarted.Projects.Count==0&&restarted.DeletedProjects.Single().Dirty,"Offline deletion survives restart");
       await new Drive(restarted).Sync();
       Check(marker=="removed_"+p.Id&&restarted.DeletedProjects.Single().Name=="Latest remote name","Deletion wins over a concurrent remote edit using a version marker");
       stale.Name="Unsynced old PC edit";second.Save(stale);await new Drive(second).Sync();
       Check(second.Projects.Count==0&&second.DeletedProjects.Count==1&&second.History(stale).Any(s=>s.Contains("synced deletion")),"Deletion reaches another PC and saves its unsynced snapshot");
       Check(Reject(()=>second.Save(stale))&&Reject(()=>p.Add(DateTime.UtcNow)),"Deleted project cannot be queued or silently restored");
       var oldRequests=Drive.Changes(stale,tab,snapshot.Length,"stale-version");
       Check(Reject(()=>Api.Fake(":batchUpdate","",new{requests=oldRequests})),"Old client cannot overwrite a deleted project");
       using var fresh=new Vault(Path.Combine(Home,"delete-fresh"));fresh.Pc.Connected=true;fresh.Pc.Sheet=first.Pc.Sheet;await new Drive(fresh).Sync();
       Check(fresh.Projects.Count==0&&fresh.DeletedProjects.Count==1,"Fresh PC does not restore a deleted project");
       var running=new Project{Name="Running"};running.Add(DateTime.UtcNow).State="Running";restarted.Save(running);
       Check(Reject(()=>restarted.Delete(running)),"Running project deletion blocked");
    }finally{Api.Fake=null;}
 }
}
