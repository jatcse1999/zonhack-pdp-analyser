namespace PDP;
sealed class Engine {
    public readonly Vault DB;
    public readonly Drive Drive;
    public Device PC=>DB.Pc;
    public Action<string> Refresh=_=>{};
    public bool Busy,Online,Pause,Running;
    public string Current="",LastError="";
    public DateTime Started=DateTime.UtcNow;
    DateTime nextSync,nextApproval,retry;
    bool probed;
    public bool ConnectionChecked=>probed;
    public bool Offline=>probed&&!Online;
    public const string OfflineMessage="OFFLINE • Runs are off. Waiting for internet; interrupted runs need approval.";
    internal Func<string,Config,Task<JsonObject>> TestRead;
    internal Func<Job,Config,Task<string>> TestDeliverSheet;
    readonly Dictionary<string,DateTime> asked=new();
    public Func<Task<bool>> Probe=Internet;
    public Func<Task> AccessCheck=()=>Task.CompletedTask;
    static readonly HttpClient network=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(4)};
    static async Task<bool> Internet(){
        if(!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())return false;
        foreach(var target in new[]{(url:"https://www.google.com/generate_204",text:""),(url:"http://www.msftconnecttest.com/connecttest.txt",text:"Microsoft Connect Test")}){
           try{
              using var r=await network.GetAsync(target.url);
              if(target.text==""&&r.StatusCode==System.Net.HttpStatusCode.NoContent)return true;
              if(target.text!=""&&r.StatusCode==System.Net.HttpStatusCode.OK&&(await r.Content.ReadAsStringAsync()).Trim()==target.text)return true;
           }catch{}
        }
        return false;
    }
    public async Task<bool> CheckInternet(){
       try{Online=await Probe();}catch{Online=false;}
       probed=true;
       if(!Online)Drive.Status=PC.Connected?"Offline • pending":"Local only";
       return Online;
    }
    public Engine(Vault db){
        DB=db;Drive=new(db);
        foreach(var p in DB.Projects.Where(Owner)){
           bool change=false;
           foreach(var j in p.Jobs.Where(j=>j.State is "Running" or "Approved" or "Queued")){
              j.Wait("Interrupted before restart");change=true;
           }
           if(change){p.Log("Recovery requires approval");DB.Save(p);}
        }
    }
    public bool Owner(Project p)=>!p.Deleted&&p.Owner==PC.Id&&!PC.For(p).Viewer;
    public bool Trusted(Project p)=>PC.For(p).Trusted==Access.Route(p);
    public void Status(string text){Current=text;Refresh(text);}
    public void Alert(Project p,string why){
       if(p.Trouble!=why){p.Trouble=why;p.Log(why);DB.Save(p);}
       LastError=p.Name+" • "+why;Status(LastError);
    }
    void Scan(DateTime now){
       foreach(var p in DB.Projects.Where(Owner)){
          bool edit=p.Scan(now,Started,Online);
          foreach(var j in p.Jobs.Where(j=>!j.Finished)){
             string old=j.State;
             if(j.State=="Delayed"&&j.Ready<=now){
                if(!Online||j.Ready<Started||now-j.Ready>TimeSpan.FromSeconds(75))j.Wait("Delayed start missed");
                else j.State="Approved";
             }
             if(!Online&&j.State is "Queued" or "Approved")j.Wait("Internet unavailable");
             if(old!=j.State){edit=true;p.Log(j.State+" • "+j.Code+" "+j.Reason);}
          }
          if(edit)DB.Save(p);
       }
    }
    public async Task Tick(bool force=false){
       if(Busy)return;Busy=true;
       try{
          bool prior=Online,known=probed;
          await CheckInternet();
          var now=DateTime.UtcNow;
          if(known&&!prior&&Online){
             foreach(var p in DB.Projects.Where(Owner))if(p.Scan(now,Started,false))DB.Save(p);
          }
          probed=true;LastError="";Scan(now);
          if(!Online){
             Drive.Status=PC.Connected?"Offline • pending":"Local only";
             Status(OfflineMessage);return;
          }
          await AccessCheck();
          if(!prior)force=true;
          if(PC.Connected&&(force||now>=nextSync||DB.AllProjects.Any(p=>p.Dirty))){
              await Drive.Sync();nextSync=DateTime.UtcNow.AddSeconds(50);
              foreach(var p in DB.Projects.ToArray()){
                 if(!Owner(p)&&PC.For(p).Backup&&!PC.For(p).Viewer&&Trusted(p)&&now-p.Beat>TimeSpan.FromMinutes(p.Running?15:8)){
                    p.Own(PC.Id);p.Log("Backup PC assumed ownership");DB.Save(p);
                    foreach(var j in p.Jobs.Where(j=>j.State is "Queued" or "Approved" or "Running"))j.Wait("Backup takeover");
                    DB.Save(p);
                 }
                 if(Owner(p)&&now-p.Beat>TimeSpan.FromMinutes(2)){p.Beat=now;DB.Save(p);}
              }
              Scan(now);
          }
          if(PC.Connected&&DB.AllProjects.Any(x=>x.Dirty))await Drive.Sync();
          bool poll=force||now>=nextApproval;
          if(poll)nextApproval=now.AddSeconds(45);
          foreach(var p in DB.Projects.Where(Owner).ToArray()){
             if(!Trusted(p)){p.Trouble="Review connections in Edit before running on this PC.";continue;}
             if(p.Trouble.StartsWith("Review connections"))p.Trouble="";
             if(poll){
                foreach(var j in p.Jobs.Where(j=>j.State is "Missed" or "Awaiting").OrderBy(j=>asked.GetValueOrDefault(j.Id)).Take(5).ToArray()){
                   asked[j.Id]=now;
                   if(p.C.TaskId==""){p.Trouble="Missed run • configure a ClickUp task in Edit.";break;}
                   try{
                      var old=j.State;await Approvals.Handle(p,j,PC.Credentials(p));
                      if(old!=j.State){p.Trouble="";DB.Save(p);}
                   }catch(Exception ex){Alert(p,Err(ex));break;}
                }
             }
             if(force||now>=retry)await Outbox(p);
          }
          if(now>=retry||force)retry=DateTime.UtcNow.AddMinutes(2);
          if(PC.Connected&&DB.AllProjects.Any(x=>x.Dirty))await Drive.Sync();
          var candidate=DB.Projects.Where(p=>Owner(p)&&Trusted(p)&&!p.Jobs.Any(j=>j.State=="Paused")).SelectMany(p=>p.Jobs.Select(j=>(p,j))).Where(x=>x.j.State is "Queued" or "Approved").OrderBy(x=>x.j.Ready).FirstOrDefault();
          if(candidate.j!=null)await Execute(candidate.p,candidate.j);
          else Status(LastError);
       }catch(Exception e){
          LastError=Err(e);
          foreach(var p in DB.Projects.Where(Owner)){
             foreach(var j in p.Jobs.Where(x=>x.State is "Queued" or "Approved" or "Running")){
                j.Wait("Run blocked: "+LastError);p.Log(j.Reason);DB.Save(p);
             }
          }
          Status(LastError);
       }finally{Busy=Running=false;Refresh(Current);}
    }
    async Task Execute(Project p,Job j){
       if(j.Items.Length==0){j.State="Skipped";j.Reason="Empty ASIN list";DB.Save(p);return;}
       Pause=false;Running=true;
       j.State="Running";p.Beat=DateTime.UtcNow;DB.Save(p);
       if(PC.Connected){
          await Drive.Sync();
          if(!ReferenceEquals(DB.Projects.Find(x=>x.Id==p.Id),p)||!Owner(p)||j.State!="Running")return;
       }
       var cfg=PC.Credentials(p,j.Options);
       Status(p.Name+"   •   Starting Amazon "+cfg.Market);
       try{
         if(!await CheckInternet())throw new IOException("Internet unavailable before opening Amazon.");
         bool mock=Program.Test&&TestRead!=null;
         using var rd=mock?null:new Reader(cfg);if(!mock){await rd.Start();await rd.Location(cfg.Zip);}
         DateTime sent=DateTime.UtcNow;
         while(j.Results.Count<j.Items.Length){
            if(Pause){j.State="Paused";j.Reason="Paused by operator";break;}
            if(!await CheckInternet()){j.Wait("Network lost during run");Scan(DateTime.UtcNow);break;}
            await AccessCheck();
            string asin=j.Items[j.Results.Count];
            Status(p.Name+"   •   Amazon "+cfg.Market+"   •   "+asin+"   •   "+(j.Results.Count+1)+" / "+j.Items.Length);
            var d=mock?await TestRead(asin,cfg):await rd.Read(asin,cfg);
            if(d.Val("Buy Box")=="CHECK"&&!await CheckInternet()){
                j.Wait("Network lost during run");Scan(DateTime.UtcNow);break;
            }
            d["SKU"]=cfg.Skus.GetValueOrDefault(asin,"");
            p.Changes(j,d);d["_sync"]=cfg.Sheet==""?"Local":"Pending";
            cfg.Project(d);j.Results.Add(d);p.Beat=DateTime.UtcNow;DB.Save(p);
            Scan(DateTime.UtcNow);
            if(j.Results.Count%10==0||DateTime.UtcNow-sent>TimeSpan.FromMinutes(2)){
               sent=DateTime.UtcNow;
               j.Export(p.Id);
               if(PC.Connected&&await CheckInternet()){
                  await Drive.Sync();
                  if(!ReferenceEquals(DB.Projects.Find(x=>x.Id==p.Id),p))return;
               }
            }
            if(!mock&&j.Results.Count<j.Items.Length)await Task.Delay(2250);
         }
         if(j.Results.Count==j.Items.Length){
            j.State="Done";j.Reason="";j.NeedsSheet=cfg.Sheet!="";
            j.NeedsMessage=cfg.Notify&&(!p.ChangesOnly||j.Alerts!=""||j.Results.Any(d=>d.Val("Buy Box")=="CHECK"));
         }
       }catch(Exception ex){j.Wait("Interrupted: "+Err(ex));}
       if(Offline)Scan(DateTime.UtcNow);
       p.Log(j.Code+"   "+j.State+"   "+j.Results.Count+"/"+j.Items.Length+"   "+j.Reason);
       DB.Save(p);j.Export(p.Id);
       if(Online&&!await CheckInternet())Scan(DateTime.UtcNow);
       if(PC.Connected&&Online){
          await Drive.Sync();
          if(!ReferenceEquals(DB.Projects.Find(x=>x.Id==p.Id),p)||!Owner(p))return;
       }
       if(Online)await Outbox(p);
       if(PC.Connected&&Online&&p.Dirty)await Drive.Sync();
       Status(Offline?OfflineMessage:p.Name+"   •   "+j.State+"   "+j.Results.Count+"/"+j.Items.Length+"   "+j.Reason+" "+p.Trouble);
    }
    public async Task Outbox(Project p){
       if(p.Deleted||Offline)return;
       var pending=p.Jobs.Where(j=>j.State=="Done"&&(j.NeedsSheet||j.NeedsMessage)).OrderBy(j=>j.Due).ToArray();
       var errors=pending.ToDictionary(j=>j,j=>new List<string>());
       // Finish attempting every available Sheet before composing a combined report.
       foreach(var j in pending){
          if(!j.NeedsSheet)continue;
          var c=PC.Credentials(p,j.DeliveryOptions??j.Options);
          try{
             if(c.Sheet!=p.C.Sheet)throw new Exception("Report destination changed. Use History > Send report with current settings.");
             if(Program.Test&&TestDeliverSheet!=null)j.SheetLink=await TestDeliverSheet(j,c);
             else{
                var sheets=new Sheets(c);await sheets.Init(true);
                foreach(var batch in j.Results.Chunk(10))await sheets.Sync(batch.ToList());
                if(c.SaveRuns)await sheets.Archive(j);
                j.SheetLink=sheets.Link;
             }
             j.NeedsSheet=false;j.SheetDelivered=true;DB.Save(p);j.Export(p.Id);p.Log("Google Sheets saved   "+j.Code);
          }catch(Exception ex){errors[j].Add("Google Sheets: "+Err(ex));}
       }
       var processed=new HashSet<string>();
       foreach(var j in pending.Where(j=>j.NeedsMessage)){
          var group=j.BatchId==""?new List<Job>{j}:p.Jobs.Where(x=>x.BatchId==j.BatchId).ToList();
          if(j.BatchId!=""&&(!processed.Add(j.BatchId)||group.Any(x=>!x.Finished)))continue;
          try{
             foreach(var member in group.Where(x=>x.NeedsMessage)){
                var route=member.DeliveryOptions??member.Options;
                if(route.TaskId!=p.C.TaskId||route.Workspace!=p.C.Workspace||route.Members!=p.C.Members)throw new Exception("ClickUp destination changed. Use History > Send report with current settings.");
             }
             var c=PC.Credentials(p,j.DeliveryOptions??j.Options);c.ReportTemplate=p.C.ReportTemplate;
             if(j.BatchId!="")await Api.SendCombined(c,group,p);
             else await Api.Send(c,j.Results,j.SheetLink,j.Alerts,p,j,j.NeedsSheet?"Google Sheets update pending. Results are saved locally.":"");
             foreach(var member in group){member.NeedsMessage=false;member.MessageDelivered=true;}
             DB.Save(p);p.Log(j.BatchId==""?"ClickUp report sent   "+j.Code:"Combined ClickUp report sent   "+j.BatchId[..10]);
          }catch(Exception ex){
             foreach(var member in group.Where(x=>x.NeedsMessage)){
                if(!errors.ContainsKey(member))errors[member]=new();
                errors[member].Add("ClickUp: "+Err(ex));
             }
          }
       }
       foreach(var (j,issues) in errors){
          j.Log=string.Join("  |  ",issues);
          if(issues.Count==0){if(!j.NeedsMessage&&!j.NeedsSheet)p.Log("Delivery completed   "+j.Code);}
          else Alert(p,j.Log);
       }
       if(errors.Count>0&&errors.All(e=>e.Value.Count==0))p.Trouble="";
       if(pending.Length>0)DB.Save(p);
    }
}
