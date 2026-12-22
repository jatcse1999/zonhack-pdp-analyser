using Microsoft.Data.Sqlite;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace PDP;

// Only the account service can access this private workbook.
public sealed class SheetDirectory:IUserDirectory {
 const string Tab="ZonHack Users",Guard="zonhack_accounts";
 static readonly string[] Header=["Username","Role","Status","Salt","Verifier"];
 readonly string sheet,keyfile;
 readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(18)};
 string bearer="",revision="";
 int tab;
 DateTime expiry;
 internal Func<string,object,JsonNode> Fake;
 public SheetDirectory(string spreadsheet,string key){
    if(!System.Text.RegularExpressions.Regex.IsMatch(spreadsheet??"",@"\A[A-Za-z0-9_-]{20,100}\z"))throw new Exception("ZH_AUTH_SHEET must be a spreadsheet ID.");
    sheet=spreadsheet;keyfile=key;
 }
 static JsonNode N(object value)=>JsonSerializer.SerializeToNode(value);
 static string B64(byte[] data)=>Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');
 string Token(){
    if(expiry>DateTime.UtcNow)return bearer;
    var key=JsonNode.Parse(File.ReadAllText(keyfile));
    if(key?["type"]?.ToString()!="service_account")throw new Exception("Use a server-only Google service account.");
    long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    string head=B64(JsonSerializer.SerializeToUtf8Bytes(new{alg="RS256",typ="JWT"}));
    string body=B64(JsonSerializer.SerializeToUtf8Bytes(new{iss=key["client_email"].ToString(),scope="https://www.googleapis.com/auth/spreadsheets",aud="https://oauth2.googleapis.com/token",iat=now,exp=now+3500}));
    using var rsa=RSA.Create();rsa.ImportFromPem(key["private_key"].ToString());
    string input=head+"."+body;
    string jwt=input+"."+B64(rsa.SignData(Encoding.ASCII.GetBytes(input),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
    using var response=client.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(new Dictionary<string,string>{{"grant_type","urn:ietf:params:oauth:grant-type:jwt-bearer"},{"assertion",jwt}})).GetAwaiter().GetResult();
    if(!response.IsSuccessStatusCode)throw new Exception("Google service account authentication failed.");
    bearer=JsonNode.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult())["access_token"].ToString();expiry=DateTime.UtcNow.AddMinutes(45);return bearer;
 }
 JsonNode Call(string suffix,object body=null){
    if(Fake!=null)return Fake(suffix,body);
    using var request=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,"https://sheets.googleapis.com/v4/spreadsheets/"+sheet+suffix);
    request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",Token());
    if(body!=null)request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
    using var response=client.SendAsync(request).GetAwaiter().GetResult();
    if(!response.IsSuccessStatusCode)throw new Exception("Admin database is unavailable (Google HTTP "+(int)response.StatusCode+").");
    return JsonNode.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult())??new JsonObject();
 }
 static object Row(params string[] fields)=>new{values=fields.Select(s=>new{userEnteredValue=new{stringValue=s}}).ToArray()};
 JsonNode Metadata()=>Call("?fields=sheets(properties(sheetId,title)),namedRanges(namedRangeId,name)");
 void Identify(JsonNode meta){
    var match=meta["sheets"]?.AsArray().FirstOrDefault(x=>x["properties"]["title"]?.ToString()==Tab);
    var mark=meta["namedRanges"]?.AsArray().SingleOrDefault(x=>x["name"]?.ToString()==Guard);
    if(match==null||mark==null)throw new Exception("Initialize the dedicated admin spreadsheet on the account server.");
    tab=(int)match["properties"]["sheetId"];revision=mark["namedRangeId"].ToString();
 }
 public void Initialize(){
    var meta=Metadata();
    if(meta["sheets"]?.AsArray().Any(x=>x["properties"]["title"]?.ToString()==Tab)==true){Identify(meta);return;}
    int id=Random.Shared.Next(10000,2000000000);string rev="za"+Guid.NewGuid().ToString("N");
    Call(":batchUpdate",new{requests=new object[]{
       new{addSheet=new{properties=new{sheetId=id,title=Tab,gridProperties=new{rowCount=1002,columnCount=5,frozenRowCount=1}}}},
       new{updateCells=new{start=new{sheetId=id,rowIndex=0,columnIndex=0},rows=new[]{Row(Header)},fields="userEnteredValue"}},
       new{repeatCell=new{range=new{sheetId=id,startRowIndex=0,endRowIndex=1},cell=new{userEnteredFormat=new{backgroundColor=new{red=0.0,green=.46,blue=.41},textFormat=new{bold=true,foregroundColor=new{red=1,green=1,blue=1}}}},fields="userEnteredFormat"}},
       new{updateDimensionProperties=new{range=new{sheetId=id,dimension="COLUMNS",startIndex=3,endIndex=5},properties=new{hiddenByUser=true},fields="hiddenByUser"}},
       new{addNamedRange=new{namedRange=new{namedRangeId=rev,name=Guard,range=new{sheetId=id,startRowIndex=0,endRowIndex=1,startColumnIndex=0,endColumnIndex=1}}}}
    }});
    tab=id;revision=rev;
 }
 static SqliteCommand Command(SqliteConnection db,string text,params object[] args){
    var cmd=db.CreateCommand();cmd.CommandText=text;
    for(int i=0;i<args.Length;i++)cmd.Parameters.AddWithValue("$p"+i,args[i]);return cmd;
 }
 public void Refresh(SqliteConnection db){
    Identify(Metadata());
    var data=Call("/values/"+Uri.EscapeDataString("'"+Tab+"'!A1:E1002"))["values"]?.AsArray()??throw new Exception("Missing admin table.");
    if(data.Count==0||!data[0].AsArray().Select(x=>x.ToString()).SequenceEqual(Header)||data.Count>1001)throw new Exception("Invalid admin table.");
    var users=new Dictionary<string,(string name,bool admin,bool enabled,byte[] salt,byte[] hash)>(StringComparer.OrdinalIgnoreCase);
    foreach(var row in data.Skip(1)){
       if(row==null||row.AsArray().All(x=>string.IsNullOrEmpty(x?.ToString())))continue;
       var cells=row.AsArray().Select(x=>x?.ToString()??"").ToArray();
       if(cells.Length!=5||!System.Text.RegularExpressions.Regex.IsMatch(cells[0],@"\A[a-zA-Z0-9][a-zA-Z0-9._@-]{2,79}\z")||cells[1] is not ("Admin" or "User")||cells[2] is not ("Active" or "Disabled"))throw new Exception("Invalid admin account row.");
       var salt=Convert.FromBase64String(cells[3]);var hash=Convert.FromBase64String(cells[4]);
       if(salt.Length!=16||hash.Length!=32||!users.TryAdd(cells[0],(cells[0],cells[1]=="Admin",cells[2]=="Active",salt,hash)))throw new Exception("Invalid or duplicate account row.");
    }
    if(users.Count>0&&!users.Values.Any(u=>u.admin&&u.enabled))throw new Exception("The account directory needs an active administrator.");
    var revoke=new List<string>();
    using(var list=Command(db,"SELECT * FROM users"))
    using(var reader=list.ExecuteReader()){
       while(reader.Read()){
          string name=reader.GetString(0);
          if(!users.TryGetValue(name,out var user)||reader.GetBoolean(1)!=user.admin||reader.GetBoolean(2)!=user.enabled||!((byte[])reader[3]).SequenceEqual(user.salt)||!((byte[])reader[4]).SequenceEqual(user.hash))revoke.Add(name);
       }
    }
    using var tx=db.BeginTransaction();
    using(var clear=Command(db,"DELETE FROM users")){clear.Transaction=tx;clear.ExecuteNonQuery();}
    foreach(var user in users.Values){
       using var insert=Command(db,"INSERT INTO users VALUES($p0,$p1,$p2,$p3,$p4)",user.name,user.admin,user.enabled,user.salt,user.hash);insert.Transaction=tx;insert.ExecuteNonQuery();
    }
    foreach(var name in revoke){using var drop=Command(db,"DELETE FROM sessions WHERE name=$p0 COLLATE NOCASE",name);drop.Transaction=tx;drop.ExecuteNonQuery();}
    tx.Commit();
 }
 public void Persist(SqliteConnection db){
    if(revision=="")throw new Exception("Refresh the account directory before saving.");
    var rows=new List<object>{Row(Header)};
    using(var list=Command(db,"SELECT * FROM users ORDER BY name"))
    using(var r=list.ExecuteReader())while(r.Read())rows.Add(Row(r.GetString(0),r.GetBoolean(1)?"Admin":"User",r.GetBoolean(2)?"Active":"Disabled",Convert.ToBase64String((byte[])r[3]),Convert.ToBase64String((byte[])r[4])));
    if(rows.Count>1001)throw new Exception("The admin table supports up to 1000 accounts.");
    string next="za"+Guid.NewGuid().ToString("N");
    Call(":batchUpdate",new{requests=new object[]{
       new{updateNamedRange=new{namedRange=new{namedRangeId=revision,name="claimed_"+next},fields="name"}},
       new{deleteNamedRange=new{namedRangeId=revision}},
       new{addNamedRange=new{namedRange=new{namedRangeId=next,name=Guard,range=new{sheetId=tab,startRowIndex=0,endRowIndex=1,startColumnIndex=0,endColumnIndex=1}}}},
       new{updateCells=new{range=new{sheetId=tab,startRowIndex=0,endRowIndex=1002,startColumnIndex=0,endColumnIndex=5},rows,fields="userEnteredValue"}}
    }});
    revision=next;
 }
}
