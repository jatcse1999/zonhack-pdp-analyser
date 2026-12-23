using static PDP.Diagnostics;
namespace PDP;
static class ReportChecks {
 public static async Task Run(){
    var c=new Config{Brand="WavesRx",Seller="WavesRx",Market="US"};
    var p=new Project{Name="WavesRx",C=c};
    var j=p.Add(new DateTime(2026,12,21,0,0,0,DateTimeKind.Utc),true);
    JsonObject Row(string asin,string state)=>new(){["ASIN"]=asin,["SKU"]="SKU-"+asin[^3..],["Date"]="2026-12-21",["Buy Box"]=state,["Sold by"]="Example Seller",["PDP Price"]=19.99};
    var rows=new List<JsonObject>{Row("B000000001","Winning"),Row("B000000002","Winning"),Row("B000000003","Not Winning"),Row("B000000004","CHECK")};
    string text=MessageText.Completion(c,rows,"");
    Check(text.StartsWith("📊 WavesRx | PDP Report\nZonHack • Amazon US • 2026-12-21\n\nRUN SUMMARY\nChecked: 4 | Winning: 2 | Not Winning: 1\nNeeds Check: 1 | No Buy Box: 0"),"Requested default report heading and counts");
    Check(!rows.Any(r=>text.Contains(r.Val("ASIN")))&&!text.Contains("CHANGES")&&!text.Contains("No changes detected."),"Summary-only report omits ASIN rows and change sections");
    var first=Row("B000000004","Winning");first["Video Count"]=2;first["PDP Title"]="Original title";
    p.Changes(j,first);Check(j.Alerts=="","First observation creates a baseline");
    var next=(JsonObject)first.DeepClone();next["PDP Price"]=24.99;next["Video Count"]=3;next["PDP Title"]="New title";
    p.Changes(j,next);
    Check(j.Alerts.Contains("B000000004 (SKU: SKU-004) – PDP Price Updated: $19.99 → $24.99")&&j.Alerts.Contains("Video Count Updated: 2 → 3")&&j.Alerts.Contains("Title Updated: Original title → New title"),"Changes include SKU and every changed selected field with old and new values");
    string report=MessageText.Completion(c,rows,"",j.Alerts,p,j);
    Check(report==text&&!report.Contains("B000000004")&&!report.Contains("$24.99"),"Changed runs still send only summary without ASINs or field details");
    Check(rows.Count==4&&rows[0].Val("SKU")=="SKU-001"&&rows[0].Val("PDP Price")=="19.99","Formatting preserves every full result for Sheet delivery");
    int length=j.Alerts.Length;p.Changes(j,next);Check(j.Alerts.Length==length,"Unchanged fields do not generate duplicate changes");
    var longChanges=string.Join("\n",Enumerable.Range(0,400).Select(i=>"B000000004 (SKU: SKU-004) – Field "+i+" Updated: old → new"));
    var full=MessageText.Completion(c,rows,"https://example.invalid/report",longChanges,p,j);
    Check(full==Api.Summary(c,rows,"https://example.invalid/report")&&Api.Parts(full).Length==1&&full.EndsWith("FULL REPORT • Google Sheet\nhttps://example.invalid/report"),"Even many changes produce one summary with the full report link");
    Check(j.Alerts.Contains("PDP Price Updated")&&j.Results.Count==0,"Formatting keeps saved change details intact");
    c.ReportTemplate="{summary}\n\n{changes}";
    var custom=MessageText.Completion(c,rows,"",longChanges,p,j);
    var parts=Api.Parts(custom);
    Check(parts.Length>1&&parts.All(s=>s.Length>0&&s.Length<=6000)&&string.Join("\n",parts).Contains("Field 399 Updated: old → new"),"Explicit custom templates can still include full change details");
    c.ReportTemplate="";
    using var form=new MessageEditor(p){ShowInTaskbar=false,Opacity=0};form.Show();Program.Capture(form,"default-report");form.Close();
    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"default-report-example.txt"),report);
    await Task.CompletedTask;
 }
}
