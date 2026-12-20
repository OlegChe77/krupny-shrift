# Build: dist\KrupnyShrift\KrupnyShrift.exe and dist\KrupnyShrift-<version>.zip
# Needs only Windows (.NET Framework 4.x compiler csc.exe is part of Windows).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$ver = (Get-Content "$root\VERSION" -Raw).Trim()

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }

[IO.File]::WriteAllText("$root\src\Version.g.cs",
    "namespace KrupnyShrift { static class AppInfo { public const string Version = `"$ver`"; } }")

if (!(Test-Path "$root\assets\app.ico")) { & "$root\tools\make_icon.ps1" }

$out = "$root\dist\KrupnyShrift"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null

& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:"$out\KrupnyShrift.exe" `
    /win32manifest:"$root\src\app.manifest" /win32icon:"$root\assets\app.ico" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
    "$root\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

Copy-Item "$root\VERSION" $out
Copy-Item "$root\README.txt" $out

$zip = "$root\dist\KrupnyShrift-$ver.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $out -DestinationPath $zip
Write-Host "OK: $zip"
