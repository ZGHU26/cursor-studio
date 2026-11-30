param([string]$OutputDirectory = '', [switch]$TestBuild)
$ErrorActionPreference = 'Stop'
$compiler = @('Microsoft.NET\Framework64\v4.0.30319\csc.exe','Microsoft.NET\Framework\v4.0.30319\csc.exe') | ForEach-Object { Join-Path $env:WINDIR $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) { throw 'Install .NET Framework 4.8 with the C# compiler on Windows.' }
$projectRoot = Split-Path -Parent $PSScriptRoot
if ($OutputDirectory) { $projectRoot = [IO.Path]::GetFullPath($OutputDirectory) }
New-Item -ItemType Directory -Force -Path $projectRoot | Out-Null
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName
$extra = @()
if ($TestBuild) { $extra += '/define:TEST_BUILD' }
& $compiler /nologo /target:winexe /main:MouseStudioV2.Program /platform:anycpu /optimize+ /utf8output /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Core.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /win32icon:"$PSScriptRoot\CursorStudio.ico" /win32manifest:"$PSScriptRoot\app.manifest" /out:"$projectRoot\MouseStudio.exe" @extra @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\app.config" -Destination "$projectRoot\MouseStudio.exe.config" -Force


