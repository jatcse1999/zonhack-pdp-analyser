using static PDP.Diagnostics;
namespace PDP;
static class MultiMarketChecks {
 public static async Task Run(){
    var selected=new Dictionary<string,string>{{"US","10001"},{"CA","M5V 2T6"},{"UK","SW1A 1AA"}};
    var p=new Project{Name="Multi market",Items=["B000000001","B000000002"],Marketplaces=new(selected)};
    p.C.Skus["B000000001"]="00015";
    var now=DateTime.UtcNow;
    p.Add(now,true);
    Check(p.Jobs.Count==3&&p.Jobs.Select(j=>j.Options.Market).SequenceEqual(selected.Keys)&&p.Jobs.All(j=>j.Items.Length==2&&j.Options.Skus["B000000001"]=="00015"),"One project queues all selected marketplaces with the shared ASIN/SKU list");
    Check(p.Jobs.Select(j=>j.Options.Host()).SequenceEqual(new[]{"amazon.com","amazon.ca","amazon.co.uk"})&&p.Jobs.All(j=>j.Options.Zip==selected[j.Options.Market]),"Market jobs freeze the correct Amazon host and postal code");
    p.Marketplaces["CA"]="K1A 0B1";p.C.Skus["B000000001"]="edited";
    Check(p.Jobs[1].Options.Zip=="M5V 2T6"&&p.Jobs[1].Options.Skus["B000000001"]=="00015","Editing a project does not mutate queued marketplace snapshots");
    var us=p.Jobs[0];var ca=p.Jobs[1];
    JsonObject Price(Job job,double value){var r=Record("B000000001",job.Options);r["PDP Price"]=value;r["Buy Box"]="Winning";return r;}
    p.Prior["B000000001"]=new(){{"PDP Price","10"}};
    p.Changes(us,Price(us,10));p.Changes(ca,Price(ca,20));
    Check(us.Alerts==""&&ca.Alerts=="","Existing primary baseline is retained and a second market establishes its own baseline");
    p.Changes(ca,Price(ca,22));p.Changes(us,Price(us,10));
    Check(ca.Alerts.Contains("20")&&ca.Alerts.Contains("22")&&us.Alerts=="","Price changes in one market do not generate false changes in another");
    var round=Vault.Decode(Vault.Encode(p));
    Check(round.Marketplaces.Count==3&&round.LegacyReportMarket=="US"&&round.PriorMarket=="US"&&round.Jobs[1].Options.ReportMarket=="CA","Marketplace settings, tab routing and baselines survive sync serialization");
    var legacy=new Project();legacy.C.Market="UK";legacy.C.Zip="SW1A 1AA";legacy.Add(now,true);
    Check(legacy.Jobs.Count==1&&legacy.Jobs[0].Options.ReportMarket=="","An existing single-market project keeps its original report tabs");
    var scheduled=new Project{Enabled=true,Zone="UTC",Times="10:00",Cursor=now.Date.AddHours(9),Items=["B000000001"],Marketplaces=new(selected)};
    scheduled.Scan(now.Date.AddHours(10).AddSeconds(3),now.Date.AddHours(9),false);
    scheduled.Scan(now.Date.AddHours(10).AddSeconds(4),now.Date.AddHours(9),true);
    Check(scheduled.Jobs.Count==3&&scheduled.Jobs.All(j=>j.State=="Missed")&&scheduled.Jobs.Select(j=>j.Code).Distinct().Count()==3,"An offline schedule creates one independent approval ticket per market without duplicates");
    Check(MessageText.Approval(scheduled,scheduled.Jobs[1],scheduled.C).Contains("Marketplace: Amazon CA"),"Missed-run approval identifies its marketplace while using current connection settings");
    var invalid=new Project{Marketplaces=new(){{"US","10001"},{"CA","bad"}}};
    bool rejected=false;try{invalid.Add(now,true);}catch{rejected=true;}
    Check(rejected&&invalid.Jobs.Count==0,"Invalid market settings cannot leave a partially queued run");
    using(var picker=new MarketplacePicker(selected){ShowInTaskbar=false,Opacity=0}){
       picker.Show();await Task.Yield();
       Check(selected.Keys.All(m=>picker.Choices[m].Checked)&&picker.Choices.Count==23&&picker.Postcodes["UK"].Text=="SW1A 1AA","Marketplace picker restores all selections and postal codes");
       picker.Choices["CA"].Checked=false;Check(!picker.Postcodes["CA"].Enabled,"Unselected marketplace postal field is disabled");
       picker.Choices["CA"].Checked=true;Program.Capture(picker,"multi-market-picker");picker.Close();
    }
    using(var uiDb=new Vault(Path.Combine(Home,"multi-market-editor")))
    using(var editor=new EditProject(uiDb,p){ShowInTaskbar=false,Opacity=0}){
       IEnumerable<Control> All(Control root)=>root.Controls.Cast<Control>().SelectMany(c=>new[]{c}.Concat(All(c)));
       editor.Show();await Task.Yield();
       Check(All(editor).Any(c=>c.AccessibleName=="Select project marketplaces"&&c.Text=="US / CA / UK"),"Project editor clearly lists the selected marketplaces");
       var market=All(editor).OfType<ComboBox>().Single(c=>c.AccessibleName=="ASIN marketplace");
       var ids=All(editor).OfType<TextBox>().Single(c=>c.AccessibleName=="ASIN list");
       ids.Text="B000000001\tUS-001";market.SelectedIndex=1;ids.Text="B000000001\tCA-001";
       market.SelectedIndex=2;ids.Text="B000000002\tUK-002";market.SelectedIndex=0;
       Check(ids.Text.Contains("US-001")&&!ids.Text.Contains("CA-001"),"Switching ASIN marketplaces retains separate list drafts");
       Program.Capture(editor,"multi-market-project");
       All(editor).OfType<Button>().Single(b=>b.Text=="Save project").PerformClick();
       Check(editor.DialogResult==DialogResult.OK&&editor.Value.MarketLists["CA"].Skus["B000000001"]=="CA-001"&&editor.Value.MarketLists["US"].Skus["B000000001"]=="US-001"&&editor.Value.MarketLists["UK"].Items.SequenceEqual(new[]{"B000000002"}),"Saving the project retains separate ASIN/SKU lists, including different SKUs for the same ASIN");
       var saved=Vault.Decode(Vault.Encode(editor.Value));saved.Add(now,true);
       Check(saved.Jobs.TakeLast(3).Select(j=>j.Items.Single()).SequenceEqual(new[]{"B000000001","B000000001","B000000002"})&&saved.Jobs[^2].Options.Skus["B000000001"]=="CA-001","Per-market lists survive sync and queue the correct ASINs and SKUs");
    }
    await Delivery(selected);
 }
 static async Task Delivery(Dictionary<string,string> selected){
    using var db=new Vault(Path.Combine(Home,"multi-market-delivery"));
    var p=new Project{Name="Multi market",Items=["B000000001","B000000002"],Marketplaces=new(selected)};
    p.MarketLists=new(){
       ["US"]=new(){Items=["B000000001","B000000002"],Skus=new(){{"B000000001","US-001"}}},
       ["CA"]=new(){Items=["B000000001"],Skus=new(){{"B000000001","00015-CA"}}},
       ["UK"]=new(){Items=["B000000001"],Skus=new(){{"B000000001","UK-001"}}}
    };
    p.C.Sheet=new string('M',30);p.C.Notify=true;p.C.SaveRuns=true;p.C.TaskId="mock-market-task";p.C.Protect("mock-market-token");
    p.Own(db.Pc.Id);db.Pc.For(p).Trust(p);db.SavePc();db.Save(p);
    var engine=new Engine(db){Probe=()=>Task.FromResult(true)};
    var reads=new List<string>();
    engine.TestRead=(asin,c)=>{
       reads.Add(c.Market+":"+asin);var row=Record(asin,c);row["Buy Box"]="Winning";row["PDP Price"]=c.Market switch{"CA"=>29.5,"UK"=>15.5,_=>19.5};return Task.FromResult(row);
    };
    var book=new Workbook();var previous=Api.Fake;Api.Fake=book.Call;
    try{
       p.Add(DateTime.UtcNow,true);db.Save(p);
       for(int i=0;i<2;i++)await engine.Tick(true);
       Check(book.Messages.Count==0&&p.Jobs.Take(2).All(j=>j.SheetDelivered),"Sheets save during scanning while the combined ClickUp summary waits for every market");
       await engine.Tick(true);
       Check(p.Jobs.All(j=>j.State=="Done"&&j.SheetDelivered&&j.MessageDelivered)&&reads.Count==4&&p.Jobs[1].Results.Single().Val("SKU")=="00015-CA","All market jobs scan their own lists and automatically deliver full results");
       Check(book.Messages.Count==1&&selected.Keys.All(m=>book.Messages[0].Contains("Amazon "+m))&&book.Messages[0].Contains("Checked: 4")&&!book.Messages[0].Contains("B000000001"),"ClickUp sends one combined summary with aggregate and per-market counts and no ASIN details");
       Check(p.Jobs.Select(j=>j.BatchId).Distinct().Count()==1&&Vault.Decode(Vault.Encode(p)).Jobs.All(j=>j.BatchId==p.Jobs[0].BatchId),"Combined report grouping survives restart and sync");
       Check(book.Titles.Length==9&&book.Number("PDP analyser - Latest",1,6)==19.5&&book.Number("PDP analyser - Latest - CA",1,6)==29.5&&book.Number("PDP analyser - Latest - UK",1,6)==15.5,"The same ASIN keeps independent prices in separate Latest tabs");
       Check(book.Titles.Contains("ZonHack - Run history - CA")&&book.Titles.Contains("PDP analyser - History - UK")&&p.Jobs.Select(j=>j.SheetLink).Distinct().Count()==3,"Date history, per-run history and summary links point to each marketplace");
       await engine.Outbox(p);Check(book.Messages.Count==1,"Later delivery polling does not duplicate a successful combined summary");
       var ca=p.Jobs[1];p.PrepareDelivery(ca);book.FailClickUp=true;await engine.Outbox(p);int writes=book.Writes;
       Check(p.Jobs.All(j=>j.SheetDelivered&&j.NeedsMessage)&&book.Messages.Count==1,"A failed combined message stays pending across the whole batch after Sheets save");
       book.FailClickUp=false;await engine.Outbox(p);
       Check(book.Writes==writes&&book.Number("PDP analyser - Latest",1,6)==19.5&&book.Messages.Count==2&&p.Jobs.All(j=>j.MessageDelivered&&!j.NeedsMessage),"Combined ClickUp retry sends once without rewriting successful Sheet reports");
       p.PrepareDelivery(ca);engine.TestDeliverSheet=(job,c)=>c.Market=="CA"?throw new Exception("Mock CA Sheet failure"):Task.FromResult(job.SheetLink);
       await engine.Outbox(p);
       Check(ca.NeedsSheet&&book.Messages.Count==3&&book.Messages.Last().Contains("Google Sheet update pending"),"One market Sheet failure is identified in the combined summary without blocking ClickUp");
       engine.TestDeliverSheet=(job,c)=>Task.FromResult(job.SheetLink);await engine.Outbox(p);
       Check(!ca.NeedsSheet&&book.Messages.Count==3,"A later Sheet-only retry does not repeat the combined notification");
       File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"combined-report-example.txt"),book.Messages[0]);
       Check(p.Jobs.Select(j=>j.CsvPath(p.Id)).Distinct().Count()==3&&p.Jobs.All(j=>File.Exists(j.CsvPath(p.Id))),"Each marketplace keeps a separate local CSV file");
    }finally{Api.Fake=previous;}
 }
 sealed class Workbook {
    readonly Dictionary<int,JsonObject> sheets=new();
    readonly Dictionary<(int,int,int),JsonNode> cells=new();
    public List<string> Messages=new();
    public bool FailClickUp;
    public int Writes;
    public string[] Titles=>sheets.Values.Select(v=>v.Val("title")).ToArray();
    static JsonNode N(object value)=>JsonSerializer.SerializeToNode(value);
    JsonNode Value(int id,int row,int col)=>cells.GetValueOrDefault((id,row,col))?["userEnteredValue"] is JsonNode v?(v["numberValue"]??v["stringValue"])?.DeepClone()??JsonValue.Create(""):JsonValue.Create("");
    public double Number(string title,int row,int col)=>double.Parse(Value(sheets.Single(s=>s.Value.Val("title")==title).Key,row,col).ToString(),CultureInfo.InvariantCulture);
    public JsonNode Call(string url,string token,object body){
       if(url.StartsWith("https://api.clickup.com/")){if(FailClickUp)throw new Exception("Mock ClickUp failure");if(body!=null)Messages.Add(N(body)["comment_text"].ToString());return new JsonObject();}
       if(url.EndsWith(":batchUpdate")){
          Writes++;
          foreach(var op in N(body)["requests"].AsArray()){
             if(op["addSheet"]?["properties"] is JsonObject prop)sheets[(int)prop["sheetId"]]=(JsonObject)prop.DeepClone();
             if(op["updateCells"] is JsonNode update){
                int id=(int)update["start"]["sheetId"],r=(int)update["start"]["rowIndex"],c=(int)update["start"]["columnIndex"];
                foreach(var row in update["rows"].AsArray()){int col=c;foreach(var cell in row["values"].AsArray())cells[(id,r,col++)]=cell.DeepClone();r++;}
             }
          }
          return new JsonObject();
       }
       string decoded=Uri.UnescapeDataString(url);
       var ranges=Regex.Matches(decoded,@"'(?<tab>[^']+)'!(?<from>[A-Z]+)(?<start>\d*):(?<to>[A-Z]+)(?<end>\d*)");
       if(ranges.Count==0)return N(new{properties=new{title="Mock multi-market workbook"},sheets=sheets.Values.Select(p=>new{properties=p}).ToArray()});
       int Column(string letters){int n=0;foreach(char ch in letters)n=n*26+ch-'A'+1;return n-1;}
       var values=new List<object>();var blocks=new List<object>();
       foreach(Match range in ranges){
          int id=sheets.Single(s=>s.Value.Val("title")==range.Groups["tab"].Value).Key;
          int start=range.Groups["start"].Value==""?0:int.Parse(range.Groups["start"].Value)-1;
          int last=cells.Keys.Where(k=>k.Item1==id).Select(k=>k.Item2).DefaultIfEmpty(0).Max();
          int end=range.Groups["end"].Value==""?last:Math.Min(last,int.Parse(range.Groups["end"].Value)-1);
          int from=Column(range.Groups["from"].Value),to=Column(range.Groups["to"].Value);
          var rows=Enumerable.Range(start,Math.Max(0,end-start+1)).ToArray();
          values.Add(new{values=rows.Select(r=>Enumerable.Range(from,to-from+1).Select(c=>Value(id,r,c)).ToArray()).ToArray()});
          blocks.Add(new{startRow=start,rowData=rows.Select(r=>new{values=Enumerable.Range(from,to-from+1).Select(c=>new{formattedValue=Value(id,r,c).ToString(),note=cells.GetValueOrDefault((id,r,c))?["note"]?.ToString()}).ToArray()}).ToArray()});
       }
       if(url.Contains("values:batchGet"))return N(new{valueRanges=values});
       if(url.Contains("/values/"))return N(values[0]);
       return N(new{sheets=new[]{new{data=blocks}}});
    }
 }
}
