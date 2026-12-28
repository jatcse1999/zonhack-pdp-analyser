using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Text.Json.Serialization;
namespace PDP;

sealed class MarketProducts {
 public string[] Items{get;set;}=[];
 public Dictionary<string,string> Skus{get;set;}=new();
 public string Text()=>string.Join("\r\n",Items.Select(a=>a+(Skus.TryGetValue(a,out var sku)&&sku!=""?"\t"+sku:"")));
}

sealed class Job {
 public string BatchId{get;set;}="";
 public string Id{get;set;}=Guid.NewGuid().ToString("N");
 public string Code{get;set;}=Ticket();
 public static string Ticket()=>"ZH-"+Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
 public DateTime Due{get;set;}
 public DateTime Ready{get;set;}
 public string State{get;set;}="Queued";
 public string Reason{get;set;}="";
 public bool Manual{get;set;}
 public string Comment{get;set;}="";
 public long Asked{get;set;}
 public string[] Items{get;set;}=[];
 public List<JsonObject> Results{get;set;}=[];
 public Config Options{get;set;}
 public Config DeliveryOptions{get;set;}
 public bool SheetDelivered{get;set;}
 public bool MessageDelivered{get;set;}
 public bool NeedsSheet{get;set;}
 public bool NeedsMessage{get;set;}
 public string Alerts{get;set;}="";
 public string SheetLink{get;set;}="";
 public string Log{get;set;}="";
 public string ApprovalTask{get;set;}="";
 public string Approvers{get;set;}="";
 public string Title{get;set;}="";
 public string DeliveryStatus(){
    var c=DeliveryOptions??Options;
    string sheets=NeedsSheet?"Pending":SheetDelivered?"Saved":string.IsNullOrEmpty(c?.Sheet)?"Not configured":"Not pending";
    string clickup=NeedsMessage?"Pending":MessageDelivered?"Sent":c?.Notify!=true?"Off":"Not pending";
    return "Sheets: "+sheets+"  /  ClickUp: "+clickup;
 }
 public bool Finished=>State is "Done" or "Skipped";
 public void Wait(string why){
    State="Missed";Reason=why;Code=Ticket();Comment="";Asked=0;ApprovalTask="";Approvers="";
 }
 public string CsvPath(string id){
    if(!Guid.TryParseExact(id,"N",out _)||!Guid.TryParseExact(Id,"N",out _))throw new Exception("Invalid report ID.");
    return Path.Combine(Home,"Reports",id,Due.ToString("yyyyMMdd-HHmmss")+"-"+Id[..10]+".csv");
 }
 public void Export(string id){if(Results.Count>0)Csv(CsvPath(id),Results,Options);}
}
sealed class Project {
 public string Id{get;set;}=Guid.NewGuid().ToString("N");
 public string Name{get;set;}="New project";
 public int DeliveryDefaultsVersion{get;set;}=1;
 [JsonIgnore]public bool NeedsDeliveryDefaults;
 public bool Deleted{get;set;}
 public DateTime DeletedAt{get;set;}
 public void MarkDeleted(DateTime when){
    Deleted=true;DeletedAt=when;Enabled=false;
    foreach(var j in Jobs){if(!j.Finished){j.State="Skipped";j.Reason="Project deleted";}j.NeedsMessage=j.NeedsSheet=false;}
 }

