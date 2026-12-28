global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.Text.RegularExpressions;
global using System.Net.Http;
global using System.Globalization;
global using System.Diagnostics;
global using System.Security.Cryptography;
global using System.Reflection;
global using static PDP.Data;
namespace PDP;
public class Config {
 public Dictionary<string,string> Skus{get;set;}=new();
 public string ReportTemplate{get;set;}="";
 public string ApprovalTemplate{get;set;}="";
 public bool SaveRuns{get;set;}
 public string[] Columns{get;set;}
 public bool IncludeSync{get;set;}=true;
 public static bool Required(string k)=>k is "ASIN" or "Date" or "Buy Box";
 public bool Has(string k)=>Required(k)||Columns==null||Columns.Contains(k);
 public string[] Active()=>Fields.Where(Has).ToArray();
 public bool Any(params string[] keys)=>keys.Any(Has);
 public JsonObject Project(JsonObject row){
    foreach(var k in Fields)if(!Has(k))row.Remove(k);
    row.Remove("_image");if(row.Val("_market")=="US")row.Remove("_market");
    return row;
 }
 public string Brand{get;set;}="";
 public string Market{get;set;}="US";
 public string ReportMarket{get;set;}="";
 public string Host()=>Market switch{"CA"=>"amazon.ca","UK"=>"amazon.co.uk",_=>"amazon.com"};
 public string Sheet{get;set;}="";
 public string Seller{get;set;}="";
 public string Zip{get;set;}="10001";
 [System.Text.Json.Serialization.JsonIgnore] public string Key{get;set;}="";
 public bool Notify{get;set;}
 public string TaskId{get;set;}="";
 public string Workspace{get;set;}="";
 public string Members{get;set;}="";
 [System.Text.Json.Serialization.JsonIgnore] public string Encrypted{get;set;}="";
 public Config Clone(){var copy=(Config)MemberwiseClone();copy.Skus=new(Skus);return copy;}
 public string Secret() => Encrypted.Length==0 ? Environment.GetEnvironmentVariable("CLICKUP_API_TOKEN")??"" :
   Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Encrypted),null,DataProtectionScope.CurrentUser));
 public void Protect(string val)=>Encrypted=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(val),null,DataProtectionScope.CurrentUser));
 public string KeyFile() {
    if(Key.Length>0)return Key;
    var dir=AppContext.BaseDirectory;
    string sibling=@"Starbond- Buybox Checker with Notify Sheet\service-account.json";
    return new[]{Path.Combine(dir,"service-account.json"),Path.Combine(Home,"service-account.json"),Path.GetFullPath(Path.Combine(dir,"..",sibling)),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),@"Tushar\Desk\Tushar",sibling)}.FirstOrDefault(File.Exists)??"";
 }
 public string SheetId(){
    var m=Regex.Match(Sheet.Trim(),@"^(?:https://docs\.google\.com/spreadsheets/(?:u/\d+/)?d/)?([A-Za-z0-9_-]{20,})(?:[/?#].*)?$");
    if(!m.Success) throw new Exception("Paste a Google Sheet link, or clear the field to use local reports.");
    return m.Groups[1].Value;
 }
 public string Link()=> "https://docs.google.com/spreadsheets/d/"+SheetId()+"/edit";
 public string[] Names()=>Seller.Split(new[]{',',';'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
 public bool Own(string name)=>Names().Any(x=>Normalize(x)==Normalize(name));
 public string[] UserIds()=>Regex.Split(Members.Trim(),@"[,\s]+").Where(x=>x!="").Distinct().ToArray();
 public string TaskKey(){
    if(string.IsNullOrWhiteSpace(TaskId))return "";
    var m=Regex.Match(TaskId.Trim(),@"^(?:https://app\.clickup\.com/t/(?:\d+/)?)?([A-Za-z0-9_-]+)\/?(?:[?#].*)?$");
    if(!m.Success) throw new Exception("Use a ClickUp task ID or app.clickup.com/t/ link.");
    return m.Groups[1].Value;
 }
 public void CheckNotify(bool autoWorkspace=false){
    if(TaskKey()=="" && UserIds().Length==0)throw new Exception("Choose a ClickUp task or direct message recipients.");
    if(UserIds().Length>0 && (!(autoWorkspace&&Workspace=="")&&!Regex.IsMatch(Workspace,@"^\d+$")||UserIds().Any(x=>!Regex.IsMatch(x,@"^\d+$"))))throw new Exception("Enter numeric ClickUp workspace and member IDs.");
    if(Secret()=="")throw new Exception("Enter the ClickUp API token.");
 }
 public void Save()=>Atomic(Path.Combine(Home,"config.json"),JsonSerializer.Serialize(this));
 public static Config Read(){
    string path=Path.Combine(Home,"config.json");
    return File.Exists(path)?JsonSerializer.Deserialize<Config>(File.ReadAllText(path))??new():new();
 }
}
public static class Data {
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZonHack PDP Analyser 4");
 public static string TextFile(string n){using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(n);using var r=new StreamReader(stream);return r.ReadToEnd();}
 public static readonly JsonArray Spec=JsonNode.Parse(TextFile("columns.json"))["results"].AsArray();
 public static readonly string[] Fields=Spec.Select(x=>x[0].ToString()).Prepend("ASIN").ToList().InsertSeller();
 static string[] InsertSeller(this List<string> a){a.Insert(3,"Target seller");return a.ToArray();}
 public static string Normalize(string x)=>Regex.Replace(x??"",@"\s+"," ").Trim().TrimEnd('.').ToLowerInvariant();
 public static string Sh(string x,int n=130)=>x.Length>n?x[..n]+"…":x;
 public static string Err(Exception e)=>Sh(e.GetBaseException().Message,300);
 public static void Atomic(string path,string text){
    Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path+".tmp",text,new UTF8Encoding(true));File.Move(path+".tmp",path,true);
 }
 public static (List<string> ids,int duplicates,List<string> bad) Parse(string s){
    var ids=new List<string>();var bad=new List<string>();var seen=new HashSet<string>();int duplicates=0;
    foreach(string word in Regex.Split(s.Trim(),@"[\s,;|]+")){
       string x=word.Trim('\'','"','[',']','(',')');
       if(x==""||x.ToUpperInvariant() is "ASIN" or "ASINS")continue;
       var m=Regex.Match(x,@"^(?:https?://)?(?:www\.|m\.)?amazon\.(?:com|ca|co\.uk)/(?:[^/?]+/)*(?:dp|gp/product|gp/aw/d)/([A-Z0-9]{10})(?:[/?#]|$)",RegexOptions.IgnoreCase);
       x=(m.Success?m.Groups[1].Value:x).ToUpperInvariant();
       if(!Regex.IsMatch(x,@"^[A-Z0-9]{10}$")||!x.Any(char.IsDigit)){bad.Add(Sh(x,32));continue;}
       if(seen.Add(x))ids.Add(x);else duplicates++;
    }
    return(ids,duplicates,bad);
 }
 public static string Import(string path){
    if(Path.GetExtension(path).ToLowerInvariant()==".txt")return File.ReadAllText(path);
    using var file=new Microsoft.VisualBasic.FileIO.TextFieldParser(path,Encoding.UTF8,true);
    file.SetDelimiters(path.EndsWith(".tsv",StringComparison.OrdinalIgnoreCase)?"\t":",");
    var all=new List<string[]>();while(!file.EndOfData)all.Add(file.ReadFields());
    if(all.Count==0)return "";
    int i=Array.FindIndex(all[0],t=>Normalize(t)=="child asin");
    if(i<0)i=Array.FindIndex(all[0],t=>Normalize(t) is "asin" or "asins");
    return i<0?string.Join("\r\n",all.SelectMany(r=>r)):string.Join("\r\n",all.Skip(1).Where(r=>r.Length>i).Select(r=>r[i]));
 }
 public static string Val(this JsonObject r,string k)=>r?[k]?.ToString()??"";
 public static string Display(this JsonObject r,string k){
    string v=r.Val(k);
    if(double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)){
       if(k=="Date")return DateTime.FromOADate(n).ToString("yyyy-MM-dd");
       if(k=="Time (BDT)")return DateTime.FromOADate(n).ToString("HH:mm:ss");
       if(k=="Savings")return n.ToString("0.0%",CultureInfo.InvariantCulture);
       if(k=="PDP Price"||k=="Crossed Price")return (r.Val("_market")=="UK"?"£":"$")+n.ToString("0.00",CultureInfo.InvariantCulture);
    }
    return v;
 }
 public static JsonObject Record(string a,Config cfg,string reason=""){
    var now=DateTime.UtcNow.AddHours(6);
    return new JsonObject{["ASIN"]=a,["SKU"]=cfg.Skus.GetValueOrDefault(a,""),["_market"]=cfg.Market,["Date"]=(int)now.Date.ToOADate(),["Time (BDT)"]=Math.Truncate(now.TimeOfDay.TotalSeconds)/86400,
        ["Amazon URL"]="https://www."+cfg.Host()+"/dp/"+a,["Target seller"]=cfg.Seller,["Buy Box"]="CHECK",["Check Notes"]=reason,
        ["Main Image Change Status"]="CHECK",["Title Change Status"]="CHECK",["Competitor Seller Names"]="CHECK"};
 }
 public static void Compare(JsonObject r,string title,string img){
    string compare(string a,string b)=>b==""?"CHECK":a==""?"Baseline":a==b?"Unchanged":"Changed";
    r["Title Change Status"]=compare(title,r.Val("PDP Title"));r["Main Image Change Status"]=compare(img,r.Val("_image"));
 }
 public static void Csv(string path,List<JsonObject> rows,Config cfg){
    var keys=cfg.Active();
    string Q(string v){if(v.Length>0&&Regex.IsMatch(v,@"^\s*[=+\-@]"))v="'"+v;return "\""+v.Replace("\"","\"\"")+"\"";}
    var s=new StringBuilder(string.Join(",",keys.Select(Q))+(cfg.IncludeSync?",Sheet status":"")+"\r\n");
    foreach(var r in rows)s.AppendLine(string.Join(",",keys.Select(k=>Q(r.Display(k))))+(cfg.IncludeSync?","+Q(r.Val("_sync")):""));
    Atomic(path,s.ToString());
 }
 public static void Open(string path)=>Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
}
