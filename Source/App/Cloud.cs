using System.Net.Http.Headers;
namespace PDP;
static class Api {
 internal static Func<string,string,object,JsonNode> Fake;
 static readonly HttpClient client=new(new HttpClientHandler { AllowAutoRedirect=false }){Timeout=TimeSpan.FromSeconds(38)};
 public static async Task<JsonNode> Request(string url,string token="", object post=null, bool click=false){
    if(Program.Test && Fake!=null)return Fake(url,token,post);
    using var req=new HttpRequestMessage(post==null?HttpMethod.Get:HttpMethod.Post,url);
    if(token!="")req.Headers.TryAddWithoutValidation("Authorization",click?token:"Bearer "+token);
    if(post!=null)req.Content=post as HttpContent??new StringContent(JsonSerializer.Serialize(post),Encoding.UTF8,"application/json");
    using var response=await client.SendAsync(req);
    string body=await response.Content.ReadAsStringAsync();
    if(!response.IsSuccessStatusCode){
       var code=(int)response.StatusCode;
       string advice=code==403||code==404?(click?"Check the selected destination.":"Share the Google Sheet with the service account as Editor."):code==429?"Request limit reached. Try again later.":code is 400 or 401?"Check credentials and destination.":"Check the connection.";
       throw new Exception((click?"ClickUp":"Google")+" HTTP "+code+". "+advice);
    }
    return string.IsNullOrWhiteSpace(body)?new JsonObject():JsonNode.Parse(body);
 }
 public static JsonObject Key(Config cfg){
    string path=cfg.KeyFile();
    if(!File.Exists(path))throw new Exception("Choose a Google service-account JSON file.");
    var key=JsonNode.Parse(File.ReadAllText(path))?.AsObject();
    if(key.Val("type")!="service_account"||key.Val("client_email")==""||key.Val("private_key")=="")throw new Exception("Select a valid Google service-account JSON.");
    return key;
 }
 static string B64(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
 static string Part(object val)=>B64(JsonSerializer.SerializeToUtf8Bytes(val));
 public static async Task<string> Authenticate(Config cfg){
    if(Program.Test && Fake!=null)return "fixture";
    var key=Key(cfg);const string oauth="https://oauth2.googleapis.com/token";
    long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    using var rsa=RSA.Create();rsa.ImportFromPem(key.Val("private_key"));
    string input=Part(new{alg="RS256",typ="JWT"})+"."+Part(new{iss=key.Val("client_email"),scope="https://www.googleapis.com/auth/spreadsheets",aud=oauth,iat=now,exp=now+3500});
    string jwt=input+"."+B64(rsa.SignData(Encoding.ASCII.GetBytes(input),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
    var resp=await Request(oauth,"",new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","urn:ietf:params:oauth:grant-type:jwt-bearer"},{"assertion",jwt}}));
    return resp["access_token"].ToString();
 }
 public static async Task TestClick(Config c){
    c.CheckNotify(true);string token=c.Secret();
    JsonNode task=null;
    if(c.TaskKey()!="")task=await Request("https://api.clickup.com/api/v2/task/"+c.TaskKey(),token,null,true);
    if(c.UserIds().Length==0)return;
    var teams=(await Request("https://api.clickup.com/api/v2/team",token,null,true))["teams"]?.AsArray()??new JsonArray();
    bool Members(JsonNode team)=>!c.UserIds().Except((team["members"]?.AsArray()??new JsonArray()).Select(m=>m["user"]?["id"]?.ToString()??"")).Any();
    var matches=teams.Where(Members).ToArray();
    if(c.Workspace==""){
       string taskWorkspace=task?["team_id"]?.ToString();
       var selected=taskWorkspace!=null?matches.FirstOrDefault(t=>t["id"]?.ToString()==taskWorkspace):matches.Length==1?matches[0]:null;
       if(selected==null){
          if(matches.Length==0)throw new Exception("The selected Member IDs do not belong to a workspace accessible with this token. Clear Member IDs for task comments only.");
          throw new Exception("More than one workspace matches. Enter the Workspace ID or provide a task in the intended workspace.");
       }
       c.Workspace=selected["id"].ToString();
    }
    var workspace=teams.FirstOrDefault(t=>t["id"]?.ToString()==c.Workspace);
    if(workspace==null||!Members(workspace))throw new Exception("Workspace and Member IDs do not match this token. Clear Member IDs if you only want task comments.");
    c.CheckNotify();
 }
 public static string Summary(Config c,List<JsonObject> rows,string link){
    string Clean(string text)=>Regex.Replace(text??"",@"[\r\n]+"," ").Trim();
    int Count(string state)=>rows.Count(x=>x.Val("Buy Box")==state);
    string date=rows.FirstOrDefault()?.Display("Date");
    if(string.IsNullOrEmpty(date))date=DateTime.UtcNow.AddHours(6).ToString("yyyy-MM-dd");
    var lines=new List<string>{
       "ZonHack | Amazon "+c.Market+" | "+date,
       $"Summary: {rows.Count} Checked | {Count("Winning")} Winning | {Count("Not Winning")} Not Winning | {Count("CHECK")} Needs Check"
    };
    if(Count("No Buy Box")>0)lines[1]+=" | "+Count("No Buy Box")+" No Buy Box";
    if(Count("Offer found")>0)lines[1]+=" | "+Count("Offer found")+" Offer Found";
    lines.Add("");lines.Add(Clean(c.Brand==""?c.Seller==""?"Project":c.Seller:c.Brand)+":");
    foreach(var row in rows){
       string asin=row.Val("ASIN"),sku=row.Val("SKU");
       if(sku=="")sku=c.Skus.GetValueOrDefault(asin,"");
       lines.Add(Clean(asin)+" | SKU: "+(sku==""?"—":Clean(sku))+" – "+Clean(row.Val("Buy Box"))+" | "+(row.Val("Sold by")==""?"—":Clean(row.Val("Sold by")))+" | "+(row.Display("PDP Price")==""?"—":Clean(row.Display("PDP Price"))));
    }
    if(link!=""){lines.Add("");lines.Add("Report: "+link);}
    return string.Join("\n",lines);
 }
 public static string[] Parts(string message,int limit=6000){
    var parts=new List<string>();var block=new StringBuilder();
    foreach(var line in message.Split('\n')){
       int offset=0;
       do{
          int count=Math.Min(limit,line.Length-offset);
          if(count>0&&offset+count<line.Length&&char.IsHighSurrogate(line[offset+count-1]))count--;
          var chunk=line.Substring(offset,count);
          if(block.Length>0&&block.Length+chunk.Length+1>limit){parts.Add(block.ToString().TrimEnd('\n'));block.Clear();}
          block.Append(chunk).Append('\n');offset+=count;
       }while(offset<line.Length);
    }
    if(block.Length>0)parts.Add(block.ToString().TrimEnd('\n'));
    return parts.ToArray();
 }
 public static async Task Send(Config c,List<JsonObject> rows,string link,string changes="",Project project=null,Job job=null,string deliveryNote=""){
    string msg=MessageText.Completion(c,rows,link,changes,project,job);
    if(deliveryNote!="")msg+="\n\n"+deliveryNote;
    await SendText(c,msg);
 }
 public static async Task SendTest(Config c,string projectName){
    await TestClick(c);
    string name=projectName==""?"Project connection":Regex.Replace(projectName,@"[\r\n]+"," ");
    string message="ZonHack | TEST MESSAGE\nProject: "+name+"\nAmazon "+c.Market+"\nTime: "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm zzz")+"\n\nClickUp delivery test. No ASIN scan or Google Sheet update was performed.";
    await SendText(c,message);
 }
 static async Task SendText(Config c,string msg){
    c.CheckNotify();
    string key=c.Secret(),chat="https://api.clickup.com/api/v3/workspaces/"+c.Workspace+"/chat/channels/";
    var parts=Parts(msg);
    var errors=new List<string>();
    if(c.TaskKey()!="")try{foreach(var part in parts)await Request("https://api.clickup.com/api/v2/task/"+c.TaskKey()+"/comment",key,new{comment_text=part,notify_all=false},true);}catch(Exception ex){errors.Add("Task: "+Err(ex));}
    foreach(var id in c.UserIds())try{
        var result=await Request(chat+"direct_message",key,new{user_ids=new[]{id}},true);
        string channel=(result["data"]?["id"]??result["id"])?.ToString();
        if(string.IsNullOrEmpty(channel))throw new Exception("Missing DM channel ID.");
        foreach(var part in parts)await Request(chat+Uri.EscapeDataString(channel)+"/messages",key,new{type="message",content=part,content_format="text/md"},true);
    }catch(Exception ex){errors.Add(id+": "+Err(ex));}
    if(errors.Count>0)throw new Exception("ClickUp unconfirmed. "+string.Join(" ",errors));
 }
}

partial class Sheets(Config cfg) {
 public const string Marker="Managed by PDP analyser v1. One row per ASIN in Latest and per date and ASIN in History.";
 public static readonly string[] Tabs={"PDP analyser - Latest","PDP analyser - History"};
 readonly string url="https://sheets.googleapis.com/v4/spreadsheets/"+cfg.SheetId();
 string auth="";DateTime expiry=DateTime.MinValue;
 readonly int[] ids=new int[2],sizes=new int[2];
 public string Link=>cfg.Link()+"#gid="+ids[0];
 static string Escape(string v)=>Uri.EscapeDataString(v);
 static string Range(int t,string range)=>Escape("'"+Tabs[t]+"'!"+range);
 async Task<JsonNode> Call(string endpoint,object post=null){
    if(DateTime.UtcNow>=expiry){auth=await Api.Authenticate(cfg);expiry=DateTime.UtcNow.AddMinutes(50);}
    return await Api.Request(url+endpoint,auth,post);
 }
 public static object Cell(JsonNode val,string col,bool head=false,string note=null,string market="US"){
    var format=new Dictionary<string,object>{{"verticalAlignment","MIDDLE"},{"wrapStrategy",head?"WRAP":"CLIP"}};
    if(head){format["backgroundColor"]=new{red=.88,green=.94,blue=.95};format["textFormat"]=new{bold=true};}
    else if(col=="Buy Box")format["backgroundColor"]=val?.ToString() switch{
        "Winning"=>new{red=.83,green=.96,blue=.9},"Not Winning"=>new{red=1.0,green=.86,blue=.83},"CHECK"=>new{red=1.0,green=.94,blue=.78},_=>new{red=.9,green=.94,blue=.98}};
    if(!head){
        string type=col switch{"Date"=>"DATE","Time (BDT)"=>"TIME","PDP Price" or "Crossed Price"=>"CURRENCY","Savings"=>"PERCENT",_=>""};
        if(type!="")format["numberFormat"]=new{type,pattern=type switch{"DATE"=>"yyyy-mm-dd","TIME"=>"hh:mm:ss","CURRENCY"=>(market=="UK"?"\"£\"#,##0.00":"\"$\"#,##0.00"),_=>"0.0%"}};
    }
    var cell=new Dictionary<string,object>{{"userEnteredFormat",format}};
    if(val!=null&&val.ToString()!="")cell["userEnteredValue"]=val.GetValueKind()==JsonValueKind.Number?(object)new{numberValue=val}:new{stringValue=val.ToString()};
    if(note!=null)cell["note"]=note;
    return cell;
 }
 static object Update(int id,int row,int col,object[] cells)=>new{updateCells=new{start=new{sheetId=id,rowIndex=row-1,columnIndex=col},rows=new[]{new{values=cells}},fields="userEnteredValue,userEnteredFormat,note"}};
 public static void NewTab(List<object> req,int id,string title){
    req.Add(new{addSheet=new{properties=new{sheetId=id,title,gridProperties=new{rowCount=500,columnCount=Fields.Length,frozenRowCount=1,frozenColumnCount=1}}}});
    req.Add(Update(id,1,0,Fields.Select((x,i)=>Cell(x,x,true,i==0?Marker:null)).ToArray()));
    void Resize(string dim,int i,int width)=>req.Add(new{updateDimensionProperties=new{range=new{sheetId=id,dimension=dim,startIndex=i,endIndex=i+1},properties=new{pixelSize=width},fields="pixelSize"}});
    Resize("ROWS",0,48);
    for(int i=0;i<Fields.Length;i++){var field=Spec.FirstOrDefault(s=>s[0].ToString()==Fields[i]);Resize("COLUMNS",i,field==null?150:(int)field[1]);}
    req.Add(new{setBasicFilter=new{filter=new{range=new{sheetId=id,startRowIndex=0,startColumnIndex=0,endColumnIndex=Fields.Length}}}});
 }
 public async Task<string> Init(bool create){
    var meta=await Call("?fields=properties(title),sheets(properties(sheetId,title,gridProperties(rowCount,columnCount)))");
    var tabs=meta["sheets"].AsArray().Select(x=>x["properties"]).ToList();
    var used=tabs.Select(x=>(int)x["sheetId"]).ToHashSet();
    var req=new List<object>();
    for(int t=0;t<2;t++){
        var tab=tabs.FirstOrDefault(x=>x["title"].ToString()==Tabs[t]);
        if(tab!=null){
           ids[t]=(int)tab["sheetId"];sizes[t]=(int)tab["gridProperties"]["rowCount"];
           var response=await Call("?ranges="+Range(t,(tab["gridProperties"]["columnCount"]?.GetValue<int>()??Fields.Length)<Fields.Length?"A1:AM1":"A1:AN1")+"&fields=sheets(data(rowData(values(formattedValue,note))))");
           var cells=response["sheets"]?[0]?["data"]?[0]?["rowData"]?.AsArray().FirstOrDefault()?["values"]?.AsArray();
           bool legacy=cells?.Count==Fields.Length-1&&cells.Select(c=>c["formattedValue"]?.ToString()).SequenceEqual(Fields.Take(Fields.Length-1));
           if(cells==null||cells[0]["note"]?.ToString()!=Marker||!legacy&&!cells.Select(c=>c["formattedValue"]?.ToString()).SequenceEqual(Fields))
              throw new Exception("Unrecognized tab "+Tabs[t]+". No changes. Choose a different sheet.");
           if(legacy&&create){
              int columns=tab["gridProperties"]["columnCount"]?.GetValue<int>()??Fields.Length-1;
              if(columns<Fields.Length)req.Add(new{appendDimension=new{sheetId=ids[t],dimension="COLUMNS",length=Fields.Length-columns}});
              req.Add(Update(ids[t],1,Fields.Length-1,new[]{Cell("SKU","SKU",true)}));
           }
        }else if(create){
           int id=321778;while(!used.Add(id))id++;
           ids[t]=id;sizes[t]=500;NewTab(req,id,Tabs[t]);
        }
    }
    if(create)foreach(int id in ids){
       for(int i=0;i<Fields.Length;){
           int start=i;bool hide=!cfg.Has(Fields[i]);
           while(i<Fields.Length&&!cfg.Has(Fields[i])==hide)i++;
           req.Add(new{updateDimensionProperties=new{range=new{sheetId=id,dimension="COLUMNS",startIndex=start,endIndex=i},properties=new{hiddenByUser=hide},fields="hiddenByUser"}});
       }
    }
    if(req.Count>0)await Call(":batchUpdate",new{requests=req});
    return meta["properties"]["title"].ToString();
 }

 public async Task Sync(List<JsonObject> rows){
    if(rows.Count==0)return;
    var lists=(await Call("/values:batchGet?valueRenderOption=UNFORMATTED_VALUE&ranges="+Range(0,"A1:B"+sizes[0])+"&ranges="+Range(1,"A1:B"+sizes[1])))["valueRanges"].AsArray();
    var index=new[]{new Dictionary<string,int>(),new Dictionary<string,int>()};
    int[] last=new int[2];
    for(int t=0;t<2;t++){
        var data=lists[t]["values"].AsArray();
        if(data[0][0].ToString()!="ASIN"||data[0][1].ToString()!="Date")throw new Exception("Report layout changed. Local results are safe.");
        last[t]=data.Count;
        for(int j=1;j<data.Count;j++){
            var row=data[j].AsArray();if(row.Count<2||row[0].ToString()=="")continue;
            string key=row[0].ToString()+(t==1?"|"+row[1]:"");
            if(!index[t].TryAdd(key,j+1))throw new Exception("Duplicate record in "+Tabs[t]+". Review the sheet.");
        }
    }
    var existing=rows.Where(r=>index[0].ContainsKey(r.Val("ASIN"))).Select(r=>index[0][r.Val("ASIN")]).ToArray();
    if(existing.Length>0&&cfg.Any("Title Change Status","Main Image Change Status")){
        var query=string.Join("&",existing.Select(i=>"ranges="+Range(0,$"Y{i}:AL{i}")));
        var blocks=(await Call("?"+query+"&fields=sheets(data(startRow,rowData(values(formattedValue,note))))"))["sheets"][0]["data"].AsArray();
        foreach(var block in blocks){
            int row=1+(int)block["startRow"];
            var vals=block["rowData"]?.AsArray().FirstOrDefault()?["values"]?.AsArray();
            var d=rows.FirstOrDefault(x=>index[0].GetValueOrDefault(x.Val("ASIN"))==row);
            if(d!=null&&vals!=null&&vals.Count>0&&(d.Val("PDP Title")!=""||d.Val("_image")!="")){
                var img=vals.Count>13?vals[13]["note"]?.ToString()?.Replace("Main image ID: ",""):"";
                var oldTitle=vals[0]["formattedValue"]?.ToString()??"";
                var titleResult=d.Val("Title Change Status");var imgResult=d.Val("Main Image Change Status");
                Compare(d,oldTitle,img??"");
                if(!cfg.Has("PDP Title")||oldTitle==""||titleResult is "Changed" or "Unchanged")d["Title Change Status"]=titleResult;
                if(string.IsNullOrEmpty(img)||imgResult is "Changed" or "Unchanged")d["Main Image Change Status"]=imgResult;
            }
        }
    }
    var req=new List<object>();var verify=new List<(int t,int n,JsonObject r)>();
    foreach(var d in rows){
        var asin=d.Val("ASIN");var key=asin+"|"+d.Val("Date");
        bool retain=d.Val("Check Notes").Contains("CAPTCHA")&&index[1].ContainsKey(key);
        for(int t=0;t<2;t++){
            string k=t==0?asin:key;
            int n=index[t].GetValueOrDefault(k);
            if(n!=0&&retain){
               req.Add(Update(ids[t],n,4,[Cell("CHECK","Buy Box")]));
               if(cfg.Has("Check Notes"))req.Add(Update(ids[t],n,27,[Cell("Amazon CAPTCHA. Earlier observations retained.","Check Notes")]));
            }else{
               if(n==0){n=++last[t];index[t][k]=n;}
               // Update only contiguous active cells. Omitted fields and their notes stay intact.
               for(int i=0;i<Fields.Length;){
                  if(!cfg.Has(Fields[i])){i++;continue;}
                  int start=i;var cells=new List<object>();
                  while(i<Fields.Length&&cfg.Has(Fields[i])){
                      string f=Fields[i++];
                      cells.Add(Cell(d[f],f,false,f=="Main Image Change Status"&&d.Val("_image")!=""?"Main image ID: "+d.Val("_image"):null,cfg.Market));
                  }
                  req.Add(Update(ids[t],n,start,cells.ToArray()));
               }
            }
            verify.Add((t,n,d));
        }
    }
    for(int t=0;t<2;t++)if(last[t]>sizes[t]){
        sizes[t]=last[t]+500;
        req.Insert(0,new{updateSheetProperties=new{properties=new{sheetId=ids[t],gridProperties=new{rowCount=sizes[t]}},fields="gridProperties.rowCount"}});
    }
    await Call(":batchUpdate",new{requests=req});
    var values=(await Call("/values:batchGet?valueRenderOption=UNFORMATTED_VALUE&"+string.Join("&",verify.Select(v=>"ranges="+Range(v.t,$"A{v.n}:E{v.n}")))))["valueRanges"].AsArray();
    for(int j=0;j<verify.Count;j++){
       var actual=values[j]["values"][0];var r=verify[j].r;
       if(actual[0].ToString()!=r.Val("ASIN")||actual[1].ToString()!=r.Val("Date")||actual[4].ToString()!=r.Val("Buy Box"))throw new Exception("Sheet verification failed. Check "+r.Val("ASIN"));
    }
    foreach(var d in rows)d["_sync"]="Saved";
 }
}
