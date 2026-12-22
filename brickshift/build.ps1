param([Parameter(Mandatory=$true)][string]$SourceImage,[string]$OutDir = "$PSScriptRoot\bin",[switch]$Tests, [string]$Engine)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$img=(Resolve-Path -LiteralPath $SourceImage).Path
if (!$img.EndsWith('.img.xz')) {throw 'Expected BrickShift .img.xz'}
$sum=Join-Path $OutDir 'source.sha256'
(Get-FileHash -LiteralPath $img).Hash.ToLowerInvariant() | Set-Content -Encoding ascii $sum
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
& $csc @common /target:winexe /r:System.Web.Extensions.dll "/resource:$Engine,engine" "/resource:$img,source" "/resource:$sum,source.sha256" "/resource:$PSScriptRoot\drivers.txt,drivers" "/out:$OutDir\BrickShift.exe" "$PSScriptRoot\Bios.cs" "$PSScriptRoot\BiosDialog.cs" "$PSScriptRoot\Firmware.cs" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\GameLibrary.cs" "$PSScriptRoot\Window.cs"
if ($LASTEXITCODE) {throw 'Build failed'}
if ($Tests) {
    & $csc @common "/out:$OutDir\BrickShiftTests.exe" "$PSScriptRoot\Card.cs" "$PSScriptRoot\Channel.cs" "$PSScriptRoot\Transfer.cs" "$PSScriptRoot\Tests.cs"
    if ($LASTEXITCODE) {throw 'Test build failed'}
}
