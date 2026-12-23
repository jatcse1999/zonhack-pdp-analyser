using System.Net.Http.Json;
namespace PDP;

sealed class Session {
 public Member Actor{get;private set;}
 public bool Admin=>Actor?.Admin==true;
 public bool Remembered{get;private set;}
 string Stored=>Path.Combine(Home,"session.bin");
 string Scope=>endpoint?.AbsoluteUri??"local";
 public bool Remote=>endpoint!=null;
 public string Source=>Remote?endpoint.Host:"Local accounts";
 static readonly Dictionary<string,Authority> localStores=new(StringComparer.OrdinalIgnoreCase);
 public bool Setup=>!Remote&&local.Empty;
 public bool Allowed(string id)=>Actor!=null&&(Admin||id is "account" or "sync" or "run" or "again" or "retry" or "details" or "csv" or "reports" or "logs" or "sheet" or "theme" or "all" or "tab0" or "tab1" or "tab2" or "tab3" or "pause" or "resume" or "cancel" or "ask" or "messages" or "more" or "deliver");
 string ticket="";
 readonly Authority local;
 readonly Uri endpoint;
 static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=131072};
 public Session(string root){
    var marker=Path.Combine(root,"account-mode.txt");
    string preset=Path.Combine(AppContext.BaseDirectory,"team-server.txt");
    string address=File.Exists(marker)?File.ReadAllText(marker).Trim():!Program.Test&&File.Exists(preset)?File.ReadAllText(preset).Trim():"local";
    if(address=="local"){lock(localStores){string path=Path.Combine(Path.GetFullPath(root),"people.db");if(!localStores.TryGetValue(path,out var auth))localStores[path]=auth=new Authority(path);local=auth;}}
    else {
       if(!Uri.TryCreate(address,UriKind.Absolute,out var url)||url.UserInfo!=""||url.Query!=""||url.Fragment!=""||url.AbsolutePath!="/"||url.Scheme!="https"&&!(url.Scheme=="http"&&url.Host=="127.0.0.1"))
          throw new Exception("Use an HTTPS team server origin or http://127.0.0.1:47831 on the host.");
       endpoint=new Uri(url,"v1/accounts");
    }
    if(!File.Exists(marker))Atomic(marker,address);
 }
 public static void SaveAddress(string address){
    if(!Uri.TryCreate(address.Trim(),UriKind.Absolute,out var url)||url.UserInfo!=""||url.Query!=""||url.Fragment!=""||url.AbsolutePath!="/"||url.Scheme!="https"&&!(url.Scheme=="http"&&url.Host=="127.0.0.1"))throw new Exception("Enter an HTTPS team server address.");
    Atomic(Path.Combine(Home,"account-mode.txt"),url.AbsoluteUri);
 }
 async Task<Reply> Send(Command request,string token){
    if(!Remote)return await Task.Run(()=>local.Handle(request,token));
    using var msg=new HttpRequestMessage(HttpMethod.Post,endpoint){Content=JsonContent.Create(request)};
    if(token!="")msg.Headers.Authorization=new("Bearer",token);
    using var response=await client.SendAsync(msg);
    if((int)response.StatusCode==403)throw new Denied(Sh(await response.Content.ReadAsStringAsync(),150));
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<Reply>()??throw new Exception("Invalid account response.");
 }
 public async Task Login(string name,string pass,bool first,bool remember=false){
    name=name.Trim();
    if(first){
       if(Remote)throw new Denied("Team enrollment requires an administrator.");
       await Task.Run(()=>local.FirstAdmin(name,pass));
    }
    var reply=await Send(new("login",name,pass,Remember:remember),"");
    if(reply.Actor?.Enabled!=true||string.IsNullOrWhiteSpace(reply.Token))throw new Denied("Sign-in failed.");
    ticket=reply.Token;Actor=reply.Actor;Remembered=remember;
    if(remember){
       var bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]{Scope,ticket}));
       File.WriteAllBytes(Stored,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
    }else if(File.Exists(Stored))File.Delete(Stored);
 }
 public async Task<bool> Restore(){
    if(!File.Exists(Stored))return false;
    try{
       var data=JsonSerializer.Deserialize<string[]>(ProtectedData.Unprotect(File.ReadAllBytes(Stored),null,DataProtectionScope.CurrentUser));
       if(data.Length!=2||data[0]!=Scope)return false;
       var reply=await Send(new("me"),data[1]);
       if(reply.Actor?.Enabled!=true)return false;
       Actor=reply.Actor;ticket=data[1];Remembered=true;return true;
    }catch(Denied){File.Delete(Stored);return false;}
    catch(HttpRequestException){return false;}
    catch(TaskCanceledException){return false;}
    catch(CryptographicException){File.Delete(Stored);return false;}
    catch(JsonException){File.Delete(Stored);return false;}
 }
 public async Task<Reply> Call(Command command){
    if(Actor==null)throw new Denied("Sign in again.");
    var snapshot=ticket;
    var r=await Send(command,snapshot);
    if(ticket!=snapshot||r.Actor!=Actor)throw new Denied("Sign in again.");
    return r;
 }
 public async Task Logout(){
    string old=ticket;Actor=null;ticket="";Remembered=false;if(File.Exists(Stored))File.Delete(Stored);
    if(old.Length!=0)try{await Send(new("logout"),old);}catch{}
 }
 public static async Task Exercise(){
    var s=new Session(Home);
    const string pass="Test-only-42a";
    async Task<bool> Blocked(Func<Task> f){try{await f();return false;}catch(Denied){return true;}}
    await s.Login("owner",pass,true);
    Diagnostics.Check(await Blocked(()=>s.Login("other",pass,true)),"First administrator created only once");
    await s.Call(new("create","reader",pass));
    await s.Call(new("create","manager",pass,true));
    var t=new Session(Home);
    Diagnostics.Check(await Blocked(()=>t.Login("reader","wrong",false)),"Reject wrong password");
    await t.Login("reader",pass,false);
    Diagnostics.Check(!t.Admin&&t.Allowed("account")&&t.Allowed("run")&&!t.Allowed("edit")&&!t.Allowed("pc")&&t.Allowed("messages")&&!t.Allowed("delete")&&await Blocked(()=>t.Call(new("create","another",pass,true))),"User can run and update but cannot administer");
    Diagnostics.Check(await Blocked(()=>s.Call(new("disable","OWNER"))),"Current admin protected");
    await s.Call(new("disable","reader"));
    Diagnostics.Check(await Blocked(()=>t.Call(new("me"))),"Existing session revoked when user disabled");
    await t.Logout();Diagnostics.Check(await Blocked(()=>t.Login("reader",pass,false)),"Disabled user blocked");
    await s.Call(new("enable","reader"));await s.Call(new("reset","reader",pass+"!"));
    Diagnostics.Check(await Blocked(()=>t.Login("reader",pass,false)),"Old password rejected after reset");
    await s.Call(new("role","reader","",true));await t.Login("reader",pass+"!",false);
    Diagnostics.Check(t.Admin,"Role change applied on next login");
    await t.Logout();
    await s.Call(new("role","reader","",false));
    await t.Login("reader",pass+"!",false,true);
    var resume=new Session(Home);Diagnostics.Check(await resume.Restore()&&!resume.Admin,"Remembered user restored without password");
    await t.Logout();Diagnostics.Check(!await resume.Restore(),"Sign out removes remembered login");
    using var form=new AccountPanel(s){Opacity=0,ShowInTaskbar=false};
    form.Show();await form.LoadUsers();Program.Capture(form,"accounts");
    form.Controls.OfType<TabControl>().Single().SelectedIndex=2;Program.Capture(form,"updates");form.Close();
    using var login=new SignIn(s){Opacity=0,ShowInTaskbar=false};
    login.Show();Program.Capture(login,"signin");login.Close();
    await t.Login("reader",pass+"!",false);
    string roleHome=Path.Combine(Home,"role-check");Directory.CreateDirectory(roleHome);
    using(var vault=new Vault(roleHome)){
       var project=new Project{Name="Sample project",Items=["B000000001"]};project.Own(vault.Pc.Id);vault.Pc.For(project).Trust(project);vault.Save(project);
       using var ui=new Dashboard(vault,false,t){Opacity=0,ShowInTaskbar=false};ui.Show();ui.Demo(0);
       IEnumerable<Control> All(Control parent)=>parent.Controls.Cast<Control>().SelectMany(c=>new[]{c}.Concat(All(c)));
       var controls=All(ui).OfType<Button>().ToArray();
       Diagnostics.Check(!controls.Single(b=>b.Text=="New project").Enabled&&!controls.Single(b=>b.Text=="Drive & PC").Enabled&&controls.Single(b=>b.Text=="Run now").Enabled&&controls.Single(b=>b.Text=="Messages").Enabled&&!controls.Single(b=>b.Text=="Delete").Enabled,"User dashboard blocks settings while allowing runs");
       Program.Capture(ui,"user");ui.Close();
    }
    await t.Logout();
    var first=new Session(roleHome);
    using(var initial=new SignIn(first){Opacity=0,ShowInTaskbar=false}){initial.Show();Program.Capture(initial,"setup");initial.Close();}
    await s.Logout();
 }
}
