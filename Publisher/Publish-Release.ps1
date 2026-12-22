[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
 [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}$')][string]$Repository,
 [switch]$Publish
)
$ErrorActionPreference='Stop'
if(([version]$Version).ToString(3) -ne $Version){throw 'Use a version such as 4.3.1 without leading zeros.'}
$source=Join-Path $PSScriptRoot '..\Source\App\PDP.csproj'
$build=Join-Path $PSScriptRoot "Builds\$Version"
$release=Join-Path $PSScriptRoot "Releases\$Version"
if(Test-Path -LiteralPath $release){
 if(!$Publish){throw "Already prepared in $release. Review it and rerun with -Publish."}
 $manifest=Get-Content -Raw -LiteralPath (Join-Path $release 'update.json') | ConvertFrom-Json
 $preparedRepo=(Get-Content -Raw -LiteralPath (Join-Path $release 'repository.txt')).Trim()
 if($preparedRepo -ne $Repository -or $manifest.version -ne $Version -or (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $release 'ZonHack-PDP.exe')).Hash -ne $manifest.digest){throw 'Prepared release does not match. Choose a new version.'}
}else{
 dotnet publish $source -c Release -r win-x64 --self-contained false "-p:Version=$Version" "-p:UpdateRepository=$Repository" -o $build -v:q
 if($LASTEXITCODE){throw 'Build failed'}
 & (Join-Path $PSScriptRoot 'Publisher.exe') sign (Join-Path $build 'ZonHack-PDP.exe') $release
 if($LASTEXITCODE){throw 'Use the original Windows publisher account and its signing key.'}
 $Repository | Set-Content -LiteralPath (Join-Path $release 'repository.txt') -Encoding ascii
}
if(!$Publish){Write-Output "Ready to review in $release. Nothing uploaded.";return}
$secure=Read-Host 'GitHub token with Contents read/write for this repository' -AsSecureString
$plain=[System.Net.NetworkCredential]::new('github',$secure).Password
$headers=@{Authorization="Bearer $plain";Accept='application/vnd.github+json';'X-GitHub-Api-Version'='2022-11-28';'User-Agent'='ZonHack-Publisher'}
$api="https://api.github.com/repos/$Repository/releases"
try{
 $draft=Invoke-RestMethod -Method Post -Uri $api -Headers $headers -ContentType 'application/json' -Body (@{tag_name="v$Version";name="ZonHack PDP Analyser $Version";body="Windows x64 update. Open Account > App updates in ZonHack to install.";draft=$true;prerelease=$false}|ConvertTo-Json)
 $uploads=$draft.upload_url -replace '\{\?name,label\}$',''
 if(!([uri]$uploads).Host.Equals('uploads.github.com')){throw 'Unexpected GitHub upload address.'}
 foreach($name in @('ZonHack-PDP.exe','update.json')){
   $path=Join-Path $release $name
   $mime=if($name -eq 'update.json'){'application/json'}else{'application/octet-stream'}
   $null=Invoke-RestMethod -Method Post -Uri ($uploads+'?name='+[uri]::EscapeDataString($name)) -Headers $headers -ContentType $mime -InFile $path
 }
 $published=Invoke-RestMethod -Method Patch -Uri ($api+'/'+$draft.id) -Headers $headers -ContentType 'application/json' -Body (@{draft=$false;make_latest='true'}|ConvertTo-Json)
 Write-Output $published.html_url
}catch{throw "Publishing did not finish. Check the draft release in GitHub before retrying. $($_.Exception.Message)"}
finally{$headers.Clear();$plain=$null;$secure.Dispose()}
