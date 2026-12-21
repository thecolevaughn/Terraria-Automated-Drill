# Draws every sprite in the mod. Run from anywhere:  powershell -File tools\make_sprites.ps1
# Art is laid out at half resolution and doubled, which gives Terraria's chunky 2x2 pixels.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$mod = Join-Path (Split-Path $PSScriptRoot -Parent) 'AutomatedDrill'

function New-Canvas([int]$w, [int]$h) { @{ W = $w; H = $h; P = New-Object 'string[]' ($w * $h) } }

function Set-Dot($c, [int]$x, [int]$y, [string]$color) {
    if ($x -ge 0 -and $y -ge 0 -and $x -lt $c.W -and $y -lt $c.H) { $c.P[$y * $c.W + $x] = $color }
}

function Get-Dot($c, [int]$x, [int]$y) {
    if ($x -ge 0 -and $y -ge 0 -and $x -lt $c.W -and $y -lt $c.H) { $c.P[$y * $c.W + $x] } else { $null }
}

function Add-Rect($c, [int]$x, [int]$y, [int]$w, [int]$h, [string]$color) {
    for ($j = $y; $j -lt $y + $h; $j++) { for ($i = $x; $i -lt $x + $w; $i++) { Set-Dot $c $i $j $color } }
}

# A one pixel dark rim around everything drawn so far.
function Add-Outline($c, [string]$color = '#1b1d2b') {
    $edge = New-Object System.Collections.Generic.List[int]
    for ($y = 0; $y -lt $c.H; $y++) {
        for ($x = 0; $x -lt $c.W; $x++) {
            if (Get-Dot $c $x $y) { continue }
            foreach ($d in @(@(-1, 0), @(1, 0), @(0, -1), @(0, 1))) {
                $n = Get-Dot $c ($x + $d[0]) ($y + $d[1])
                if ($n -and $n -ne $color) { $edge.Add($y * $c.W + $x); break }
            }
        }
    }
    foreach ($i in $edge) { $c.P[$i] = $color }
}

function Save-Sprite($frames, [string]$relative) {
    $w = $frames[0].W; $h = $frames[0].H
    $bmp = New-Object System.Drawing.Bitmap ($w * 2), ($h * 2 * $frames.Count)
    for ($f = 0; $f -lt $frames.Count; $f++) {
        for ($y = 0; $y -lt $h; $y++) {
            for ($x = 0; $x -lt $w; $x++) {
                $hex = Get-Dot $frames[$f] $x $y
                if (-not $hex) { continue }
                $color = [System.Drawing.ColorTranslator]::FromHtml($hex)
                foreach ($dy in 0, 1) { foreach ($dx in 0, 1) { $bmp.SetPixel($x * 2 + $dx, ($f * $h + $y) * 2 + $dy, $color) } }
            }
        }
    }
    $path = Join-Path $mod $relative
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    "  $relative"
}

# ---- hull ---------------------------------------------------------------------------------
function New-Body([int]$frame) {
    $c = New-Canvas 24 16
    Add-Rect $c 2 3 20 9 '#7c8aa5'
    Add-Rect $c 3 2 18 1 '#7c8aa5'
    Add-Rect $c 1 4 1 7 '#525d78'
    Add-Rect $c 3 3 17 1 '#b9c4da'
    Add-Rect $c 2 10 20 2 '#525d78'
    # hazard stripe
    for ($x = 2; $x -le 20; $x++) { $col = if ((($x + 1) % 4) -lt 2) { '#f2c14e' } else { '#2a2d3e' }; Set-Dot $c $x 10 $col }
    # mast and beacon
    Add-Rect $c 6 1 2 2 '#525d78'
    $beacon = if ($frame -lt 2) { '#ffdd66' } else { '#ff7a45' }
    Add-Rect $c 6 0 2 1 $beacon
    # cockpit glass
    Add-Rect $c 13 4 6 5 '#2f6f9f'
    Add-Rect $c 14 4 4 4 '#5cc8ff'
    Add-Rect $c 14 4 2 1 '#d8f6ff'
    Set-Dot $c 14 5 '#d8f6ff'
    # core vent with a travelling glow
    Add-Rect $c 3 5 8 4 '#2a2d3e'
    for ($i = 0; $i -lt 4; $i++) {
        $col = if ($i -eq $frame) { '#5ee6a8' } else { '#2f6d5a' }
        Add-Rect $c (4 + $i * 2) 6 1 2 $col
    }
    # front mount
    Add-Rect $c 20 4 3 6 '#3c4258'
    Set-Dot $c 21 5 '#b9c4da'; Set-Dot $c 21 8 '#b9c4da'
    # thruster nozzles
    Add-Rect $c 4 12 5 1 '#3c4258'; Add-Rect $c 5 13 3 1 '#3c4258'
    Add-Rect $c 14 12 5 1 '#3c4258'; Add-Rect $c 15 13 3 1 '#3c4258'
    Add-Outline $c
    $c
}

