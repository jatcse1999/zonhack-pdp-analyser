namespace PDP;
partial class Sheets {
 const string ArchiveName="ZonHack - Run history";
 const string ArchiveTag="ZonHack 4.1 / Per-run history / Do not edit the run code";
 static string[] ArchiveKeys=>["Run code","Due (BDT)",..Fields];
 static string ArchiveRange(string s)=>Escape("'"+ArchiveName+"'!"+s);
 public async Task Archive(Job job){
    if(job.Results.Count==0)return;
    var props=(await Call("?fields=sheets(properties(sheetId,title,gridProperties(rowCount)))"))["sheets"].AsArray().Select(x=>x["properties"]).ToArray();
    var found=props.FirstOrDefault(x=>x["title"].ToString()==ArchiveName);
    int id=found==null?Random.Shared.Next(1000000,2000000000):(int)found["sheetId"];
    var requests=new List<object>();
    var keys=ArchiveKeys;
    var existing=new HashSet<string>(StringComparer.Ordinal);
    int last=1;
    if(found==null){
       requests.Add(new{addSheet=new{properties=new{sheetId=id,title=ArchiveName,gridProperties=new{rowCount=Math.Max(500,job.Results.Count+1),columnCount=keys.Length,frozenRowCount=1,frozenColumnCount=1}}}});
       requests.Add(Update(id,1,0,keys.Select((k,i)=>Cell(k,k,true,i==0?ArchiveTag:null)).ToArray()));
       for(int i=0;i<keys.Length;i++){
          var spec=Spec.FirstOrDefault(s=>s[0].ToString()==keys[i]);
          int width=spec==null?164:(int)spec[1];
          requests.Add(new{updateDimensionProperties=new{range=new{sheetId=id,dimension="COLUMNS",startIndex=i,endIndex=i+1},properties=new{pixelSize=width},fields="pixelSize"}});
       }
    }else{
       var response=await Call("?ranges="+ArchiveRange("A1:AO1")+"&fields=sheets(data(rowData(values(formattedValue,note))))");
       var cells=response["sheets"]?[0]?["data"]?[0]?["rowData"]?.AsArray().FirstOrDefault()?["values"]?.AsArray();
       if(cells==null||cells.Count!=keys.Length||cells[0]["note"]?.ToString()!=ArchiveTag||!cells.Select(x=>x["formattedValue"]?.ToString()).SequenceEqual(keys))
          throw new Exception("Run history layout changed. Your local results are safe.");
       var data=(await Call("/values/"+ArchiveRange("A:C")))["values"].AsArray();
       last=data.Count;
       foreach(var row in data.Skip(1))if(row.AsArray().Count>=3&&row[0].ToString()==job.Code)existing.Add(row[2].ToString());
    }
    for(int i=0;i<Fields.Length;){
        int start=i;bool hide=!cfg.Has(Fields[i]);
        while(i<Fields.Length&&!cfg.Has(Fields[i])==hide)i++;
        requests.Add(new{updateDimensionProperties=new{range=new{sheetId=id,dimension="COLUMNS",startIndex=start+2,endIndex=i+2},properties=new{hiddenByUser=hide},fields="hiddenByUser"}});
    }
    var todo=job.Results.Where(d=>!existing.Contains(d.Val("ASIN"))).ToArray();
    if(found!=null&&last+todo.Length>(int)found["gridProperties"]["rowCount"])
        requests.Add(new{appendDimension=new{sheetId=id,dimension="ROWS",length=todo.Length+200}});
    string due=job.Due.AddHours(6).ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
    foreach(var row in todo){
       var values=new List<object>{Cell(job.Code,keys[0]),Cell(due,keys[1])};
       values.AddRange(Fields.Select(k=>Cell(cfg.Has(k)?row[k]:null,k,false,null,cfg.Market)));
       requests.Add(Update(id,++last,0,values.ToArray()));
       if(requests.Count>=100){await Call(":batchUpdate",new{requests});requests.Clear();}
    }
    if(requests.Count>0)await Call(":batchUpdate",new{requests});
    if(todo.Length==0)return;
    var check=(await Call("/values/"+ArchiveRange($"A{last-todo.Length+1}:C{last}")))["values"].AsArray();
    if(check.Count!=todo.Length||check.Where((r,i)=>r[0].ToString()!=job.Code||r[2].ToString()!=todo[i].Val("ASIN")).Any())throw new Exception("Run history verification failed.");
 }
}
