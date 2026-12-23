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
    Check(text.StartsWith("ZonHack | Amazon US | 2026-12-21\nProject: WavesRx\nSummary: 4 Checked | 2 Winning | 1 Not Winning | 1 Needs Check"),"Requested default report heading and counts");
    Check(!rows.Any(r=>text.Contains(r.Val("ASIN")))&&text.EndsWith("No changes detected.")&&!text.Contains("Changes:"),"Compact summary omits all unchanged ASIN rows and explains no changes");
    var first=Row("B000000004","Winning");first["Video Count"]=2;first["PDP Title"]="Original title";
    p.Changes(j,first);Check(j.Alerts=="","First observation creates a baseline");
    var next=(JsonObject)first.DeepClone();next["PDP Price"]=24.99;next["Video Count"]=3;next["PDP Title"]="New title";
    p.Changes(j,next);
    Check(j.Alerts.Contains("B000000004 (SKU: SKU-004) – PDP Price Updated: $19.99 → $24.99")&&j.Alerts.Contains("Video Count Updated: 2 → 3")&&j.Alerts.Contains("Title Updated: Original title → New title"),"Changes include SKU and every changed selected field with old and new values");
    string report=MessageText.Completion(c,rows,"",j.Alerts,p,j);
    Check(report.Contains("\n\nChanges:\n")&&report.EndsWith(j.Alerts.Trim()),"Changed values appear in the Changes section");
    Check(report.Contains("B000000004 (SKU: SKU-004)")&&!report.Contains("B000000001")&&!report.Contains("B000000002")&&!report.Contains("B000000003"),"Only changed ASINs appear in the completion message");
    Check(rows.Count==4&&rows[0].Val("SKU")=="SKU-001"&&rows[0].Val("PDP Price")=="19.99","Formatting preserves every full result for Sheet delivery");
    int length=j.Alerts.Length;p.Changes(j,next);Check(j.Alerts.Length==length,"Unchanged fields do not generate duplicate changes");
    var longChanges=string.Join("\n",Enumerable.Range(0,150).Select(i=>"B000000004 (SKU: SKU-004) – Field "+i+" Updated: old → new"));
    var full=MessageText.Completion(c,rows,"",longChanges,p,j);
    var parts=Api.Parts(full);
    Check(parts.Length>1&&parts.All(s=>s.Length>0&&s.Length<=6000)&&string.Join("\n",parts).Contains("Field 149 Updated"),"Long reports preserve their final change without truncation");
    using var form=new MessageEditor(p){ShowInTaskbar=false,Opacity=0};form.Show();Program.Capture(form,"default-report");form.Close();
    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"default-report-example.txt"),report);
    await Task.CompletedTask;
 }
}
