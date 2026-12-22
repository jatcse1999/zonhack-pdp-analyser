using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace PDP;
public sealed record Member(string Name,bool Admin,bool Enabled);
public sealed record Command(string Action,string Name="",string Password="",bool Admin=false,bool Remember=false);
public sealed record Reply(Member Actor,string Token="",Member[] Members=null);
public sealed class Denied(string reason):Exception(reason);
public interface IUserDirectory {
 void Refresh(SqliteConnection database);
 void Persist(SqliteConnection database);
}
public sealed class Authority {
 readonly string dbPath;
 readonly IUserDirectory directory;
 readonly object gate=new();

 readonly Dictionary<string,(int count,DateTime until)> failures=new();
 SqliteConnection Open(){
    var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=dbPath,Pooling=false}.ToString());
    db.Open();return db;
 }
 static SqliteCommand Query(SqliteConnection db,string sql,params object[] args){
    var c=db.CreateCommand();c.CommandText=sql;
    for(int i=0;i<args.Length;i++)c.Parameters.AddWithValue("$p"+i,args[i]);
    return c;
 }
 public Authority(string path,IUserDirectory shared=null){
    directory=shared;
    dbPath=path;
    using var db=Open();using var cmd=Query(db,"CREATE TABLE IF NOT EXISTS users (name TEXT PRIMARY KEY COLLATE NOCASE,admin INTEGER NOT NULL,enabled INTEGER NOT NULL,salt BLOB NOT NULL,verifier BLOB NOT NULL); CREATE TABLE IF NOT EXISTS sessions (token TEXT PRIMARY KEY,name TEXT NOT NULL,until INTEGER NOT NULL,days INTEGER NOT NULL)");cmd.ExecuteNonQuery();
 }
 public bool Empty {get{lock(gate){using var db=Open();directory?.Refresh(db);using var c=Query(db,"SELECT COUNT(*) FROM users");return (long)c.ExecuteScalar()==0;}}}
 static void Valid(string name){
    if(name==null||!Regex.IsMatch(name,@"\A[a-zA-Z0-9][a-zA-Z0-9._@-]{2,79}\z"))throw new Denied("Use 3–80 letters or digits. You can include . _ @ and -");
 }
 static byte[] Hash(string pass,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(pass,salt,600000,HashAlgorithmName.SHA256,32);
 static void Write(SqliteConnection db,string name,string pass,bool admin,bool create,SqliteTransaction tx=null){
    Valid(name);
    if(string.IsNullOrWhiteSpace(pass)||pass.Length is <12 or >256)throw new Denied("Use a password with 12–256 characters.");
    var salt=RandomNumberGenerator.GetBytes(16);
    using var cmd=Query(db,create?"INSERT OR IGNORE INTO users VALUES($p0,$p3,1,$p1,$p2)":"UPDATE users SET salt=$p1,verifier=$p2 WHERE name=$p0",name,salt,Hash(pass,salt),admin);
    cmd.Transaction=tx;
    if(cmd.ExecuteNonQuery()!=1)throw new Denied(create?"That username already exists.":"Unknown user.");
 }
 public void FirstAdmin(string name,string password){
    lock(gate){
       using var db=Open();directory?.Refresh(db);using var tx=db.BeginTransaction();
       using var c=Query(db,"SELECT COUNT(*) FROM users");c.Transaction=tx;
       if((long)c.ExecuteScalar()!=0)throw new Denied("An administrator already exists.");
       Write(db,name,password,true,true,tx);tx.Commit();directory?.Persist(db);
    }
 }
 static Member Read(SqliteDataReader row)=>new(row.GetString(0),row.GetBoolean(1),row.GetBoolean(2));
 public Reply Handle(Command req,string token){
    lock(gate){
       var now=DateTime.UtcNow;

       using var db=Open();
       directory?.Refresh(db);
       if(req.Action=="login"){
          Valid(req.Name);string slug=req.Name.ToLowerInvariant();
          if(req.Password==null||req.Password.Length>256)throw new Denied("Invalid credentials.");
          foreach(var k in failures.Where(f=>f.Value.until<=now).Select(x=>x.Key).ToArray())failures.Remove(k);
          if(failures.TryGetValue(slug,out var rate)&&rate.count>=5)throw new Denied("Too many attempts. Try again in a minute.");
          using var cmd=Query(db,"SELECT * FROM users WHERE name=$p0",req.Name);
          using var row=cmd.ExecuteReader();bool found=row.Read();
          var proof=Hash(req.Password,found?(byte[])row[3]:new byte[16]);
          if(!found||!CryptographicOperations.FixedTimeEquals(proof,(byte[])row[4])||!row.GetBoolean(2)){
             failures[slug]=(rate.count+1,now.AddMinutes(1));throw new Denied("Check your username and password or contact the admin.");
          }
          failures.Remove(slug);var user=Read(row);
          var ticket=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
          int days=req.Remember?30:1;
          using var insert=Query(db,"INSERT INTO sessions VALUES($p0,$p1,$p2,$p3)",Digest(ticket),user.Name,new DateTimeOffset(now.AddDays(days)).ToUnixTimeSeconds(),days);
          insert.ExecuteNonQuery();return new(user,ticket);
       }
       if(string.IsNullOrEmpty(token)||token.Length!=64)throw new Denied("Sign in again.");
       string hash=Digest(token);
       using(var sweep=Query(db,"DELETE FROM sessions WHERE until<$p0",DateTimeOffset.UtcNow.ToUnixTimeSeconds()))sweep.ExecuteNonQuery();
       Member actor;int life;
       using(var current=Query(db,"SELECT u.name,u.admin,u.enabled,s.days FROM sessions s JOIN users u ON u.name=s.name WHERE s.token=$p0",hash))
       using(var row=current.ExecuteReader()){
          if(!row.Read()||!row.GetBoolean(2))throw new Denied("Sign in again.");
          actor=Read(row);life=row.GetInt32(3);
       }
       using(var touch=Query(db,"UPDATE sessions SET until=$p1 WHERE token=$p0",hash,new DateTimeOffset(now.AddDays(life)).ToUnixTimeSeconds()))touch.ExecuteNonQuery();
       if(req.Action=="me")return new(actor);
       if(req.Action=="logout"){using var remove=Query(db,"DELETE FROM sessions WHERE token=$p0",hash);remove.ExecuteNonQuery();return new(actor);}
       if(req.Action=="password"){
          Write(db,actor.Name,req.Password,false,false);Expire(db,actor.Name,hash);directory?.Persist(db);return new(actor);
       }
       if(!actor.Admin)throw new Denied("Administrator access required.");
       switch(req.Action){
          case "create":Write(db,req.Name,req.Password,req.Admin,true);break;
          case "list":break;
          case "reset":case "enable":case "disable":case "role":
             Valid(req.Name);
             if(string.Equals(actor.Name,req.Name,StringComparison.OrdinalIgnoreCase))throw new Denied("You cannot change your own role or status. Use My password to change your password.");
             if(req.Action=="reset")Write(db,req.Name,req.Password,false,false);
             else{
                using var update=Query(db,req.Action=="role"?"UPDATE users SET admin=$p1 WHERE name=$p0":"UPDATE users SET enabled=$p1 WHERE name=$p0",req.Name,req.Action=="role"?req.Admin:req.Action=="enable");
                if(update.ExecuteNonQuery()!=1)throw new Denied("Unknown user.");
             }
             Expire(db,req.Name,"");break;
          default:throw new Denied("Unknown request.");
       }
       if(req.Action!="list")directory?.Persist(db);
       using var list=Query(db,"SELECT name,admin,enabled FROM users ORDER BY name");
       using var rows=list.ExecuteReader();var members=new List<Member>();while(rows.Read())members.Add(Read(rows));
       return new(actor,"",members.ToArray());
    }
 }
 static string Digest(string token)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
 static void Expire(SqliteConnection db,string name,string keep){
    using var remove=Query(db,"DELETE FROM sessions WHERE name=$p0 COLLATE NOCASE AND token<>$p1",name,keep);remove.ExecuteNonQuery();
 }
}
