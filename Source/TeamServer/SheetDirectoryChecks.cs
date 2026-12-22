using System.Text.Json;
using System.Text.Json.Nodes;
namespace PDP;
static class SheetDirectoryChecks {
 static JsonNode N(object value)=>JsonSerializer.SerializeToNode(value);
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 public static void Run(string folder){
    JsonArray values=null;
    string rev="";
    int tab=0;
    JsonNode Call(string suffix,object data){
       if(suffix.StartsWith("?fields="))return N(new{sheets=tab==0?Array.Empty<object>():new object[]{new{properties=new{sheetId=tab,title="ZonHack Users"}}},namedRanges=rev==""?Array.Empty<object>():new object[]{new{name="zonhack_accounts",namedRangeId=rev}}});
       if(suffix.StartsWith("/values/"))return new JsonObject{["values"]=values.DeepClone()};
       var req=N(data)["requests"].AsArray();
       foreach(var op in req)if(op["updateNamedRange"]!=null&&op["updateNamedRange"]["namedRange"]["namedRangeId"].ToString()!=rev)throw new Exception("Concurrent account change");
       foreach(var op in req){
          if(op["addSheet"]!=null)tab=(int)op["addSheet"]["properties"]["sheetId"];
          if(op["addNamedRange"]!=null)rev=op["addNamedRange"]["namedRange"]["namedRangeId"].ToString();
          if(op["updateCells"]!=null)values=new JsonArray(op["updateCells"]["rows"].AsArray().Select(r=>N(r["values"].AsArray().Select(c=>c["userEnteredValue"]["stringValue"].ToString()).ToArray())).ToArray());
       }
       return new JsonObject();
    }
    var directory=new SheetDirectory(new string('S',35),"unused"){Fake=Call};
    directory.Initialize();
    var auth=new Authority(Path.Combine(folder,"sheet-users.db"),directory);
    auth.FirstAdmin("owner","Test-only-42a");
    var owner=auth.Handle(new("login","owner","Test-only-42a"),"");
    auth.Handle(new("create","reader","Test-only-42a"),owner.Token);
    Check(values.Count==3&&values[2][0].ToString()=="reader","Users not written to Sheet");
    Check(!values.ToJsonString().Contains("Test-only-42a")&&Convert.FromBase64String(values[1][4].ToString()).Length==32,"Plaintext password in directory");
    var other=new Authority(Path.Combine(folder,"sheet-second.db"),new SheetDirectory(new string('S',35),"unused"){Fake=Call});
    var user=other.Handle(new("login","reader","Test-only-42a"),"");
    Check(user.Actor.Name=="reader"&&!user.Actor.Admin,"New server did not read Sheet accounts");
    bool Deny(Action action){try{action();return false;}catch(Denied){return true;}}
    Check(Deny(()=>other.Handle(new("create","extra","Test-only-42a"),user.Token)),"User reached admin directory");
    auth.Handle(new("disable","reader"),owner.Token);
    Check(Deny(()=>other.Handle(new("me"),user.Token)),"Sheet account revocation not enforced");
    auth.Handle(new("enable","reader"),owner.Token);
    auth.Handle(new("reset","reader","Another-test-42a"),owner.Token);
    Check(Deny(()=>other.Handle(new("login","reader","Test-only-42a"),"")),"Old password still valid");
    other.Handle(new("login","reader","Another-test-42a"),"");
    directory.Fake=(_,_)=>throw new Exception("Google unavailable");
    bool closed=false;try{auth.Handle(new("me"),owner.Token);}catch{closed=true;}
    Check(closed,"Directory failure used stale accounts");
    directory.Fake=Call;
    auth.Handle(new("me"),owner.Token);
    File.WriteAllText(Path.Combine(folder,"sheet-checks.txt"),"Google Sheet account creation, login from a new server, role enforcement, reset, revocation and offline failure checks OK");
 }
}
