param([string]$OutDir = "$PSScriptRoot\bin",[switch]$Tests)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$common = @('/nologo','/optimize+','/warnaserror+','/codepage:65001','/r:System.IO.Compression.dll')
& $csc @common /target:winexe "/out:$OutDir\BrickShift.exe" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\Window.cs"
if ($LASTEXITCODE) {throw 'Build failed'}
if ($Tests) {
    & $csc @common "/out:$OutDir\BrickShiftTests.exe" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\Tests.cs"
    if ($LASTEXITCODE) {throw 'Test build failed'}
}
