namespace PDP;
sealed record ReleaseInfo(string version,string digest,string signature);
static class Updates {
 public static string Repo {
    get{
       string setting=Path.Combine(Home,"updates-repo.txt"),preset=Path.Combine(AppContext.BaseDirectory,"updates-repo.txt");
       return File.Exists(setting)?File.ReadAllText(setting).Trim():File.Exists(preset)?File.ReadAllText(preset).Trim():Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a=>a.Key=="UpdateRepository")?.Value??"";
    }
 }
 public static void SetRepo(string value){
    value=Regex.Replace(value.Trim().TrimEnd('/'),@"^https://github\.com/","",RegexOptions.IgnoreCase);
    ValidateRepo(value);Atomic(Path.Combine(Home,"updates-repo.txt"),value);
 }
 static void ValidateRepo(string value){
    if(!Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}\z"))throw new Exception("Add the GitHub repository as owner/repository.");
 }
 const string PublicKey="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE6LNbgpdLj/B+aK82a9XHauoFv2jF2ge2rGaAMrNYIA/6NXo4yb5NCcGe9ut86n1oP9Mu2GYeFEbq5eK4X+MpgQ==";
 public const string FileName="ZonHack-PDP.exe";
 public static Version Current=>Assembly.GetExecutingAssembly().GetName().Version;
 public static string VersionText=>Current.ToString(3);
 static readonly HttpClient web=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(55)};
 static Updates(){web.DefaultRequestHeaders.UserAgent.ParseAdd("ZonHack-PDP/"+VersionText);}
 static string Stage=>Path.Combine(AppContext.BaseDirectory,".zonhack-update");
 static readonly HashSet<string> hosts=new(StringComparer.OrdinalIgnoreCase){"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"};
 static async Task<byte[]> Fetch(string path,int limit){
    string repo=Repo;ValidateRepo(repo);
    var url=new Uri("https://github.com/"+repo+"/releases/"+path);
    using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(65));
    for(int i=0;i<6;i++){
       if(url.Scheme!="https"||!url.IsDefaultPort||url.UserInfo!=""||!hosts.Contains(url.Host))throw new Exception("Unexpected download location.");
       using var resp=await web.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,stop.Token);
       if((int)resp.StatusCode is 301 or 302 or 303 or 307 or 308){
          url=new Uri(url,resp.Headers.Location??throw new Exception("Missing download link."));continue;
       }
       if((int)resp.StatusCode==404)throw new Exception("No public release found. Check the GitHub release and its two assets.");
       resp.EnsureSuccessStatusCode();
       if(resp.Content.Headers.ContentLength>limit)throw new Exception("Download is too large.");
       using var stream=await resp.Content.ReadAsStreamAsync(stop.Token);
       using var ms=new MemoryStream();byte[] buffer=new byte[65536];int read;
       while((read=await stream.ReadAsync(buffer,stop.Token))>0){
          if(ms.Length+read>limit)throw new Exception("Download is too large.");ms.Write(buffer,0,read);
       }
       return ms.ToArray();
    }
    throw new Exception("Too many redirects.");
 }
 internal static Version Verify(ReleaseInfo r,string pub=PublicKey){
    if(r==null||!Version.TryParse(r.version,out var version)||version.Build<0||version.Revision!=-1||version.ToString(3)!=r.version||!Regex.IsMatch(r.digest??"",@"\A[0-9A-F]{64}\z"))throw new Exception("Invalid release information.");
    using var key=ECDsa.Create();key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(pub),out _);
    if(!key.VerifyData(Encoding.UTF8.GetBytes($"ZonHack-PDP-x64\n{r.version}\n{r.digest}"),Convert.FromBase64String(r.signature),HashAlgorithmName.SHA256))throw new Exception("Publisher signature check failed.");
    return new Version(version.Major,version.Minor,version.Build,0);
 }
 internal static void Match(ReleaseInfo r,byte[] data){
    if(Convert.ToHexString(SHA256.HashData(data))!=r.digest)throw new Exception("File verification failed. The existing app is unchanged.");
 }
 public static async Task<ReleaseInfo> Check(){
    var r=JsonSerializer.Deserialize<ReleaseInfo>(await Fetch("latest/download/update.json",8192));
    return Verify(r)>Current?r:null;
 }
 public static async Task Download(ReleaseInfo release){
    var ver=Verify(release);if(ver<=Current)throw new Exception("Already up to date.");
    if(!Path.GetFileName(Environment.ProcessPath).Equals(FileName,StringComparison.OrdinalIgnoreCase))throw new Exception("Keep the file name ZonHack-PDP.exe to enable installation.");
    var bytes=await Fetch($"download/v{release.version}/{FileName}",64000000);Match(release,bytes);
    if((Directory.CreateDirectory(Stage).Attributes&FileAttributes.ReparsePoint)!=0)throw new Exception("Choose a local install folder.");
    string path=Path.Combine(Stage,FileName);
    Atomic(Path.Combine(Stage,"update.json"),JsonSerializer.Serialize(release));
    var temp=path+Guid.NewGuid().ToString("N");
    await File.WriteAllBytesAsync(temp,bytes);
    if(new Version(FileVersionInfo.GetVersionInfo(temp).FileVersion)!=ver)throw new Exception("Unexpected application version.");
    File.Move(temp,path,true);
 }
 public static void Launch(){
    var manifest=JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(Path.Combine(Stage,"update.json")));
    if(Verify(manifest)<=Current)throw new Exception("Update expired.");
    var path=Path.Combine(Stage,FileName);
    using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
    if(Convert.ToHexString(SHA256.HashData(stream))!=manifest.digest)throw new Exception("Staged file changed.");
    Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Stage,ArgumentList={"--finish-update",Environment.ProcessId.ToString()}});
 }
 public static void Install(string[] args){
    var stage=new DirectoryInfo(AppContext.BaseDirectory);
    if(stage.Name!=".zonhack-update"||args.Length!=2||Path.GetFileName(Environment.ProcessPath)!=FileName)throw new Exception("Invalid update location.");
    string root=stage.Parent.FullName,dest=Path.Combine(root,FileName);
    var r=JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(Path.Combine(stage.FullName,"update.json")));
    if(Verify(r)!=Current||new Version(FileVersionInfo.GetVersionInfo(dest).FileVersion)>=Current)throw new Exception("Wrong update version.");
    var bytes=File.ReadAllBytes(Environment.ProcessPath);Match(r,bytes);
    try{
       using var old=Process.GetProcessById(int.Parse(args[1]));
       if(!old.HasExited&&(!string.Equals(old.MainModule.FileName,dest,StringComparison.OrdinalIgnoreCase)||!old.WaitForExit(90000)))throw new Exception("Close the earlier version before updating.");
    }catch(ArgumentException){}
    string copy=dest+"."+Guid.NewGuid().ToString("N"),backup=dest+".bak";
    File.WriteAllBytes(copy,bytes);Match(r,File.ReadAllBytes(copy));
    File.Replace(copy,dest,backup);
    try{Process.Start(new ProcessStartInfo(dest){WorkingDirectory=root,UseShellExecute=false});}
    catch{File.Replace(backup,dest,null);throw;}
 }
 internal static void Test(){
    using var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var pub=Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo());
    byte[] sample=Encoding.UTF8.GetBytes("fixture");string hash=Convert.ToHexString(SHA256.HashData(sample));
    var r=new ReleaseInfo("5.0.1",hash,Convert.ToBase64String(signer.SignData(Encoding.UTF8.GetBytes($"ZonHack-PDP-x64\n5.0.1\n{hash}"),HashAlgorithmName.SHA256)));
    Match(r,sample);Diagnostics.Check(Verify(r,pub)==new Version(5,0,1,0),"Signed update");
    bool Reject(Action action){try{action();return false;}catch{return true;}}
    Diagnostics.Check(Reject(()=>Verify(r))&&Reject(()=>Verify(r with {version="6.0.0"},pub))&&Reject(()=>Match(r,[1])),"Reject untrusted publisher, modified version and file");
 }
}
