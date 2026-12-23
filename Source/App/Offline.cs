namespace PDP;
static class Offline {
 public static async Task Exercise(){

    bool created=false;int saves=0,comments=0,messages=0;
    var cfg=new Config{Sheet=new string('S',30),Seller="Test",TaskId="https://app.clickup.com/t/demo123",Notify=true,Workspace="999",Members="123,123"};
    cfg.Skus["B000000005"]="00015";
    cfg.Protect("fake-test-value");
    Diagnostics.Check(cfg.Secret()=="fake-test-value","Windows encrypted credential");
    var rows=new List<JsonObject>();
    for(int i=0;i<6;i++){
       var r=Record("B"+i.ToString("D9"),cfg,i<5?"Amazon CAPTCHA":"");
       if(i==5){r["Buy Box"]="Winning";r["PDP Title"]="Original";r["PDP Price"]=25.20;r["_image"]="photo-a";}
       rows.Add(r);
    }
    JsonNode N(object o)=>JsonSerializer.SerializeToNode(o);
    var grid=new Dictionary<(int id,int row,int col),JsonNode>();
    var props=new List<JsonNode>();
    var hidden=new Dictionary<(int,int),bool>();
    Api.Fake=(url,token,body)=>{
        if(url.StartsWith("https://api.clickup.com/")){
            if(token!="fake-test-value")throw new Exception("Token handling");
            if(url.EndsWith("direct_message"))return N(new{data=new{id="sample"}});
            var data=N(body);
            if(url.EndsWith("/comment")&&data["comment_text"].ToString().Contains("Needs Check: 5"))comments++;
            if(url.EndsWith("/messages")&&data["content"].ToString().Contains("Needs Check: 5"))messages++;
            return new JsonObject();
        }
        if(url.EndsWith(":batchUpdate")){
            var req=N(body)["requests"].AsArray();
            foreach(var op in req){
               if(op["addSheet"]!=null){props.Add(op["addSheet"].DeepClone());created=true;}
               if(op["appendDimension"]?["dimension"]?.ToString()=="COLUMNS"){
                  int expandedId=(int)op["appendDimension"]["sheetId"];
                  var prop=props.Single(x=>(int)x["properties"]["sheetId"]==expandedId)["properties"]["gridProperties"];
                  prop["columnCount"]=(int)prop["columnCount"]+(int)op["appendDimension"]["length"];
               }
               var change=op["updateDimensionProperties"];
               if(change?["fields"]?.ToString()=="hiddenByUser"){
                  var rr=change["range"];
                  for(int a=(int)rr["startIndex"];a<(int)rr["endIndex"];a++)hidden[((int)rr["sheetId"],a)]=(bool)change["properties"]["hiddenByUser"];
               }
               var u=op["updateCells"];if(u==null)continue;
               var pos=u["start"];int id=(int)pos["sheetId"],row=(int)pos["rowIndex"],col=(int)pos["columnIndex"];
               foreach(var cell in u["rows"][0]["values"].AsArray()){
                  var value=cell["userEnteredValue"];
                  if(col>=Fields.Length||row<0||id<321778||id>321779)throw new Exception("Bad Sheets range");
                  if(value!=null && value["stringValue"]==null && value["numberValue"]==null)throw new Exception("Bad cell");
                  grid[(id,row,col++)]=cell;
               }
            }
            if(req.Any(op=>op["updateCells"]?["start"]?["rowIndex"]?.ToString()=="1"))saves++;
            return new JsonObject();
        }
        if(url.Contains("fields=properties("))return N(new{properties=new{title="Demo report"},sheets=props});
        if(!created)throw new Exception("Tabs not created.");
        var ranges=Regex.Matches(Uri.UnescapeDataString(url),@"ranges='PDP analyser - (Latest|History)'!([A-Z]+)(\d+):([A-Z]+)(\d+)").Select(m=>(id:m.Groups[1].Value=="Latest"?321778:321779,from:int.Parse(m.Groups[3].Value)-1,to:int.Parse(m.Groups[5].Value)-1,start:m.Groups[2].Value,finish:m.Groups[4].Value)).ToArray();
        if(ranges.Length==0)throw new Exception("Missing ranges");
        JsonNode Val(int id,int n,int j){
            var u=grid.GetValueOrDefault((id,n,j))?["userEnteredValue"];
            return u?["numberValue"]??u?["stringValue"]??JsonValue.Create("");
        }
        if(url.Contains("values:batchGet")){
           var blocks=new List<object>();
           foreach(var r in ranges){
             var lines=new List<object>();
             for(int n=r.from;n<=r.to&&grid.ContainsKey((r.id,n,0));n++)
               lines.Add(Enumerable.Range(0,r.finish=="B"?2:5).Select(i=>Val(r.id,n,i)).ToArray());
             blocks.Add(new{values=lines});
           }
           return N(new{valueRanges=blocks});
        }
        var dataRows=ranges.Select(r=>new{startRow=r.from,rowData=new[]{new{values=Enumerable.Range(r.start=="A"?0:24,r.start=="A"?(r.finish=="AM"?39:Fields.Length):14).Select(i=>new{formattedValue=Val(r.id,r.from,i).ToString(),note=grid.GetValueOrDefault((r.id,r.from,i))?["note"]?.ToString()}).ToArray()}}}).ToArray();
        return N(new{sheets=new[]{new{data=dataRows}}});
    };
    try{
       var sync=new Sheets(cfg);
       await sync.Init(true);
       Diagnostics.Check(props.Count==2&&grid.Count==Fields.Length*2,"Two separate reports with the SKU column");
       await sync.Sync(rows);await sync.Init(true);
       Diagnostics.Check(saves==1&&rows.All(x=>x.Val("_sync")=="Saved"),"Sheets save and verification");
       await Api.Send(cfg,rows,sync.Link);
       Diagnostics.Check(comments==1&&messages==1,"One task comment and DM using a mock endpoint");
       var last=rows.Last();last["PDP Title"]="Updated";last["_image"]="photo-b";
       await sync.Sync([last]);
       Diagnostics.Check(last.Val("Title Change Status")=="Changed"&&last.Val("Main Image Change Status")=="Changed"&&grid.Count==Fields.Length*14,"Same-day update and change detection");
       await sync.Sync([Record(last.Val("ASIN"),cfg,"Amazon CAPTCHA")]);
       Diagnostics.Check(grid[(321778,6,6)]["userEnteredValue"]["numberValue"].ToString()=="25.2","Retained price on a later CAPTCHA");
       last["Date"]=(int)last["Date"]+1;await sync.Sync([last]);
       Diagnostics.Check(grid.Count==Fields.Length*15,"Next day adds only one history row");
       cfg.Columns=["Sold by","Image Count"];cfg.IncludeSync=false;
       await sync.Init(true);
       Diagnostics.Check(hidden.Count==Fields.Length*2&&hidden.Values.Count(v=>!v)==10&&hidden[(321778,6)]&&!hidden[(321779,5)],"Hide optional columns in both tabs");
       last["PDP Price"]=11;last["Image Count"]=8;last["Sold by"]="Test";
       await sync.Sync([last]);
       Diagnostics.Check(grid[(321778,6,6)]["userEnteredValue"]["numberValue"].ToString()=="25.2"&&grid[(321778,6,29)]["userEnteredValue"]["numberValue"].ToString()=="8","Selective writes preserve hidden price");
       var fresh=Record("B000000099",cfg,"Amazon CAPTCHA");await sync.Sync([fresh]);
       Diagnostics.Check(!grid.ContainsKey((321778,7,6))&&grid[(321778,7,4)]["userEnteredValue"]["stringValue"].ToString()=="CHECK","New rows skip unchecked fields and keep CHECK");
       cfg.Columns=null;await sync.Init(true);
       Diagnostics.Check(!hidden.Values.Any(x=>x),"Restore all fields without replacing report tabs");
       foreach(var prop in props){int id=(int)prop["properties"]["sheetId"];grid.Remove((id,0,39));prop["properties"]["gridProperties"]["columnCount"]=39;}
       await sync.Init(true);
       Diagnostics.Check(grid[(321778,0,39)]["userEnteredValue"]["stringValue"].ToString()=="SKU"&&grid[(321778,6,6)]["userEnteredValue"]["numberValue"].ToString()=="25.2","Legacy report adds SKU without moving existing prices");
       last["SKU"]="00015";await sync.Sync([last]);
       Diagnostics.Check(grid[(321778,6,39)]["userEnteredValue"]["stringValue"].ToString()=="00015","Sheet SKU keeps leading zeros");
    }finally{Api.Fake=null;}
 }
}
