<#
Build and test helper.

  powershell -File tools\dev.ps1 build     compile the mod and the test mod into an isolated save folder
  powershell -File tools\dev.ps1 test      build, then run the headless server tests (including a restart)
  powershell -File tools\dev.ps1 ui        build, then open the game and let the test driver click through it

Nothing here reads or writes your real Terraria saves or mod list.
#>
param(
    [Parameter(Position = 0)][ValidateSet('build', 'test', 'ui', 'gif')][string]$Command = 'build',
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

# Window settings for the sandbox game, written fresh so runs are repeatable.
function Set-GameConfig {
    @{
        Language = 'en-US'; Fullscreen = $false; WindowBorderless = $false; WindowMaximized = $false
        DisplayWidth = 1600; DisplayHeight = 900; UIScale = 1.0; Zoom = 1.0; AutoPause = $false; FrameSkipMode = 0
        VolumeMusic = 0.0; VolumeSound = 0.05; VolumeAmbient = 0.0; ResetDefaultUIScale = $false
        LastLaunchedVersion = 279; LastLaunchedTModLoaderVersion = '2026.10.3.1'
    } | ConvertTo-Json | Set-Content "$save\config.json" -Encoding ascii
}

# A small world generated once by a headless server, then reused.
function Confirm-DemoWorld {
    if (Test-Path "$save\Worlds\DrillDemo.wld") { return }
    $env:DRILL_TEST = 'make'; $env:DRILL_TEST_OUT = Join-Path $Sandbox 'results-make.txt'
    try {
        $null = Invoke-Tml @('-server', '-tmlsavedirectory', $save, '-world', "$save\Worlds\DrillDemo.wld",
            '-worldname', 'DrillDemo', '-autocreate', '1', '-port', '7791', '-noupnp') (Join-Path $Sandbox 'server-make.log')
    } finally { $env:DRILL_TEST = $null; $env:DRILL_TEST_OUT = $null }
}

function Invoke-Client([string]$Script, [int]$TimeoutSeconds = 420) {
    Set-GameConfig
    $out = Join-Path $Sandbox "results-$Script.txt"
    Remove-Item $out -ErrorAction SilentlyContinue
    $env:DRILL_DEMO = $Script; $env:DRILL_TEST_OUT = $out; $env:DRILL_SHOTS = Join-Path $Sandbox "shots\$Script"
    try {
        $p = Start-Process dotnet -ArgumentList "tModLoader.dll -tmlsavedirectory $save -skipselect Driller:DrillDemo" `
            -WorkingDirectory $TmlDir -PassThru -RedirectStandardOutput (Join-Path $Sandbox "client-$Script.log") -RedirectStandardError (Join-Path $Sandbox "client-$Script.err")
    } finally { $env:DRILL_DEMO = $null; $env:DRILL_TEST_OUT = $null; $env:DRILL_SHOTS = $null }
    $null = $p.Handle
    $shell = New-Object -ComObject WScript.Shell
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $focused = 0
    while (-not $p.HasExited -and (Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 2
        $p.Refresh()
        # The game pauses in single player when it is not the active window.
        if ($p.MainWindowHandle -ne 0 -and $focused -lt 15) { $null = $shell.AppActivate($p.Id); $focused++ }
    }
    if (-not $p.HasExited) { $p.Kill(); "timed out after $TimeoutSeconds s"; $script:failed = $true }
    "---- $Script"
    $result = if (Test-Path $out) { Get-Content $out }
    if ($result) { $result } else { "no results; see $Sandbox\client-$Script.log and $save\Logs" }
    if ($result -notcontains 'ALL PASSED') { $script:failed = $true }
}

Build
if ($Command -in 'ui', 'gif') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Confirm-DemoWorld
    Invoke-Client $Command
    if ($script:failed) { exit 1 }
}
if ($Command -eq 'test') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Invoke-Phase main
    Invoke-Phase save
    Invoke-Phase load
    if ($script:failed) { exit 1 }
}
