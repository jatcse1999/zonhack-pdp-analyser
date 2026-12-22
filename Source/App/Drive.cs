namespace PDP;
sealed class Drive(Vault vault){
    public string Status="Local only";
    public DateTime Last;
    Device PC=>vault.Pc;
    string url="",auth="",keyfile="";
    DateTime expires;
    public async Task<JsonNode> Call(string suffix,object body=null){
       var c=new Config{Sheet=PC.Sheet,Key=PC.Key};
       string target="https://sheets.googleapis.com/v4/spreadsheets/"+c.SheetId();
       if(target!=url||PC.Key!=keyfile||DateTime.UtcNow>=expires){
          auth=await Api.Authenticate(c);url=target;keyfile=PC.Key;expires=DateTime.UtcNow.AddMinutes(45);
       }
       return await Api.Request(url+suffix,auth,body);
    }
    public const string Meta="?fields=properties(title),sheets(properties(sheetId,title,gridProperties(rowCount))),namedRanges(namedRangeId,name)";
    static string Tab(string id)=>"ZP_"+id;
    static object Row(params string[] values)=>new{values=values.Select(s=>new{userEnteredValue=new{stringValue=s}}).ToArray()};
    public static object[] Changes(Project p,int tab,int height,string version){
       string packed=Convert.ToBase64String(Vault.Encode(p));
       var rows=new List<object>{Row("ZonHack v4",p.Name,p.Id,version,p.Machine,p.Beat.ToString("O"))};
       for(int i=0;i<packed.Length;i+=36000)rows.Add(Row(packed.Substring(i,Math.Min(36000,packed.Length-i))));
       var req=new List<object>();
       if(height==0)req.Add(new{addSheet=new{properties=new{sheetId=tab,title=Tab(p.Id),gridProperties=new{rowCount=rows.Count,columnCount=6,frozenRowCount=1}}}});
       else{
          // A stale client cannot update a guard deleted by another batch.
          req.Add(new{updateNamedRange=new{namedRange=new{namedRangeId=p.Revision,name="claimed_"+version},fields="name"}});
          req.Add(new{deleteNamedRange=new{namedRangeId=p.Revision}});
          if(height!=rows.Count)req.Add(new{updateSheetProperties=new{properties=new{sheetId=tab,gridProperties=new{rowCount=rows.Count}},fields="gridProperties.rowCount"}});
       }
       req.Add(new{addNamedRange=new{namedRange=new{namedRangeId=version,name=(p.Deleted?"removed_":"guard_")+p.Id,range=new{sheetId=tab,startRowIndex=0,endRowIndex=1,startColumnIndex=0,endColumnIndex=1}}}});
       req.Add(new{updateCells=new{start=new{sheetId=tab,rowIndex=0,columnIndex=0},rows,fields="userEnteredValue"}});
       return req.ToArray();
    }
    public async Task Sync(){
       if(!PC.Connected){Status="Local only";return;}
       try{
         var meta=await Call(Meta);
         var guards=(meta["namedRanges"]?.AsArray()??new JsonArray()).ToDictionary(n=>n["name"].ToString(),n=>n["namedRangeId"].ToString());
         var tabs=meta["sheets"].AsArray().Select(n=>n["properties"]).Where(n=>Regex.IsMatch(n["title"].ToString(),"^ZP_[0-9a-f]{32}$")).ToDictionary(n=>n["title"].ToString()[3..]);
         foreach(var id in tabs.Keys.Union(vault.AllProjects.Select(p=>p.Id)).ToArray()){
            var p=vault.AllProjects.FirstOrDefault(v=>v.Id==id);var tab=tabs.GetValueOrDefault(id);
            bool removed=guards.ContainsKey("removed_"+id);
            var rev=guards.GetValueOrDefault((removed?"removed_":"guard_")+id,"");
            if(tab!=null&&rev=="")throw new Exception("Missing project version marker. Use an intact sync file.");
            if(tab==null&&p?.Revision!="")throw new Exception("Missing sync tab. Restore the original Drive file.");
            if(tab!=null&&(p==null||rev!=p.Revision||removed&&!p.Deleted)){
               var data=(await Call("/values/"+Uri.EscapeDataString("'"+Tab(id)+"'!A:F")))["values"].AsArray();
               if(data[0][0].ToString()!="ZonHack v4"||data[0][2].ToString()!=id||data[0][3].ToString()!=rev)throw new Exception("Drive version changed. Retrying later.");
               var remote=Vault.Decode(Convert.FromBase64String(string.Concat(data.Skip(1).Select(r=>r[0].ToString()))));
               if(remote.Id!=id)throw new Exception("Unexpected project ID.");
               remote.Revision=rev;
               if(removed){
                  if(p!=null&&!p.Deleted)vault.Version(p,"before synced deletion");
                  remote.MarkDeleted(remote.DeletedAt==default?DateTime.UtcNow:remote.DeletedAt);
                  vault.Save(remote,false);continue;
               }
               if(p?.Deleted==true){
                  vault.Version(remote,"remote edit before deletion");
                  remote.MarkDeleted(p.DeletedAt);vault.Save(remote);p=remote;
               }else{
               if(p!=null&&p.Dirty){
                   vault.Version(p,"conflict");
                   remote.Trouble="Concurrent change. Local copy saved under Versions.";
               }
               vault.Save(remote,false);
               continue;
               }
            }
            if(p==null||!p.Dirty)continue;
            var version="zh"+Guid.NewGuid().ToString("N");
            var requests=Changes(p,tab==null?Random.Shared.Next(10000,2000000000):(int)tab["sheetId"],tab==null?0:(int)tab["gridProperties"]["rowCount"],version);
            await Call(":batchUpdate",new{requests});
            p.Revision=version;vault.Save(p,false);
         }
         Last=DateTime.UtcNow;Status="Synced "+DateTime.Now.ToString("HH:mm");
       }catch(Exception e){Status="Pending • "+Err(e);throw;}
    }
}