function New-Thruster([int]$frame) {
    $c = New-Canvas 24 5
    $lengths = 3, 5, 4, 2
    foreach ($nozzle in 5, 15) {
        $len = $lengths[($frame + [int]($nozzle -eq 15) * 2) % 4]
        for ($y = 0; $y -lt $len; $y++) {
            $outer = if ($y -lt 2) { '#5cc8ff' } else { '#3b7fd0' }
            $width = if ($y -lt 3) { 3 } else { 1 }
            Add-Rect $c ($nozzle + [int]((3 - $width) / 2)) $y $width 1 $outer
        }
        Set-Dot $c ($nozzle + 1) 0 '#ffffff'
        if ($len -gt 2) { Set-Dot $c ($nozzle + 1) 1 '#d8f6ff' }
    }
    $c
}

# ---- bits ---------------------------------------------------------------------------------
# One drill cone pointing right, with a thread that appears to turn as $frame advances.
function Add-Cone($c, [int]$x0, [int]$mid2, [int]$half, [int]$length, [int]$frame, $pal) {
    for ($i = 0; $i -lt $length; $i++) {
        $reach = [Math]::Max(1, [int][Math]::Round($half * (1 - $i / [double]$length)))
        $top = [int][Math]::Floor($mid2 / 2.0) - $reach
        $bottom = [int][Math]::Ceiling($mid2 / 2.0) + $reach - 1
        for ($y = $top; $y -le $bottom; $y++) {
            $thread = (($i * 2 + $y - $frame * 2) % 8 + 8) % 8
            $rel = ($y - $top) / [double][Math]::Max(1, $bottom - $top)
            $col = if ($rel -lt 0.3) { $pal.Light } elseif ($rel -gt 0.72) { $pal.Dark } else { $pal.Mid }
            if ($thread -lt 2) { $col = $pal.Thread } elseif ($thread -eq 2) { $col = $pal.Light }
            Set-Dot $c ($x0 + $i) $y $col
        }
    }
}

$palettes = @{
    Standard  = @{ Light = '#e8edf7'; Mid = '#a9b4c9'; Dark = '#6c7690'; Thread = '#4a5269'; Collar = '#f2c14e' }
    Wide      = @{ Light = '#d6c2ff'; Mid = '#9b8cff'; Dark = '#6457b8'; Thread = '#3f357d'; Collar = '#b9c4da' }
    Precision = @{ Light = '#e6fdff'; Mid = '#7fe3ee'; Dark = '#3a9db5'; Thread = '#21627a'; Collar = '#e8edf7' }
    Advanced  = @{ Light = '#ffd27a'; Mid = '#ff7a45'; Dark = '#b8352e'; Thread = '#5e1c24'; Collar = '#8f6bd6' }
}

function New-Bit([string]$kind, [int]$frame) {
    $pal = $palettes[$kind]
    switch ($kind) {
        'Standard' {
            $c = New-Canvas 13 24
            Add-Rect $c 0 6 3 12 $pal.Collar
            Add-Cone $c 3 24 9 10 $frame $pal
        }
        'Wide' {
            $c = New-Canvas 13 40
            Add-Rect $c 0 3 2 34 $pal.Collar
            foreach ($center in 7, 20, 33) { Add-Cone $c 2 ($center * 2) 6 10 $frame $pal }
        }
        'Precision' {
            $c = New-Canvas 14 16
            Add-Rect $c 0 4 3 8 $pal.Collar
            Add-Cone $c 3 16 4 11 $frame $pal
        }
        'Advanced' {
            $c = New-Canvas 14 24
            Add-Rect $c 0 4 3 16 $pal.Collar
            Add-Cone $c 3 24 10 11 $frame $pal
            # saw teeth on the leading edges, stepping with the spin
            foreach ($i in 0, 1, 2) {
                $x = 3 + (($i * 3 + $frame) % 8)
                $reach = [Math]::Max(1, [int][Math]::Round(10 * (1 - ($x - 3) / 11.0)))
                Set-Dot $c $x (11 - $reach) $pal.Light
                Set-Dot $c $x (12 + $reach) $pal.Light
            }
        }
    }
    Add-Outline $c
    $c
}

