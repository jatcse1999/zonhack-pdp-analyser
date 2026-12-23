namespace PDP;
static class MessageText {
 public const string DefaultReport="{summary}";
 public const string DefaultApproval="ZonHack PDP Analyser • Run approval\nProject: {project}\nScheduled: {scheduled_time}\nReason: {reason}\nRemaining: {remaining} ASINs\nOnline now. Start this run?\n\n{approval_commands}";
 public static readonly string[] Tokens=["project","marketplace","date","time","scheduled_time","run_id","total_asins","checked","remaining","winning","not_winning","no_buy_box","check_count","seller","sheet_url","summary","changes","reason","approval_commands"];
 public static string Commands(Job job)=>$"Reply with one command:\nRUN {job.Code}\nSKIP {job.Code}\nDELAY {job.Code} 30\nDelay is in minutes. No reply keeps the run on hold.";
 static string Expand(string template,Config c,List<JsonObject> rows,string link,string changes,Project p,Job j){
    var zone=p==null?TimeZoneInfo.Local:TimeZoneInfo.FindSystemTimeZoneById(p.Zone);
    var at=TimeZoneInfo.ConvertTimeFromUtc(j?.Due??DateTime.UtcNow,zone);
    var summary=rows.Count==0?"No results yet.":Api.Summary(c,rows,link);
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
    if(string.IsNullOrWhiteSpace(c.ReportTemplate)){
       string text=Api.Summary(c,rows,"")+"\n\n"+ChangeBlocks(changes);
       if(!string.IsNullOrWhiteSpace(link))text+="\n\nFULL REPORT • Google Sheet\n"+link;
       return text.Trim();
    }
    return Expand(c.ReportTemplate,c,rows,link,changes,p,j);
 }
 static string ChangeBlocks(string changes){
    if(string.IsNullOrWhiteSpace(changes))return "CHANGES\nNo changes detected.";
    var groups=new Dictionary<string,List<string>>();
    var labels=new Dictionary<string,(string asin,string sku)>();
    var other=new List<string>();
    foreach(string line in changes.Replace("\r\n","\n").Split('\n',StringSplitOptions.RemoveEmptyEntries)){
       var match=Regex.Match(line.Trim(),@"^(?<asin>[A-Z0-9]{10})(?: \(SKU: (?<sku>.*)\))? – (?<detail>.+)$");
       if(!match.Success){other.Add(line.Trim());continue;}
       string asin=match.Groups["asin"].Value,sku=match.Groups["sku"].Value;
       string key=asin+"\n"+sku;
       if(!groups.ContainsKey(key)){groups[key]=new();labels[key]=(asin,sku);}
       string detail=match.Groups["detail"].Value;
       // Remove the boilerplate label only, preserving complete old/new values.
       int separator=detail.IndexOf(" Updated: ",StringComparison.Ordinal);
       if(separator>=0)detail=detail[..separator]+": "+detail[(separator+10)..];
       groups[key].Add("• "+detail);
    }
    int count=labels.Values.Select(x=>x.asin).Distinct().Count();
    var blocks=new List<string>{"CHANGES"+(count==0?"":" • "+count+" ASIN"+(count==1?"":"s"))+"\nPrevious → Current"};
    int number=0;
    foreach(var (key,details) in groups){
       var label=labels[key];
       blocks.Add((++number)+") ASIN: "+label.asin+"\nSKU: "+(label.sku==""?"—":label.sku)+"\n"+string.Join("\n",details));
    }
    if(other.Count>0)blocks.Add(string.Join("\n",other));
    return string.Join("\n\n",blocks);
 }
 public static string Approval(Project p,Job j,Config c){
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
