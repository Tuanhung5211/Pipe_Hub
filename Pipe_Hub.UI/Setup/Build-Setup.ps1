# PowerShell 7 on Windows x64. Keep the private QR symbol out of source control.
param([string]$QrFile, [switch]$UsePublishedApp, [switch]$StageOnly, [switch]$Online)
$ErrorActionPreference = 'Stop'
$ui = Split-Path $PSScriptRoot -Parent
$root = Split-Path $ui -Parent
$work = Join-Path $ui 'obj\PipeSetup'
$cache = Join-Path $work 'cache'
$app = Join-Path $work $(if ($Online) { 'app-online' } else { 'app' })
$dest = Join-Path $root 'publish'
New-Item -ItemType Directory -Force -Path $cache,$dest | Out-Null
if (!$QrFile) { $QrFile = Join-Path $cache 'demo-qr.png' }
if (!(Test-Path -LiteralPath $QrFile -PathType Leaf)) { throw 'Supply a square QR symbol via -QrFile.' }
function Get-VerifiedPrerequisite($Name, $Url, $Expected) {
    $path = Join-Path $cache $Name
    if (!(Test-Path -LiteralPath $path)) { Invoke-WebRequest -Uri $Url -OutFile $path }
    if ($Expected -and (Get-FileHash -LiteralPath $path).Hash -ne $Expected) { throw "Unexpected hash for $Name" }
    $signature = Get-AuthenticodeSignature -LiteralPath $path
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') {
        throw "Invalid Microsoft signature on $Name"
    }
}
$compiler = Join-Path $cache 'inno\tools\ISCC.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    $archive = Join-Path $cache 'tools.innosetup.7.1.1.zip'
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/7.1.1/tools.innosetup.7.1.1.nupkg' -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive).Hash -ne '116CC1548C861F2F9BB9AEF9B3017ED834E49804B6435853A8B6BA2E8F76BA67') { throw 'Unexpected compiler archive' }
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $cache 'inno')
}
if ((Get-AuthenticodeSignature -LiteralPath $compiler).Status -ne 'Valid') { throw 'Invalid compiler signature.' }
$sqlHash='0891bf47652d88f06d76a339a5db37ddc9c801d1e973e14b3b551609f1cfa4cb'
$vcHash='843068991DAAA1F73AD9F6239BCE4D0F6A07A51F18C37EA2A867E9BECA71295C'
$sqlUrl = "https://download.visualstudio.microsoft.com/download/pr/4c26ccd0-4528-45dc-aa5c-72c557a58703/$sqlHash/SqlLocalDB.msi"
$vcUrl = "https://download.visualstudio.microsoft.com/download/pr/ebdab8e5-1d7b-4d9f-a11b-cbb1720c3b12/$vcHash/VC_redist.x64.exe"
Get-VerifiedPrerequisite 'SqlLocalDB.msi' $sqlUrl $sqlHash
Get-VerifiedPrerequisite 'vc_redist.x64.exe' $vcUrl $vcHash
$defines = @("-dWork=$work", "-dAppDir=$app")
$outputName = 'PipeHub_Setup.exe'
if ($Online) {
    # The signed Evergreen bootstrapper handles version changes on Microsoft's CDN.
    Get-VerifiedPrerequisite 'MicrosoftEdgeWebview2Setup.exe' 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' $null
    $defines += @('-dOnline', "-dSqlUrl=$sqlUrl", "-dSqlHash=$sqlHash", "-dVcUrl=$vcUrl", "-dVcHash=$vcHash")
    $outputName = 'PipeHub_Setup_Online.exe'
} else {
    Get-VerifiedPrerequisite 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe' 'https://go.microsoft.com/fwlink/?linkid=2124701' $null
}

# Present the exact LocalDB terms embedded in the signed installer.
$msi = New-Object -ComObject WindowsInstaller.Installer
$db = $msi.OpenDatabase((Join-Path $cache 'SqlLocalDB.msi'),0)
$query = $db.OpenView('SELECT `Text` FROM `Control` WHERE `Dialog_`=''LicenseAgreementDlg'' AND `Control`=''Memo''')
$query.Execute()
$license = $query.Fetch().StringData(1)
if (!$license.StartsWith('{\rtf')) { throw 'Cannot read LocalDB terms.' }
[System.IO.File]::WriteAllText((Join-Path $work 'localdb.rtf'),$license,[Text.Encoding]::ASCII)
$query.Close()
if (!$UsePublishedApp) {
    dotnet publish (Join-Path $ui 'Pipe_Hub.UI.csproj') -c Release -r win-x64 --self-contained true -m:1 -o $app
    if ($LASTEXITCODE) { throw 'Publish failed.' }
}
foreach ($file in 'Pipe_Hub.UI.exe','Pipe_Hub.UI.dll','Pipe_Hub.BLL.dll','Pipe_Hub.DAL.dll','coreclr.dll','Microsoft.Data.SqlClient.SNI.dll','WebView2Loader.dll','Trailer\hover.html','SeedData\steam-samples.json','SeedData\steam-reviews.json','images\games\steam') {
    if (!(Test-Path -LiteralPath (Join-Path $app $file))) { throw "Incomplete publish: $file" }
}
New-Item -ItemType Directory -Force -Path (Join-Path $app 'Demo') | Out-Null
Copy-Item -LiteralPath $QrFile -Destination (Join-Path $app 'Demo\qr.png')
if ($Online) {
    $snake = Join-Path $app 'Demo\Snake'
    New-Item -ItemType Directory -Force -Path $snake | Out-Null
    foreach ($version in '1.0.0','1.1.0') {
        Copy-Item -LiteralPath (Join-Path $ui "DemoGames\Snake\Snake-$version.zip") -Destination $snake
    }
}
Copy-Item -LiteralPath (Join-Path $root 'Pipe_Hub.DAL\SeedData\steam-meta.json') -Destination (Join-Path $app 'SeedData\steam-meta.json')
# Do not bundle developer settings or the original database.
@{
    ConnectionStrings = @{ PipeHub = 'Server=(localdb)\MSSQLLocalDB;Database=PipeHubDemoDb;Trusted_Connection=True;TrustServerCertificate=True' }
    PipeHub = @{ DemoPayments = 'true' }
    Serilog = @{ MinimumLevel = 'Information' }
} | ConvertTo-Json | Set-Content -Encoding utf8 -LiteralPath (Join-Path $app 'appsettings.json')
if ($StageOnly) { return }
& $compiler '-q' @defines "-o$dest" (Join-Path $PSScriptRoot 'PipeHub.iss')
if ($LASTEXITCODE) { throw "ISCC returned $LASTEXITCODE" }
Get-FileHash -LiteralPath (Join-Path $dest $outputName)