# ---- item icons ---------------------------------------------------------------------------
function New-HeadIcon([string]$kind) {
    $pal = $palettes[$kind]
    $c = New-Canvas 14 14
    switch ($kind) {
        'Wide' {
            Add-Rect $c 1 1 2 12 $pal.Collar
            foreach ($center in 3, 7, 11) { Add-Cone $c 3 ($center * 2) 2 9 0 $pal }
        }
        'Precision' { Add-Rect $c 1 4 3 6 $pal.Collar; Add-Cone $c 4 14 3 9 0 $pal }
        default { Add-Rect $c 1 2 3 10 $pal.Collar; Add-Cone $c 4 14 6 9 0 $pal }
    }
    Add-Outline $c
    $c
}

function New-DrillIcon {
    $c = New-Canvas 16 16
    Add-Rect $c 1 5 9 6 '#7c8aa5'
    Add-Rect $c 2 5 7 1 '#b9c4da'
    Add-Rect $c 1 10 9 1 '#f2c14e'
    Add-Rect $c 5 6 3 3 '#5cc8ff'
    Set-Dot $c 5 6 '#d8f6ff'
    Add-Rect $c 3 3 1 2 '#525d78'; Set-Dot $c 3 2 '#ffdd66'
    Add-Rect $c 2 11 2 1 '#3c4258'; Add-Rect $c 7 11 2 1 '#3c4258'
    Set-Dot $c 2 13 '#5cc8ff'; Set-Dot $c 3 12 '#5cc8ff'; Set-Dot $c 7 12 '#5cc8ff'; Set-Dot $c 8 13 '#5cc8ff'
    Add-Rect $c 10 5 1 6 '#f2c14e'
    Add-Cone $c 11 16 3 4 0 $palettes.Standard
    Add-Outline $c
    $c
}

# ---- mod icon: the drill at work in a tunnel ----------------------------------------------
function New-ModIcon {
    $c = New-Canvas 40 40
    $rng = New-Object System.Random 7
    for ($y = 0; $y -lt 40; $y++) {
        for ($x = 0; $x -lt 40; $x++) {
            $n = $rng.Next(10)
            $col = if ($y -lt 11 -or $y -gt 30) { if ($n -lt 2) { '#6d4a35' } elseif ($n -lt 3) { '#9a6d4a' } else { '#855c41' } } elseif ($x -gt 33) { if ($n -lt 3) { '#5b5f6e' } else { '#737888' } } else { '#2b2028' }
            Set-Dot $c $x $y $col
        }
    }
    foreach ($ore in @(@(5, 5), @(19, 3), @(31, 7), @(12, 35), @(29, 34), @(36, 17), @(37, 25))) { Add-Rect $c $ore[0] $ore[1] 2 2 '#ffd24a'; Set-Dot $c $ore[0] $ore[1] '#fff3b0' }
    $body = New-Body 1
    $bit = New-Bit 'Standard' 1
    $flame = New-Thruster 1
    for ($y = 0; $y -lt 5; $y++) { for ($x = 0; $x -lt 24; $x++) { $p = Get-Dot $flame $x $y; if ($p) { Set-Dot $c ($x + 1) ($y + 27) $p } } }
    for ($y = 0; $y -lt 16; $y++) { for ($x = 0; $x -lt 24; $x++) { $p = Get-Dot $body $x $y; if ($p) { Set-Dot $c ($x + 1) ($y + 14) $p } } }
    for ($y = 0; $y -lt 24; $y++) { for ($x = 0; $x -lt 13; $x++) { $p = Get-Dot $bit $x $y; if ($p) { Set-Dot $c ($x + 23) ($y + 8) $p } } }
    $c
}

'sprites written:'
Save-Sprite @(0..3 | ForEach-Object { New-Body $_ }) 'Assets\DrillBody.png'
Save-Sprite @(0..3 | ForEach-Object { New-Thruster $_ }) 'Assets\Thruster.png'
foreach ($kind in 'Standard', 'Wide', 'Precision', 'Advanced') {
    Save-Sprite @(0..3 | ForEach-Object { New-Bit $kind $_ }) "Content\Items\Heads\${kind}Head_Bit.png"
    Save-Sprite @(, (New-HeadIcon $kind)) "Content\Items\Heads\${kind}Head.png"
}
Save-Sprite @(, (New-DrillIcon)) 'Content\Items\DrillItem.png'
Save-Sprite @(, (New-ModIcon)) 'icon.png'
