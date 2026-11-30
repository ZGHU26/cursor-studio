$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$projectRoot = Split-Path -Parent $PSScriptRoot
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:winexe /main:MouseStudioV2.Program /platform:anycpu /optimize+ /utf8output /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Core.dll /out:"$projectRoot\MouseStudio.exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
