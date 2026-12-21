<#
Build and test helper.

  powershell -File tools\dev.ps1 build     compile the mod and the test mod into an isolated save folder
  powershell -File tools\dev.ps1 test      build, then run the headless server tests (including a restart)
  powershell -File tools\dev.ps1 ui        build, then open the game and let the test driver click through it
  powershell -File tools\dev.ps1 mp        build, then run a dedicated server with two game clients
  powershell -File tools\dev.ps1 gif       build, record a playthrough and write assets\gameplay.gif (needs ffmpeg)
  powershell -File tools\dev.ps1 compat    build, then run test and ui with copies of your enabled mods loaded too

Everything runs in an isolated save folder. Only compat looks at your real tModLoader folder, and only to
read your mod list and copy mods out of it.
#>
param(
    [Parameter(Position = 0)][ValidateSet('build', 'test', 'ui', 'gif', 'mp', 'compat')][string]$Command = 'build',
    [string]$TmlDir = 'C:\Program Files (x86)\Steam\steamapps\common\tModLoader',
    [string]$Sandbox,
    # For compat: your own Mods folder, and where Steam keeps Workshop mods.
    [string]$ModsDir = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Terraria\tModLoader\Mods'),
    [string]$WorkshopDir = (Join-Path $TmlDir '..\..\workshop\content\1281930')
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
        # Release, so what gets tested is what gets shipped: save\Mods\AutomatedDrill.tmod.
        dotnet build -c Release -v q -nologo "-p:tMLDir=$TmlDir" "-p:ExtraBuildModFlags=-tmlsavedirectory $save"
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
    if ($result) { $result } else { "no results; see $Sandbox\client-$Script.log and $TmlDir\tModLoader-Logs" }
    if ($result -notcontains 'ALL PASSED') { $script:failed = $true }
}