 public Config C{get;set;}=new();
 public Dictionary<string,string> Marketplaces{get;set;}=new();
 public Dictionary<string,MarketProducts> MarketLists{get;set;}=new();
 public MarketProducts Products(string market)=>MarketLists.TryGetValue(market,out var list)?list:new(){Items=Items.ToArray(),Skus=new(C.Skus)};
 public int ProductCount()=>Markets().Keys.Sum(m=>Products(m).Items.Length);
 public string LegacyReportMarket{get;set;}="";
 public string PriorMarket{get;set;}="";
 public Dictionary<string,string> Markets()=>Marketplaces.Count==0?new(){{C.Market,C.Zip}}:new(Marketplaces);
 public string MarketLabel()=>string.Join(" / ",Markets().Keys);
 public string Logo{get;set;}="";
 public string[] Items{get;set;}=[];
 public string Zone{get;set;}="Bangladesh Standard Time";
 public string Times{get;set;}="09:00";
 public int Days{get;set;}=127;
 public int Interval{get;set;}
 public int StartMinute{get;set;}=540;
 public int EndMinute{get;set;}=1080;
 public string PlanText(){
    var slots=Times.Split(',',StringSplitOptions.RemoveEmptyEntries);
    if(!Enabled)return "Paused";
    if(Interval>0&&Times==Plan.Generate(StartMinute,EndMinute,Interval))return "Every "+Plan.Duration(Interval);
    return slots.Length<=1?Times:slots.Length+" times / day";
 }
 public bool CanQueue()=>!Deleted&&!Jobs.Any(j=>j.State is "Paused" or "Running" or "Approved" or "Queued");
 public bool Enabled{get;set;}
 public string Approvers{get;set;}="";
 public bool ChangesOnly{get;set;}
 public static string[] ChangeFields=>Fields.Where(k=>k is not ("ASIN" or "Date" or "Time (BDT)" or "Check Notes" or "Amazon URL" or "Title Change Status" or "Main Image Change Status")).Concat(new[]{"_image"}).ToArray();
 public static readonly string[] LegacyWatch=["Buy Box","PDP Price","PDP Title","_image","A+ Content Status","Availability","Competitor Seller Names","Stars"];
 public string[] Watch{get;set;}=["*"];
 public bool WatchesAll=>Watch.Contains("*")||Watch.ToHashSet().SetEquals(LegacyWatch);
 public DateTime Cursor{get;set;}=DateTime.UtcNow;
 public string Owner{get;set;}="";
 public string Machine{get;set;}="";
 public DateTime Beat{get;set;}
 public List<Job> Jobs{get;set;}=[];
 public List<string> Events{get;set;}=[];
 public Dictionary<string,Dictionary<string,string>> Prior{get;set;}=new();
 [JsonIgnore]public string Revision="";
 [JsonIgnore]public bool Dirty;
 [JsonIgnore]public string Trouble="";
 [JsonIgnore]public bool Running=>Jobs.Any(j=>j.State=="Running");
 public void Log(string text){
    Events.Insert(0,DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")+" UTC   "+Environment.MachineName+"   "+text);
    if(Events.Count>400)Events.RemoveRange(400,Events.Count-400);
 }
 public void Own(string device){Owner=device;Machine=Environment.MachineName;Beat=DateTime.UtcNow;}
 public Project Copy()=>JsonSerializer.Deserialize<Project>(JsonSerializer.Serialize(this));
 public Project CloneProject(string device){
    var p=Copy();p.Id=Guid.NewGuid().ToString("N");p.Name=Sh(Name,50)+" copy";p.C.Sheet="";p.C.Notify=true;p.C.SaveRuns=true;p.ChangesOnly=false;p.C.TaskId="";p.C.Members="";
    p.Enabled=false;p.Jobs.Clear();p.Prior.Clear();p.Events.Clear();p.Own(device);return p;
 }
 public IEnumerable<DateTime> Slots(DateTime start,DateTime end){
    var zone=TimeZoneInfo.FindSystemTimeZoneById(Zone);
    DateTime Day(DateTime t)=>TimeZoneInfo.ConvertTimeFromUtc(t,zone).Date;
    var hh=Times.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(t=>TimeOnly.ParseExact(t,"HH:mm",CultureInfo.InvariantCulture)).Distinct().OrderBy(t=>t).ToList();
    for(var day=Day(start);day<=Day(end);day=day.AddDays(1)){
       if((Days&(1<<(int)day.DayOfWeek))==0)continue;
       foreach(var tm in hh){
          var wall=DateTime.SpecifyKind(day+tm.ToTimeSpan(),DateTimeKind.Unspecified);
          if(zone.IsInvalidTime(wall))continue;
          var utc=TimeZoneInfo.ConvertTimeToUtc(wall,zone);
          if(utc>start&&utc<=end)yield return utc;
       }
    }
 }
 public string Next(){
    if(!Enabled)return "Paused";
    var now=DateTime.UtcNow;
    var next=Slots(now,now.AddDays(9)).FirstOrDefault();
    return next==default?"Check schedule":next.ToLocalTime().ToString("dd MMM  HH:mm");
 }
 public Job Add(DateTime due,bool manual=false,string reason=""){
    foreach(var (market,zip) in Markets())if(!MarketplacePicker.Valid(market,zip))throw new Exception("Check the delivery postal code for "+market+".");
    Job first=null;
    string batch=Markets().Count>1?Guid.NewGuid().ToString("N"):"";
    foreach(var (market,zip) in Markets()){
       var job=AddMarket(due,market,zip,manual,reason);
       job.BatchId=batch;
       first??=job;
    }
    return first??throw new Exception("Select at least one marketplace.");
 }
 public Job AddMarket(DateTime due,string market,string zip,bool manual=false,string reason="",string reportMarket=null){
    if(Deleted)throw new Exception("This project was deleted.");
    if(!MarketplacePicker.Valid(market,zip))throw new Exception("Check the delivery postal code for "+market+".");
    if(LegacyReportMarket=="")LegacyReportMarket=C.Market;
    var job=new Job{Due=due,Ready=due,Manual=manual,Items=Items.ToArray(),Options=C.Clone(),Title=Name};
    var products=Products(market);job.Items=products.Items.ToArray();job.Options.Skus=new(products.Skus);
    job.Options.Market=market;job.Options.Zip=zip;
    job.Options.ReportMarket=reportMarket??(market==LegacyReportMarket?"":market);
    job.Options.Brand=Name;job.Options.Key="";job.Options.Encrypted="";
    if(reason!="")job.Wait(reason);
    Jobs.Add(job);Log($"{job.Code}   Amazon {market}   {job.State}   {reason}");return job;
 }
 public void PrepareDelivery(Job job){
    if(job.BatchId!=""){
       var batch=Jobs.Where(j=>j.BatchId==job.BatchId).ToArray();
       if(batch.Any(j=>!j.Finished))throw new Exception("Wait for all marketplace runs to finish before resending the combined report.");
       bool pending=batch.Any(j=>j.NeedsSheet||j.NeedsMessage);
       foreach(var member in batch.Where(j=>j.State=="Done"&&j.Results.Count>0)){
          if(pending&&!member.NeedsSheet&&!member.NeedsMessage)continue;
          PrepareSingleDelivery(member);
       }
       return;
    }
    PrepareSingleDelivery(job);
 }
 void PrepareSingleDelivery(Job job){
    if(Deleted||job.State!="Done"||job.Results.Count==0||!Jobs.Contains(job))throw new Exception("Choose a completed run with saved results.");
    bool pending=job.NeedsSheet||job.NeedsMessage;
    if(!pending){job.NeedsSheet=C.Sheet!="";job.NeedsMessage=C.Notify;}
    if(!job.NeedsSheet&&!job.NeedsMessage)throw new Exception("Add a report Sheet or turn completion reports ON in Connections first.");
    if(job.NeedsSheet&&C.Sheet=="")throw new Exception("Add the report Sheet in Connections.");
    if(job.NeedsMessage&&!C.Notify)throw new Exception("Turn completion reports ON in Connections.");
    var target=(job.DeliveryOptions??job.Options).Clone();
    if(job.NeedsSheet){target.Sheet=C.Sheet;target.SaveRuns=C.SaveRuns;job.SheetDelivered=false;}
    if(job.NeedsMessage){target.Notify=C.Notify;target.TaskId=C.TaskId;target.Workspace=C.Workspace;target.Members=C.Members;job.MessageDelivered=false;}
    target.ReportTemplate=C.ReportTemplate;job.DeliveryOptions=target;job.Log="";
    Log("Report delivery requested   "+job.Code);
 }
 public bool Scan(DateTime now,DateTime since,bool online){
    if(Deleted||!Enabled||Cursor>=now)return false;
    var times=Slots(Cursor,now).ToList();
    if(times.Count==0)return false;
    foreach(var due in times){
       if(Jobs.Any(j=>!j.Manual&&j.Due==due))continue;
       string why=!online?"Internet unavailable":due<since||now-due>TimeSpan.FromSeconds(75)?"App was closed, asleep or unavailable":"";
       Add(due,false,why);
    }
    Cursor=now;return true;
 }
 public void Changes(Job j,JsonObject d){
    if(d.Val("Check Notes").Contains("CAPTCHA"))return;
    string asin=d.Val("ASIN");
    if(PriorMarket=="")PriorMarket=C.Market;
    string priorKey=j.Options.Market==PriorMarket?asin:j.Options.Market+":"+asin;
    if(!Prior.TryGetValue(priorKey,out var old))Prior[priorKey]=old=new();
    Compare(d,old.GetValueOrDefault("PDP Title",""),old.GetValueOrDefault("_image",""));
    foreach(string key in ChangeFields){
       bool on=key=="_image"?j.Options.Has("Main Image Change Status"):j.Options.Has(key)||key=="PDP Title"&&j.Options.Has("Title Change Status");
       var v=d.Val(key);
       if(!on||v==""||v=="CHECK")continue;
       if((WatchesAll||Watch.Contains(key))&&old.TryGetValue(key,out string prev)&&prev!=v){
          string Clean(string value)=>Regex.Replace(value??"",@"[\r\n]+"," ").Trim();
          string Format(string value){
             if(key=="_image")return value;
             return new JsonObject{[key]=value,["_market"]=j.Options.Market}.Display(key);
          }
          var name=key switch{"_image"=>"Main Image","PDP Title"=>"Title",_=>key};
          string sku=d.Val("SKU");if(sku=="")sku=j.Options.Skus.GetValueOrDefault(asin,"");
          j.Alerts+=asin+" (SKU: "+(sku==""?"—":Clean(sku))+") – "+name+" Updated: "+Clean(Format(prev))+" → "+Clean(Format(v))+"\n";
       }
       old[key]=v;
    }
 }
}
sealed class Access {
 public string Key{get;set;}="";
 public string Encrypted{get;set;}="";
 public bool Backup{get;set;}
 public bool Viewer{get;set;}
 public string Trusted{get;set;}="";
 public static string Route(Project p)=>JsonSerializer.Serialize(new{p.C.TaskId,p.C.Members,p.C.Workspace,p.C.Sheet,p.Approvers,p.C.Notify});
 public void Bind(Config c){c.Key=Key;c.Encrypted=Encrypted;}
 public void Trust(Project p){Key=p.C.Key;Encrypted=p.C.Encrypted;Trusted=Route(p);}
}
sealed class Device {
 public string Id{get;set;}=Guid.NewGuid().ToString("N");
 public string Sheet{get;set;}="";
 public string Key{get;set;}="";
 public bool Connected{get;set;}
 public bool Background{get;set;}=true;
 public bool Dark{get;set;}
 public Dictionary<string,Access> Local{get;set;}=new();
 public Access For(Project p){
    if(!Local.ContainsKey(p.Id))Local[p.Id]=new Access();
    return Local[p.Id];
 }
 public Config Credentials(Project p,Config options=null){
    var c=(options??p.C).Clone();For(p).Bind(c);if(c.Key=="")c.Key=Key;return c;
 }
}
sealed class Vault:IDisposable {
 readonly SqliteConnection db;
 readonly string workspaceFolder;
 public Device Pc;
 public List<Project> Projects=new();
 public List<Project> DeletedProjects=new();
 public IEnumerable<Project> AllProjects=>Projects.Concat(DeletedProjects);
 public Vault(string folder){
    workspaceFolder=Path.GetFullPath(folder);
    Directory.CreateDirectory(folder);
    db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=Path.Combine(folder,"workspace.db"),Pooling=false}.ToString());db.Open();
    Execute("PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS projects (id TEXT PRIMARY KEY,rev TEXT,dirty INTEGER,body BLOB); CREATE TABLE IF NOT EXISTS versions(id TEXT, stamp TEXT,body BLOB,PRIMARY KEY(id,stamp)); CREATE TABLE IF NOT EXISTS device(id INTEGER PRIMARY KEY,body TEXT);");
    using var c=db.CreateCommand();c.CommandText="SELECT body FROM device WHERE id=1";string v=c.ExecuteScalar() as string;
    Pc=v==null?new():JsonSerializer.Deserialize<Device>(v);SavePc();
    c.CommandText="SELECT rev,dirty,body FROM projects ORDER BY rowid";
    using(var r=c.ExecuteReader())while(r.Read()){
       var p=Decode((byte[])r[2]);p.Revision=r.GetString(0);p.Dirty=r.GetInt32(1)!=0;(p.Deleted?DeletedProjects:Projects).Add(p);
    }
    var upgrade=Projects.Where(p=>p.NeedsDeliveryDefaults).ToArray();
    if(upgrade.Length>0){Backup();foreach(var p in upgrade)Save(p);}
 }
 public static byte[] Encode(Project p){
    using var ms=new MemoryStream();
    using(var zip=new GZipStream(ms,CompressionLevel.Fastest))JsonSerializer.Serialize(zip,p);
    return ms.ToArray();
 }
 public static Project Decode(byte[] bytes){
    using var zip=new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
    using var doc=JsonDocument.Parse(zip);
    var p=doc.RootElement.Deserialize<Project>();
    p.NeedsDeliveryDefaults=!doc.RootElement.TryGetProperty("DeliveryDefaultsVersion",out var version)||version.GetInt32()<1;
    if(p.NeedsDeliveryDefaults)p.DeliveryDefaultsVersion=0;
    if(!Guid.TryParseExact(p.Id,"N",out _)||p.Items.Any(id=>!Regex.IsMatch(id,"^[A-Z0-9]{10}$"))||p.Jobs.Any(j=>!Guid.TryParseExact(j.Id,"N",out _)||j.Items.Any(a=>!Regex.IsMatch(a,"^[A-Z0-9]{10}$"))))throw new Exception("Invalid project snapshot.");
    return p;
 }
 void Execute(string sql,params object[] args){
    using var cmd=db.CreateCommand();cmd.CommandText=sql;
    for(int i=0;i<args.Length;i++)cmd.Parameters.AddWithValue("$p"+i,args[i]);
    cmd.ExecuteNonQuery();
 }
 public void SavePc()=>Execute("INSERT OR REPLACE INTO device VALUES(1,$p0)",JsonSerializer.Serialize(Pc));
 public void Save(Project p,bool dirty=true){
    if(!p.Deleted&&DeletedProjects.Any(x=>x.Id==p.Id))throw new Exception("This project was deleted. Create a new project to use it again.");
    if(p.NeedsDeliveryDefaults&&!p.Deleted){
       Version(p,"before automatic delivery defaults");
       var access=Pc.For(p);bool trusted=access.Trusted==Access.Route(p);
       p.C.Notify=true;p.C.SaveRuns=true;p.ChangesOnly=false;p.DeliveryDefaultsVersion=1;p.NeedsDeliveryDefaults=false;
       if(trusted){access.Trusted=Access.Route(p);SavePc();}
       p.Log("Automatic completion reports and per-run history enabled");dirty=true;
    }
    p.Dirty=dirty;var data=Encode(p);
    Execute("INSERT OR REPLACE INTO projects VALUES ($p0,$p1,$p2,$p3)",p.Id,p.Revision,dirty?1:0,data);
    var group=p.Deleted?DeletedProjects:Projects;
    (p.Deleted?Projects:DeletedProjects).RemoveAll(x=>x.Id==p.Id);
    var i=group.FindIndex(x=>x.Id==p.Id);if(i<0)group.Add(p);else if(!ReferenceEquals(group[i],p))group[i]=p;
    if(p.Deleted&&Pc.Local.Remove(p.Id))SavePc();
    Execute("INSERT OR IGNORE INTO versions VALUES ($p0,$p1,$p2)",p.Id,DateTime.Now.ToString("yyyy-MM-dd")+" daily",data);
 }
 public void Delete(Project p){
    if(p.Running)throw new Exception("Wait for the running project to finish or pause it first.");
    if(!Projects.Any(x=>x.Id==p.Id))throw new Exception("Project not found.");
    Version(p,"before deletion");p.MarkDeleted(DateTime.UtcNow);p.Log("Project deleted");Save(p);
 }
 public void Version(Project p,string why)=>Execute("INSERT OR REPLACE INTO versions VALUES ($p0,$p1,$p2)",p.Id,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" "+why,Encode(p));
 public List<string> History(Project p){
    using var c=db.CreateCommand();c.CommandText="SELECT stamp FROM versions WHERE id=$p ORDER BY stamp DESC";c.Parameters.AddWithValue("$p",p.Id);
    using var r=c.ExecuteReader();var list=new List<string>();while(r.Read())list.Add(r.GetString(0));return list;
 }
 public Project Load(Project p,string stamp){
    using var c=db.CreateCommand();c.CommandText="SELECT body FROM versions WHERE id=$p AND stamp=$s";c.Parameters.AddWithValue("$p",p.Id);c.Parameters.AddWithValue("$s",stamp);
    return Decode((byte[])c.ExecuteScalar());
 }
 public void Backup(){
    string folder=Path.Combine(workspaceFolder,"Backups");Directory.CreateDirectory(folder);
    string file=Path.Combine(folder,"before-update-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".db");
    using var copy=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Pooling=false}.ToString());copy.Open();db.BackupDatabase(copy);
 }
 public void Dispose()=>db.Dispose();
}
