param([string]$OutDir = "$PSScriptRoot\bin",[switch]$Tests, [string]$Engine)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$common = @('/nologo','/optimize+','/warnaserror+','/codepage:65001','/r:System.IO.Compression.dll')
if (!$Engine) {
    Push-Location "$PSScriptRoot\engine"
    try {
        cargo build --locked --release
        if ($LASTEXITCODE) {throw 'Engine build failed'}
        $target=if ($env:CARGO_TARGET_DIR) {$env:CARGO_TARGET_DIR} else {"$PSScriptRoot\engine\target"}
        $Engine="$target\release\brickshift-engine.exe"
    } finally {Pop-Location}
}
& $csc @common /target:winexe /r:System.Web.Extensions.dll "/resource:$Engine,engine" "/resource:$PSScriptRoot\drivers.txt,drivers" "/out:$OutDir\BrickShift.exe" "$PSScriptRoot\Bios.cs" "$PSScriptRoot\BiosDialog.cs" "$PSScriptRoot\Firmware.cs" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\Window.cs"
if ($LASTEXITCODE) {throw 'Build failed'}
if ($Tests) {
    & $csc @common "/out:$OutDir\BrickShiftTests.exe" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\Tests.cs"
    if ($LASTEXITCODE) {throw 'Test build failed'}
}
