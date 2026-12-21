<#
Build and test helper.

  powershell -File tools\dev.ps1 build     compile the mod and the test mod into an isolated save folder
  powershell -File tools\dev.ps1 test      build, then run the headless server tests (including a restart)

Nothing here reads or writes your real Terraria saves or mod list.
#>
param(
    [Parameter(Position = 0)][ValidateSet('build', 'test')][string]$Command = 'build',
    [string]$TmlDir = 'C:\Program Files (x86)\Steam\steamapps\common\tModLoader',
    [string]$Sandbox
)
$ErrorActionPreference = 'Stop'
# $PSScriptRoot is empty inside param defaults on Windows PowerShell 5.1 with -File, so resolve here.
$repo = Split-Path $PSScriptRoot -Parent
if (-not $Sandbox) { $Sandbox = Join-Path (Split-Path $repo -Parent) '_testdata' }
$save = Join-Path $Sandbox 'save'
New-Item -ItemType Directory -Force "$save\Mods", "$save\Worlds" | Out-Null

$userDotnet = "$env:LOCALAPPDATA\Microsoft\dotnet"
if (Test-Path "$userDotnet\dotnet.exe") { $env:DOTNET_ROOT = $userDotnet; $env:PATH = "$userDotnet;$env:PATH" }
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

function Invoke-Tml([string[]]$Arguments, [string]$Log, [int]$TimeoutSeconds = 600) {
    $quoted = ($Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '
    $empty = Join-Path $Sandbox 'stdin.txt'
    if (-not (Test-Path $empty)) { New-Item -ItemType File $empty | Out-Null }
    $p = Start-Process dotnet -ArgumentList "tModLoader.dll $quoted" -WorkingDirectory $TmlDir -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput $Log -RedirectStandardError "$Log.err" -RedirectStandardInput $empty
    $null = $p.Handle
    if (-not $p.WaitForExit($TimeoutSeconds * 1000)) { $p.Kill(); throw "tModLoader did not finish within $TimeoutSeconds s (see $Log)" }
    $p.ExitCode
}

function Build {
    Push-Location "$repo\AutomatedDrill"
    try {
        dotnet build -v q -nologo "-p:tMLDir=$TmlDir" "-p:ExtraBuildModFlags=-tmlsavedirectory $save"
        if ($LASTEXITCODE -ne 0) { throw 'the mod failed to build' }
    } finally { Pop-Location }

    $log = Join-Path $Sandbox 'build-tests.log'
    $code = Invoke-Tml @('-server', '-build', "$repo\tests\AutomatedDrillTests", '-tmlsavedirectory', $save) $log
    if ($code -ne 0) { Get-Content $log | Select-Object -Last 40; throw 'the test mod failed to build' }
    'built the mod and the test mod'
}

function Invoke-Phase([string]$Phase) {
    $out = Join-Path $Sandbox "results-$Phase.txt"
    Remove-Item $out -ErrorAction SilentlyContinue
    $env:DRILL_TEST = $Phase
    $env:DRILL_TEST_OUT = $out
    try {
        $code = Invoke-Tml @('-server', '-tmlsavedirectory', $save, '-world', "$save\Worlds\DrillTest.wld",
            '-worldname', 'DrillTest', '-autocreate', '1', '-port', '7791', '-noupnp') (Join-Path $Sandbox "server-$Phase.log")
    } finally { $env:DRILL_TEST = $null; $env:DRILL_TEST_OUT = $null }

    "---- $Phase"
    if (Test-Path $out) { Get-Content $out } else { "no results (exit $code); see $Sandbox\server-$Phase.log" }
    if ($code -ne 0) { $script:failed = $true }
}

Build
if ($Command -eq 'test') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Invoke-Phase main
    Invoke-Phase save
    Invoke-Phase load
    if ($script:failed) { exit 1 }
}
