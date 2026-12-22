namespace PDP;
static class SkuInput {
 public static (List<string> ids,Dictionary<string,string> skus,int duplicates,List<string> bad) Read(string text){
    var ids=new List<string>();var map=new Dictionary<string,string>();var bad=new List<string>();int duplicate=0;int ac=0,sc=1;bool header=false;
    foreach(var raw in text.Replace("\r","").Split('\n')){
       var line=raw.Trim();if(line=="")continue;
       string[] cells;
       if(line.Contains('\t'))cells=line.Split('\t');
       else if(line.Contains(',')){
          try{using var csv=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(line));csv.SetDelimiters(",");cells=csv.ReadFields();}catch(Microsoft.VisualBasic.FileIO.MalformedLineException){bad.Add("Invalid CSV row");continue;}
       }else{
          var parts=new Regex(@"\s+").Split(line,2);
          cells=parts.Length==2&&Parse(parts[0]).ids.Count==1&&Parse(parts[1]).ids.Count==0?parts:[line];
       }
       int hi=Array.FindIndex(cells,c=>Normalize(c) is "asin" or "child asin");
       if(hi>=0){ac=hi;sc=Array.FindIndex(cells,c=>Normalize(c) is "sku" or "seller sku" or "merchant sku");header=true;continue;}
       if(cells.Length==1&&!header){
          var parsed=Parse(cells[0]);bad.AddRange(parsed.bad);
          foreach(var a in parsed.ids){if(!ids.Contains(a))ids.Add(a);else duplicate++;}duplicate+=parsed.duplicates;continue;
       }
       if(cells.Length<=ac){bad.Add("Missing ASIN");continue;}
       var result=Parse(cells[ac]);if(result.bad.Count>0||result.ids.Count!=1){bad.Add(Sh(cells[ac],32));continue;}
       string asin=result.ids[0],sku=sc>=0&&cells.Length>sc?cells[sc].Trim():"";
       if(sku.Length>128){bad.Add("SKU over 128 characters");continue;}
       if(map.TryGetValue(asin,out var old)&&sku!=""&&old!=""&&old!=sku){bad.Add("Different SKUs for "+asin);continue;}
       if(ids.Contains(asin))duplicate++;else ids.Add(asin);
       if(sku!="")map[asin]=sku;
    }
    return(ids,map,duplicate,bad);
 }
 public static string Format(Project p)=>string.Join("\r\n",p.Items.Select(a=>a+(p.C.Skus.TryGetValue(a,out var sku)&&sku!=""?"\t"+sku:"")));
 public static string ImportFile(string path)=>File.ReadAllText(path);
 public static void Test(){
    var data=Read("SKU,ASIN\n00123,B000000001\nBlue pack,B000000002");
    Diagnostics.Check(data.ids.Count==2&&data.skus["B000000001"]=="00123"&&data.skus["B000000002"]=="Blue pack","SKU CSV headers and leading zeros");
    Diagnostics.Check(Read("B000000001\tAAA\nB000000001\tBBB").bad.Count==1,"Conflicting SKU is rejected");
    Diagnostics.Check(Read("B000000001 B000000002").ids.Count==2,"ASIN-only lists remain compatible");
    var cfg=new Config();cfg.Skus["B000000001"]="00123";var copy=cfg.Clone();cfg.Skus["B000000001"]="changed";
    Diagnostics.Check(Record("B000000001",copy).Val("SKU")=="00123","Run snapshot retains original SKU");
 }
}
