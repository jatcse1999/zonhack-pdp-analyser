using PDP;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
bool test=args.SequenceEqual(new[]{"--diagnose"});
string folder=test?Path.Combine(AppContext.BaseDirectory,"test-files",Guid.NewGuid().ToString("N")):Environment.GetEnvironmentVariable("ZH_AUTH_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZonHack Team Server");
Directory.CreateDirectory(folder);
string workbook=test?null:Environment.GetEnvironmentVariable("ZH_AUTH_SHEET");
SheetDirectory shared=null;
if(!string.IsNullOrWhiteSpace(workbook)){
    string key=Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
    if(string.IsNullOrWhiteSpace(key))throw new Exception("Set GOOGLE_APPLICATION_CREDENTIALS to a server-only service account key.");
    shared=new SheetDirectory(workbook,key);
    if(args.SequenceEqual(new[]{"init"}))shared.Initialize();
}
var auth=new Authority(Path.Combine(folder,"people.db"),shared);
if(test)auth.FirstAdmin("owner","Test-only-42a");
if(args.SequenceEqual(new[]{"init"})){
   if(!auth.Empty){Console.WriteLine("Already initialized.");return;}
   Console.Write("First admin username: ");string user=Console.ReadLine()?.Trim();
   string Password(){
      var password=new System.Text.StringBuilder();
      while(true){
         var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter)break;
         if(key.Key==ConsoleKey.Backspace){if(password.Length>0)password.Length--;continue;}
         if(!char.IsControl(key.KeyChar))password.Append(key.KeyChar);
      }
      Console.WriteLine();return password.ToString();
   }
   Console.Write("Password (12+ characters): ");var pass=Password();
   Console.Write("Repeat password: ");if(pass!=Password()){Console.WriteLine("Passwords differ.");return;}
   auth.FirstAdmin(user,pass);Console.WriteLine("Team administrator created.");return;
}
if(auth.Empty)throw new Exception("Run TeamServer init locally before serving requests.");
var builder=WebApplication.CreateBuilder(test?[]:args);
builder.WebHost.UseUrls(test?"http://127.0.0.1:0":"http://127.0.0.1:47831");
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=8192);
builder.Services.AddRateLimiter(o=>{
   o.RejectionStatusCode=429;
   o.AddFixedWindowLimiter("api",p=>{p.Window=TimeSpan.FromMinutes(1);p.PermitLimit=300;p.QueueLimit=0;});

});
var app=builder.Build();
app.UseRateLimiter();
app.MapPost("/v1/accounts",(Command request,HttpContext context)=>{
    context.Response.Headers.CacheControl="no-store";
    var h=context.Request.Headers.Authorization.ToString();
    try{return Results.Json(auth.Handle(request,h.StartsWith("Bearer ",StringComparison.Ordinal)?h[7..]:""));}
    catch(Denied ex){return Results.Text(ex.Message,statusCode:403);}
}).RequireRateLimiting("api");
if(test){
   try{
      SheetDirectoryChecks.Run(folder);
      await app.StartAsync();
      var addresses=app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>();
      using var client=new HttpClient{BaseAddress=new Uri(addresses.Addresses.Single())};
      async Task<Reply> Call(Command cmd,string token=""){
         using var msg=new HttpRequestMessage(HttpMethod.Post,"v1/accounts"){Content=System.Net.Http.Json.JsonContent.Create(cmd)};
         if(token!="")msg.Headers.Authorization=new("Bearer",token);
         using var r=await client.SendAsync(msg);r.EnsureSuccessStatusCode();
         return await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<Reply>(r.Content);
      }
      var owner=await Call(new("login","owner","Test-only-42a"));
      await Call(new("create","reader","Test-only-42a"),owner.Token);
      var reader=await Call(new("login","reader","Test-only-42a"));
      using var bad=new HttpRequestMessage(HttpMethod.Post,"v1/accounts"){Content=System.Net.Http.Json.JsonContent.Create(new Command("list"))};
      bad.Headers.Authorization=new("Bearer",reader.Token);
      using var denied=await client.SendAsync(bad);
      if((int)denied.StatusCode!=403)throw new Exception("User reached admin endpoint.");
      await Call(new("disable","reader"),owner.Token);
      using var again=new HttpRequestMessage(HttpMethod.Post,"v1/accounts"){Content=System.Net.Http.Json.JsonContent.Create(new Command("me"))};
      again.Headers.Authorization=new("Bearer",reader.Token);
      using var revoked=await client.SendAsync(again);
      if((int)revoked.StatusCode!=403)throw new Exception("Disabled account still authenticated.");
      File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"diagnostic.txt"),"Team API login, server-side user restrictions and immediate account revocation OK");
   }catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"diagnostic.txt"),ex.ToString());Environment.ExitCode=1;}
   finally{await app.StopAsync();await app.DisposeAsync();}
}else app.Run();
