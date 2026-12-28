$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$here = $PSScriptRoot
$temp = Join-Path $here 'obj'
New-Item -ItemType Directory -Force -Path $temp | Out-Null
# Lấy bảng màu khi biên dịch để game có thể chạy riêng mà không mang theo DLL của Pipe Hub.
$theme = Get-Content -LiteralPath (Join-Path $here '../../Helpers/FrostyTheme.cs') -Raw -Encoding utf8
$palette = @('using System.Drawing;', 'static class Theme {')
foreach ($name in 'DetailBackdrop','Panel','PanelSoft','Accent','TextMuted','CampaignSnow','Lime','Text','Border','ReviewNegative','StoreWhite','DiscountBright','SkyGlow') {
    if ($theme -notmatch "Color $name = (Color.FromArgb\([0-9, ]+\));") { throw "Missing palette entry $name" }
    $palette += "public static readonly Color $name = $($Matches[1]);"
}
if ($theme -notmatch 'StoreLogoFont = new\("([^"]+)"') { throw 'Missing font' }
$palette += 'public const string Font = "' + $Matches[1] + '"; }'
$palette | Set-Content -LiteralPath (Join-Path $temp 'Theme.cs') -Encoding utf8
foreach ($version in '1.0.0','1.1.0') {
    $bin = Join-Path $here "bin\$version"
    New-Item -ItemType Directory -Path $bin -Force | Out-Null
    $symbol = if ($version -eq '1.1.0') { 'GOLD' } else { 'CLASSIC' }
    $exe = Join-Path $bin 'Snake.exe'
    $options = @('/nologo','/optimize+','/codepage:65001',"/define:$symbol",'/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll',(Join-Path $temp 'Theme.cs'),(Join-Path $here 'Snake.cs'))
    & $compiler /target:winexe "/out:$exe" @options
    if ($LASTEXITCODE) { throw "Build failed $version" }
    $checks = Join-Path $temp "Test-$version.exe"
    & $compiler /target:exe /main:Checks "/out:$checks" @options (Join-Path $here 'Checks.cs')
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $checks (Join-Path $here 'cover.png')
    if ($LASTEXITCODE) { throw "Test failed $version" }
    Compress-Archive -LiteralPath $exe -DestinationPath (Join-Path $here "Snake-$version.zip") -Force
    Write-Output "Snake $version OK"
}