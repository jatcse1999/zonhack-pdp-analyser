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
    Check(!rows.Any(r=>text.Contains(r.Val("ASIN")))&&text.EndsWith("No changes detected.")&&!text.Contains("Changes:"),"Compact summary omits all unchanged ASIN rows and explains no changes");
    var first=Row("B000000004","Winning");first["Video Count"]=2;first["PDP Title"]="Original title";
    p.Changes(j,first);Check(j.Alerts=="","First observation creates a baseline");
    var next=(JsonObject)first.DeepClone();next["PDP Price"]=24.99;next["Video Count"]=3;next["PDP Title"]="New title";
    p.Changes(j,next);
    Check(j.Alerts.Contains("B000000004 (SKU: SKU-004) – PDP Price Updated: $19.99 → $24.99")&&j.Alerts.Contains("Video Count Updated: 2 → 3")&&j.Alerts.Contains("Title Updated: Original title → New title"),"Changes include SKU and every changed selected field with old and new values");
    string report=MessageText.Completion(c,rows,"",j.Alerts,p,j);
    Check(report.Contains("CHANGES • 1 ASIN\nPrevious → Current")&&report.Contains("• PDP Price: $19.99 → $24.99")&&report.Contains("• Title: Original title → New title")&&report.Contains("• Video Count: 2 → 3"),"Changed values appear together in a labelled previous/current block");
    Check(report.Contains("1) ASIN: B000000004\nSKU: SKU-004")&&!report.Contains("B000000001")&&!report.Contains("B000000002")&&!report.Contains("B000000003"),"Only changed ASINs appear in the completion message");
    Check(rows.Count==4&&rows[0].Val("SKU")=="SKU-001"&&rows[0].Val("PDP Price")=="19.99","Formatting preserves every full result for Sheet delivery");
    int length=j.Alerts.Length;p.Changes(j,next);Check(j.Alerts.Length==length,"Unchanged fields do not generate duplicate changes");
    var longChanges=string.Join("\n",Enumerable.Range(0,400).Select(i=>"B000000004 (SKU: SKU-004) – Field "+i+" Updated: old → new"));
    var full=MessageText.Completion(c,rows,"",longChanges,p,j);
    var parts=Api.Parts(full);
    Check(parts.Length>1&&parts.All(s=>s.Length>0&&s.Length<=6000)&&string.Join("\n",parts).Contains("Field 399: old → new"),"Long reports preserve their final change without truncation");
    var two=MessageText.Completion(c,rows,"https://example.invalid/report",j.Alerts+"\nB000000003 (SKU: SKU-003) – Buy Box Updated: Winning → Not Winning",p,j);
    Check(two.Contains("CHANGES • 2 ASINs")&&two.Contains("2) ASIN: B000000003\nSKU: SKU-003\n• Buy Box: Winning → Not Winning")&&Regex.Matches(two,"ASIN: B000000004").Count==1&&two.EndsWith("FULL REPORT • Google Sheet\nhttps://example.invalid/report"),"Two changed ASINs have separate numbered blocks and the Sheet link stays at the bottom");
    var legacy=MessageText.Completion(c,rows,"","Legacy detail without an ASIN prefix",p,j);
    Check(legacy.Contains("Legacy detail without an ASIN prefix"),"Unrecognized saved change text is preserved");
    using var form=new MessageEditor(p){ShowInTaskbar=false,Opacity=0};form.Show();Program.Capture(form,"default-report");form.Close();
    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"default-report-example.txt"),report);
    await Task.CompletedTask;
 }
}
