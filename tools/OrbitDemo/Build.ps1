$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
foreach ($version in '1.0.0','1.1.0') {
    $output = Join-Path $PSScriptRoot "bin\$version"
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $program = Join-Path $output 'OrbitDash.exe'
    $symbol = if ($version -eq '1.1.0') { 'BOOST' } else { 'CLASSIC' }
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ "/define:$symbol" "/out:$program" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'Orbit.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Orbit Dash build failed' }
    Compress-Archive -LiteralPath $program -DestinationPath (Join-Path $PSScriptRoot "OrbitDash-$version.zip") -Force
}