function Start-Tml([string]$Arguments, [string]$Log, [hashtable]$Environment, [switch]$Hidden) {
    foreach ($name in $Environment.Keys) { Set-Item "env:$name" $Environment[$name] }
    $empty = Join-Path $Sandbox 'stdin.txt'
    if (-not (Test-Path $empty)) { New-Item -ItemType File $empty | Out-Null }
    $extra = @{}
    if ($Hidden) { $extra = @{ WindowStyle = 'Hidden'; RedirectStandardInput = $empty } }
    try {
        $p = Start-Process dotnet -ArgumentList "tModLoader.dll $Arguments" -WorkingDirectory $TmlDir -PassThru `
            -RedirectStandardOutput $Log -RedirectStandardError "$Log.err" @extra
    } finally { foreach ($name in $Environment.Keys) { Remove-Item "env:$name" } }
    $null = $p.Handle
    $p
}

function Wait-For([scriptblock]$Condition, [int]$Seconds, $Process) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        if (& $Condition) { return $true }
        if ($Process -and $Process.HasExited) { return $false }
        Start-Sleep -Seconds 2
    }
    $false
}

# A dedicated server, then player A, then player B once A's drill has stopped.
function Invoke-Multiplayer {
    $sync = Join-Path $Sandbox 'sync'
    Remove-Item $sync -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $sync | Out-Null
    foreach ($client in 'a', 'b') {
        $dir = Join-Path $Sandbox "client-$client"
        New-Item -ItemType Directory -Force "$dir\Mods" | Out-Null
        Copy-Item "$save\Mods\*.tmod", "$save\Mods\enabled.json" "$dir\Mods" -Force
        Set-GameConfig
        Copy-Item "$save\config.json" "$dir\config.json" -Force
        Remove-Item (Join-Path $Sandbox "results-mp-$client.txt") -ErrorAction SilentlyContinue
    }

    $processes = @()
    try {
        $serverLog = Join-Path $Sandbox 'server-mp.log'
        $server = Start-Tml "-server -tmlsavedirectory $save -world $save\Worlds\DrillDemo.wld -port 7792 -noupnp" $serverLog @{ DRILL_TEST = 'mp' } -Hidden
        $processes += $server
        if (-not (Wait-For { Select-String -Path $serverLog -Pattern 'Server started|Listening on port' -Quiet } 180 $server)) { throw "the server did not start (see $serverLog)" }

        $players = @{ a = 'Alice'; b = 'Bob' }
        $clients = @{}
        foreach ($client in 'a', 'b') {
            if ($client -eq 'b' -and -not (Wait-For { Test-Path "$sync\a-stopped" } 240 $clients.a)) { break }
            $dir = Join-Path $Sandbox "client-$client"
            $clients[$client] = Start-Tml "-tmlsavedirectory $dir -join 127.0.0.1 -port 7792 -plr $($players[$client])" (Join-Path $Sandbox "client-mp-$client.log") @{
                DRILL_DEMO = "mp-$client"; DRILL_PLAYER = $players[$client]; DRILL_SYNC = $sync
                DRILL_TEST_OUT = (Join-Path $Sandbox "results-mp-$client.txt"); DRILL_SHOTS = (Join-Path $Sandbox 'shots\mp')
            }
            $processes += $clients[$client]
        }
        $null = Wait-For { -not ($clients.Values | Where-Object { -not $_.HasExited }) } 300 $null
    } finally {
        $processes | Where-Object { -not $_.HasExited } | ForEach-Object { $_.Kill() }
    }

    foreach ($client in 'a', 'b') {
        "---- mp-$client"
        $result = if (Test-Path "$Sandbox\results-mp-$client.txt") { Get-Content "$Sandbox\results-mp-$client.txt" }
        if ($result) { $result } else { "no results; see $Sandbox\client-mp-$client.log" }
        if ($result -notcontains 'ALL PASSED') { $script:failed = $true }
    }
}

# Frames are one per six game ticks, so 10 per second plays at true speed. No dithering: it would
# defeat GIF compression on pixel art.
function ConvertTo-Gif {
    $ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
    if (-not $ffmpeg) { $ffmpeg = "$env:LOCALAPPDATA\Microsoft\WinGet\Links\ffmpeg.exe" }
    if (-not (Test-Path $ffmpeg)) {
        # A fresh winget install is not on PATH until the shell restarts, and may have no alias yet.
        $ffmpeg = (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
    }
    if (-not $ffmpeg) { throw 'ffmpeg is needed to make the GIF (winget install Gyan.FFmpeg)' }
    $out = Join-Path $repo 'assets\gameplay.gif'
    New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
    $filter = 'split[a][b];[a]palettegen=max_colors=128:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle'
    & $ffmpeg -y -v error -framerate 10 -i (Join-Path $Sandbox 'shots\gif\frames\frame%04d.png') -vf $filter -loop 0 $out
    if ($LASTEXITCODE -ne 0) { throw 'ffmpeg failed' }
    'wrote {0} ({1:n1} MB)' -f $out, ((Get-Item $out).Length / 1MB)
}

# Copies every enabled mod into the isolated folder "compat", next to the drill and its test mod.
function Initialize-ModSet([string]$Folder) {
    New-Item -ItemType Directory -Force "$Folder\Mods", "$Folder\Worlds" | Out-Null
    Get-ChildItem "$Folder\Mods" -Filter *.tmod | Remove-Item

    $available = @{}
    foreach ($item in Get-ChildItem $WorkshopDir -Directory -ErrorAction SilentlyContinue) {
        # Workshop items keep one folder per tModLoader version; take the newest.
        $newest = Get-ChildItem $item.FullName -Recurse -Filter *.tmod |
            Sort-Object { if ($_.Directory.Name -match '^\d+\.\d+') { [version]$matches[0] } else { [version]'0.0' } } |
            Select-Object -Last 1
        if ($newest) { $available[$newest.BaseName] = $newest.FullName }
    }
    foreach ($file in Get-ChildItem $ModsDir -Filter *.tmod) { $available[$file.BaseName] = $file.FullName }

    $enabled = @(Get-Content "$ModsDir\enabled.json" -Raw | ConvertFrom-Json) | ForEach-Object { $_ } |
        Where-Object { $_ -notlike 'AutomatedDrill*' }
    $copied = @()
    foreach ($name in $enabled) {
        if ($available[$name]) { Copy-Item $available[$name] "$Folder\Mods\$name.tmod"; $copied += $name }
        else { Write-Warning "enabled mod not found, skipped: $name" }
    }
    Copy-Item "$save\Mods\AutomatedDrill.tmod", "$save\Mods\AutomatedDrillTests.tmod" "$Folder\Mods"
    ConvertTo-Json @($copied + 'AutomatedDrill' + 'AutomatedDrillTests') | Set-Content "$Folder\Mods\enabled.json" -Encoding ascii
    Write-Host "loading $($copied.Count) other mods alongside the drill"
}

# Some mods start helper servers (subworlds) that outlive the one that launched them.
function Stop-SandboxServers([string]$Folder) {
    Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" |
        Where-Object { $_.CommandLine -like "*tModLoader.dll*$Folder*" } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -Confirm:$false }
}

Write-Host -ForegroundColor Cyan @'
             _               _      _ _ _
  __ _ _   _| |_ ___      __| |_ __(_) | |
 / _` | | | | __/ _ \    / _` | '__| | | |   .------.|\
| (_| | |_| | || (_) |  | (_| | |  | | | |   |[#] o |= >
 \__,_|\__,_|\__\___/    \__,_|_|  |_|_|_|   '------'|/
'@

Build
if ($Command -eq 'compat') {
    $compat = Join-Path $Sandbox 'compat'
    Stop-SandboxServers $compat
    Initialize-ModSet $compat
    $save = $compat
    $script:failed = $false
    # Some mods read the hardware mouse directly, so the test driver has to move the real cursor.
    $env:DRILL_REAL_MOUSE = '1'
    try {
        Invoke-Phase main
        Invoke-Phase save
        Invoke-Phase load
        Confirm-DemoWorld
        Invoke-Client ui 900
    } finally {
        $env:DRILL_REAL_MOUSE = $null
        Stop-SandboxServers $compat
    }
    if ($script:failed) { exit 1 }
}
if ($Command -eq 'mp') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Confirm-DemoWorld
    Invoke-Multiplayer
    if ($script:failed) { exit 1 }
}
if ($Command -in 'ui', 'gif') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Confirm-DemoWorld
    if ($Command -eq 'gif') { Remove-Item (Join-Path $Sandbox 'shots\gif') -Recurse -Force -ErrorAction SilentlyContinue }
    Invoke-Client $Command 600
    if ($script:failed) { exit 1 }
    if ($Command -eq 'gif') { ConvertTo-Gif }
}
if ($Command -eq 'test') {
    Set-Content "$save\Mods\enabled.json" '["AutomatedDrill","AutomatedDrillTests"]' -Encoding ascii
    $script:failed = $false
    Invoke-Phase main
    Invoke-Phase save
    Invoke-Phase load
    if ($script:failed) { exit 1 }
}
