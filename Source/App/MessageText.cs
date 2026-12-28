namespace PDP;
static class MessageText {
 public const string DefaultReport="{summary}";
 public const string DefaultApproval="ZonHack PDP Analyser • Run approval\nProject: {project}\nMarketplace: Amazon {marketplace}\nScheduled: {scheduled_time}\nReason: {reason}\nRemaining: {remaining} ASINs\nOnline now. Start this run?\n\n{approval_commands}";
 public static readonly string[] Tokens=["project","marketplace","date","time","scheduled_time","run_id","total_asins","checked","remaining","winning","not_winning","no_buy_box","check_count","seller","sheet_url","summary","changes","reason","approval_commands"];
 public static string Commands(Job job)=>$"Reply with one command:\nRUN {job.Code}\nSKIP {job.Code}\nDELAY {job.Code} 30\nDelay is in minutes. No reply keeps the run on hold.";
 static string Expand(string template,Config c,List<JsonObject> rows,string link,string changes,Project p,Job j,string summaryOverride=null){
    var zone=p==null?TimeZoneInfo.Local:TimeZoneInfo.FindSystemTimeZoneById(p.Zone);
    var at=TimeZoneInfo.ConvertTimeFromUtc(j?.Due??DateTime.UtcNow,zone);
    var summary=summaryOverride??(rows.Count==0?"No results yet.":Api.Summary(c,rows,link));
    int Count(string state)=>rows.Count(r=>r.Val("Buy Box")==state);
    var fields=new Dictionary<string,string>{
       ["project"]=p?.Name??c.Brand,["marketplace"]=c.Market,["date"]=at.ToString("yyyy-MM-dd"),["time"]=at.ToString("HH:mm"),
       ["scheduled_time"]=at.ToString("yyyy-MM-dd HH:mm")+" ("+zone.Id+")",["run_id"]=j?.Code??"",
       ["total_asins"]=(j?.Items.Length??rows.Count).ToString(),["checked"]=rows.Count.ToString(),["remaining"]=Math.Max(0,(j?.Items.Length??rows.Count)-rows.Count).ToString(),
       ["winning"]=Count("Winning").ToString(),["not_winning"]=Count("Not Winning").ToString(),["no_buy_box"]=Count("No Buy Box").ToString(),["check_count"]=Count("CHECK").ToString(),
       ["seller"]=c.Seller,["sheet_url"]=link,["summary"]=summary,["changes"]=changes.Trim(),["reason"]=j?.Reason??"",["approval_commands"]=j==null?"":Commands(j)
    };
    return Regex.Replace(template.Replace("\r\n","\n"),@"\{([a-z_]+)\}",m=>fields.GetValueOrDefault(m.Groups[1].Value,m.Value)).Trim();
 }
 public static string Completion(Config c,List<JsonObject> rows,string link,string changes="",Project p=null,Job j=null){
    if(string.IsNullOrWhiteSpace(c.ReportTemplate))return Api.Summary(c,rows,link);
    return Expand(c.ReportTemplate,c,rows,link,changes,p,j);
 }
 public static string Combined(Config c,List<Job> jobs,Project p){
    var rows=jobs.SelectMany(j=>j.Results).ToList();
    var cfg=c.Clone();cfg.Brand=p.Name;cfg.Market=string.Join(" / ",jobs.Select(j=>j.Options.Market).Distinct());
    string summary=Api.Summary(cfg,rows,"")+"\n\nMARKETPLACE SUMMARY";
    foreach(var j in jobs){
       summary+="\n\nAmazon "+j.Options.Market+" • "+j.State+"\n"+Api.Counts(j.Results);
       if(j.State=="Skipped")summary+="\n"+j.Reason;
       if(j.SheetLink!="")summary+="\nReport: "+j.SheetLink;
       if(j.NeedsSheet)summary+="\nGoogle Sheet update pending; results saved locally.";
    }
    if(string.IsNullOrWhiteSpace(c.ReportTemplate))return summary;
    var combined=new Job{Code=jobs[0].Code,Due=jobs[0].Due,Items=jobs.SelectMany(j=>j.Items).ToArray()};
    string links=string.Join("\n",jobs.Where(j=>j.SheetLink!="").Select(j=>"Amazon "+j.Options.Market+": "+j.SheetLink));
    string changes=string.Join("\n\n",jobs.Where(j=>j.Alerts!="").Select(j=>"Amazon "+j.Options.Market+"\n"+j.Alerts.Trim()));
    return Expand(c.ReportTemplate,cfg,rows,links,changes,p,combined,summary);
 }
 public static string Approval(Project p,Job j,Config c){
    c=c.Clone();c.Market=j.Options?.Market??c.Market;
    string template=string.IsNullOrWhiteSpace(c.ApprovalTemplate)?DefaultApproval:c.ApprovalTemplate;
    string text=Expand(template,c,j.Results,j.SheetLink,j.Alerts,p,j);
    if(!template.Contains("{approval_commands}"))text+="\n\n"+Commands(j);
    return text;
 }
 public static (Project p,Job j) Example(Project source){
    var p=source.Copy();p.C.Brand=p.Name;
    var j=new Job{Title=p.Name,Code="ZH-DEMO123",Due=DateTime.UtcNow,Reason="Internet was unavailable",Items=["B000000001","B000000002","B000000003","B000000004","B000000005"],SheetLink="https://docs.google.com/spreadsheets/d/example/edit",Alerts="B000000004 (SKU: WAVES-004) – PDP Price Updated: $24.99 → $19.99"};
    foreach(var (asin,state) in new[]{("B000000001","Winning"),("B000000002","Winning"),("B000000003","Not Winning"),("B000000004","CHECK")})
       j.Results.Add(new JsonObject{["ASIN"]=asin,["Buy Box"]=state,["Date"]="2026-12-21",["SKU"]=asin=="B000000004"?"WAVES-004":"WAVES-"+asin[^3..],["PDP Price"]="$19.99",["Sold by"]=state=="Winning"?p.C.Seller:"Example seller"});
    return (p,j);
 }
}
