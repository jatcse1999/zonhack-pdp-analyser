using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
const string keyName="ZonHack.PDP.ReleaseSigning.v1";
try{
 if(!CngKey.Exists(keyName)&&!args.SequenceEqual(new[]{"init"}))throw new Exception("Use the original Windows publisher profile.");
 using var key=CngKey.Exists(keyName)?CngKey.Open(keyName):CngKey.Create(CngAlgorithm.ECDsaP256,keyName,new CngKeyCreationParameters{KeyUsage=CngKeyUsages.Signing,ExportPolicy=CngExportPolicies.None});
 using var signing=new ECDsaCng(key);
 string pub=Convert.ToBase64String(signing.ExportSubjectPublicKeyInfo());
 if(args.SequenceEqual(new[]{"init"})){Console.WriteLine(pub);return 0;}
 if(args.Length!=3||args[0]!="sign")throw new Exception("Usage: Publisher sign <EXE> <release folder>");
 var file=Path.GetFullPath(args[1]);var info=FileVersionInfo.GetVersionInfo(file);
 if(!info.ProductName.StartsWith("ZonHack PDP Analyser")||!File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"publisher.txt")).Trim().Equals(pub))throw new Exception("Unexpected product or publisher.");
 string version=new Version(info.FileVersion).ToString(3);
 var content=File.ReadAllBytes(file);
 var digest=Convert.ToHexString(SHA256.HashData(content));
 var signature=Convert.ToBase64String(signing.SignData(Encoding.UTF8.GetBytes($"ZonHack-PDP-x64\n{version}\n{digest}"),HashAlgorithmName.SHA256));
 var folder=Directory.CreateDirectory(Path.GetFullPath(args[2])).FullName;
 File.WriteAllBytes(Path.Combine(folder,"ZonHack-PDP.exe"),content);
 File.WriteAllText(Path.Combine(folder,"update.json"),JsonSerializer.Serialize(new {version,digest,signature}));
 Console.WriteLine($"GitHub release tag v{version}. Upload only ZonHack-PDP.exe and update.json.");return 0;
}catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
