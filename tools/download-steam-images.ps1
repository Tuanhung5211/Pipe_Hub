<#
.SYNOPSIS
  T1 (STEAM_UI_GUIDE): tai them anh Steam cho moi appId vao images/games/steam/{appId}:
    capsule_616x353.jpg  (hero trang chu / the game)
    library_600x900.jpg  (luoi bia doc o Thu vien)
    library_hero.jpg     (dau trang game trong Thu vien)
  Anh thuoc nha phat hanh, chi dung de demo hoc tap.
  File thieu duoc ghi vao docs/SteamImageDownloadReport.txt; UI se dung cover.jpg thay the.
#>
$ErrorActionPreference = "Continue"
$Root = Join-Path $PSScriptRoot "..\Pipe_Hub.UI\images\games\steam"
$Report = Join-Path $PSScriptRoot "..\docs\SteamImageDownloadReport.txt"
$Wanted = @("capsule_616x353.jpg", "library_600x900.jpg", "library_hero.jpg")
$Hosts = @("https://cdn.cloudflare.steamstatic.com", "https://shared.akamai.steamstatic.com")

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("Steam image download report - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
$lines.Add("Source root: $Root")
$lines.Add("")

$appDirs = Get-ChildItem $Root -Directory | Sort-Object Name
$ok = 0; $skip = 0; $miss = 0
foreach ($dir in $appDirs) {
    foreach ($file in $Wanted) {
        $dest = Join-Path $dir.FullName $file
        if ((Test-Path $dest) -and (Get-Item $dest).Length -gt 4096) { $skip++; continue }

        $downloaded = $false
        foreach ($cdn in $Hosts) {
            $url = "$cdn/steam/apps/$($dir.Name)/$file"
            & curl.exe -L -s --max-time 30 -o $dest $url
            if ((Test-Path $dest) -and (Get-Item $dest).Length -gt 4096) { $downloaded = $true; break }
            if (Test-Path $dest) { Remove-Item $dest -Force }
        }

        if ($downloaded) {
            $ok++
        } else {
            $miss++
            $lines.Add("MISSING app=$( $dir.Name ) file=$file (fallback: cover.jpg)")
        }
    }
}

$summary = "Games=$($appDirs.Count) downloaded=$ok skipped-existing=$skip missing=$miss (total slots=$($appDirs.Count * $Wanted.Count))"
$lines.Add("")
$lines.Add($summary)
$lines | Set-Content -Path $Report -Encoding UTF8
$lines | ForEach-Object { $_ }
