param([switch]$Integration, [string]$ResultDirectory = '')
$ErrorActionPreference = 'Stop'
if (-not $ResultDirectory) { $ResultDirectory = Join-Path $env:TEMP ('CursorStudio-results-' + [guid]::NewGuid().ToString('N')) }
$ResultDirectory = [IO.Path]::GetFullPath($ResultDirectory)
$testBin = Join-Path $ResultDirectory 'bin'
& "$PSScriptRoot\build.ps1" -OutputDirectory $testBin -TestBuild
$compiler = @('Microsoft.NET\Framework64\v4.0.30319\csc.exe','Microsoft.NET\Framework\v4.0.30319\csc.exe') | ForEach-Object { Join-Path $env:WINDIR $_ } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:winexe /main:MouseStudioV2.RuntimeTests /define:TEST_BUILD /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Core.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /win32manifest:"$PSScriptRoot\app.manifest" /out:"$testBin\RuntimeTests.exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Runtime test compilation failed' }
Copy-Item -LiteralPath "$PSScriptRoot\app.config" -Destination "$testBin\RuntimeTests.exe.config"
$native = Join-Path $ResultDirectory 'native'
$process = Start-Process -FilePath "$testBin\MouseStudio.exe" -ArgumentList '--self-test',('"' + $native + '"') -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { Get-Content "$native\test-result.txt"; throw 'Native tests failed' }
$process = Start-Process -FilePath "$testBin\RuntimeTests.exe" -ArgumentList ('"' + $ResultDirectory + '"') -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { Get-Content "$ResultDirectory\runtime-result.txt"; throw 'Runtime tests failed' }
if ($Integration) {
    $process = Start-Process -FilePath "$testBin\MouseStudio.exe" -ArgumentList '--integration-test',('"' + (Join-Path $ResultDirectory 'integration') + '"') -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { Get-Content "$ResultDirectory\integration\integration-result.txt"; throw 'System integration tests failed' }
}
Get-Content "$native\test-result.txt"
Get-Content "$ResultDirectory\runtime-result.txt"
Write-Output "Results: $ResultDirectory"

