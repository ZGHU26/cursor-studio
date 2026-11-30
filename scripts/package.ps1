param([string]$OutputDirectory = '')
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repo 'dist' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$staging = Join-Path $env:TEMP ('CursorStudio-package-' + [guid]::NewGuid().ToString('N'))
$app = Join-Path $staging 'CursorStudio'
New-Item -ItemType Directory -Force -Path $app,$OutputDirectory | Out-Null
& "$repo\src\build.ps1" -OutputDirectory $app
foreach ($file in @('README.md','LICENSE','CHANGELOG.md')) { Copy-Item -LiteralPath (Join-Path $repo $file) -Destination $app }
Copy-Item -LiteralPath "$repo\docs\使用说明.txt","$repo\docs\开源参考与许可.txt" -Destination $app
Set-Content -LiteralPath "$app\恢复系统鼠标.cmd" -Encoding ascii -Value '@echo off', 'start "" /wait "%~dp0MouseStudio.exe" --restore', 'if errorlevel 1 pause'
Set-Content -LiteralPath "$app\启动鼠标指针.cmd" -Encoding ascii -Value '@echo off', 'start "" "%~dp0MouseStudio.exe"'
$version = (Get-Item -LiteralPath (Join-Path $app 'MouseStudio.exe')).VersionInfo.ProductVersion
$zip = Join-Path $OutputDirectory ("CursorStudio-$version-Windows.zip")
Compress-Archive -LiteralPath $app -DestinationPath $zip -Force
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $OutputDirectory ("SHA256SUMS-" + $version + ".txt")) -Value "$hash  CursorStudio-$version-Windows.zip" -Encoding ascii
Write-Output $zip

