# Draws assets/banner.svg: the colored, animated ASCII picture at the top of README.md.
#
#   powershell -File tools\make_banner.ps1
#
# The picture is plain monospace text, so it stays sharp at any size. Colors and motion are CSS inside the SVG.
$ErrorActionPreference = 'Stop'
$cols = 74; $cw = 9; $lh = 19; $padX = 26; $padY = 22
$cells = @{}
$script:rows = 0

function Set-Cells([int]$Row, [int]$Col, [string]$Text, [string]$Class = '', [string]$Style = '') {
    for ($i = 0; $i -lt $Text.Length; $i++) {
        $ch = $Text[$i]
        if ($ch -ne ' ') { $cells["$Row,$($Col + $i)"] = [pscustomobject]@{ Ch = $ch; Class = $Class; Style = $Style } }
    }
    if ($Row + 1 -gt $script:rows) { $script:rows = $Row + 1 }
}

function Get-Mix([string]$From, [string]$To, [double]$T) {
    $out = '#'
    foreach ($i in 1, 3, 5) {
        $a = [Convert]::ToInt32($From.Substring($i, 2), 16); $b = [Convert]::ToInt32($To.Substring($i, 2), 16)
        $out += '{0:x2}' -f [int][Math]::Round($a + ($b - $a) * $T)
    }
    $out
}

function Get-Gradient([double]$T) {
    if ($T -lt 0.5) { Get-Mix '#9b8cff' '#5cc8ff' ($T * 2) } else { Get-Mix '#5cc8ff' '#5ee6a8' (($T - 0.5) * 2) }
}

# A small fixed-seed generator, so the rock looks the same every time the script runs.
$script:seed = 7
function Get-Roll([int]$Below) {
    $script:seed = ($script:seed * 1103515245 + 12345) % 2147483648
    [int](([Math]::Floor($script:seed / 65536)) % $Below)
}

$ores = 'copper', 'gold', 'silver', 'amethyst', 'ruby', 'sapphire'
function Set-Rock([int]$Row, [int]$From, [int]$To) {
    for ($c = $From; $c -lt $To; $c++) {
        if ((Get-Roll 9) -eq 0) { Set-Cells $Row $c '*' $ores[(Get-Roll $ores.Count)] }
        else { Set-Cells $Row $c ([string]'#%&#%#'[(Get-Roll 6)]) 'rock' }
    }
}

# ---- wordmark: "auto drill" in the figlet "standard" font, colored left to right -----------
$wordmark = @(
    '             _               _      _ _ _ '
    '  __ _ _   _| |_ ___      __| |_ __(_) | |'
    ' / _` | | | | __/ _ \    / _` | ''__| | | |'
    '| (_| | |_| | || (_) |  | (_| | |  | | | |'
    ' \__,_|\__,_|\__\___/    \__,_|_|  |_|_|_|'
)
$width = ($wordmark | Measure-Object -Property Length -Maximum).Maximum
$left = [int](($cols - $width) / 2)
$r = 0
foreach ($line in $wordmark) {
    for ($i = 0; $i -lt $line.Length; $i++) {
        if ($line[$i] -ne ' ') { Set-Cells $r ($left + $i) ([string]$line[$i]) '' ('fill:' + (Get-Gradient ($i / ($width - 1)))) }
    }
    $r++
}
$r++
$tagline = 'a steam-powered drill tank for Terraria, with a hold that never fills'
Set-Cells $r ([int](($cols - $tagline.Length) / 2)) $tagline 'dim'
$r += 2

# ---- the drill at work ----------------------------------------------------------------------
$top = $r
Set-Rock $top 3 71
foreach ($i in 1..6) { Set-Rock ($top + $i) 48 71 }
Set-Rock ($top + 7) 3 71

# Body, seen from the side. The cargo slots fill one after another.
Set-Cells ($top + 2) 20 '.------------------.' 'frame'
Set-Cells ($top + 3) 20 '|' 'frame'
Set-Cells ($top + 4) 20 '|                  |' 'frame'
Set-Cells ($top + 5) 20 "'------------------'" 'frame'
Set-Cells ($top + 3) 39 '|' 'frame'
$slot = 0
foreach ($c in 22, 26, 30) { Set-Cells ($top + 3) $c '[#]' 'slot' ("animation-delay:{0:0.00}s" -f ($slot * 0.6)); $slot++ }
Set-Cells ($top + 3) 35 '(o)' 'led'
Set-Cells ($top + 4) 23 'endless  hold' 'dim'
foreach ($row in 3, 4) { Set-Cells ($top + $row) 40 '=' 'frame' }

# The bit: a three tile face, rippling as it turns.
$bit = @('|\', '| \', '|  \', '|  /', '| /', '|/')
for ($i = 0; $i -lt $bit.Count; $i++) { Set-Cells ($top + 1 + $i) 41 $bit[$i] 'bit' ("animation-delay:{0:0.00}s" -f ($i * 0.12)) }

# Spoil thrown off the face.
$spoil = @(@(1, 45, '.'), @(2, 46, '*'), @(3, 45, '*'), @(3, 47, '.'), @(4, 46, '.'), @(5, 45, '*'), @(6, 46, '.'))
$n = 0
foreach ($bitOfRock in $spoil) {
    Set-Cells ($top + $bitOfRock[0]) $bitOfRock[1] $bitOfRock[2] 'spark' ("animation-delay:{0:0.00}s" -f (($n * 0.37) % 1.3))
    $n++
}

# Treads on the tunnel floor.
Set-Cells ($top + 6) 21 '(o)(o)(o)(o)(o)(o)' 'tread'

# A stack on the boiler, and smoke that hangs in front of the rock above the tunnel.
Set-Cells ($top + 1) 24 '[]' 'frame'
$puffs = @(@(0, 24, 'O', 0), @(0, 22, 'o', 0.5), @(-1, 21, 'o', 1.0), @(-1, 19, '.', 1.5), @(0, 26, '.', 0.9))
foreach ($puff in $puffs) { Set-Cells ($top + $puff[0]) $puff[1] $puff[2] 'smoke' ("animation-delay:{0:0.0}s" -f $puff[3]) }

# The open tunnel behind.
Set-Cells ($top + 3) 4 '<- tunnel' 'dim'
$r = $top + 9

# ---- the slash band: a wave of color ripples across it --------------------------------------
foreach ($k in 0..2) {
    foreach ($c in 0..65) { Set-Cells ($r + $k) (4 + $c) '/' 'vent' ("animation-delay:{0:0.00}s" -f ($c * 0.05 + $k * 0.22)) }
}

# ---- write the SVG ---------------------------------------------------------------------------
$css = @'
text{font-family:"JetBrains Mono","SF Mono",ui-monospace,SFMono-Regular,Menlo,Consolas,"DejaVu Sans Mono","Liberation Mono",monospace;font-size:15px;white-space:pre;fill:#d3dce8}
.dim{fill:#7f8ea3}.frame{fill:#7a89a8}.rock{fill:#465871}
.copper{fill:#d98b5f}.gold{fill:#f2c85b}.silver{fill:#c9d3df}.amethyst{fill:#b58bff}.ruby{fill:#ff6b7d}.sapphire{fill:#5cc8ff}
.vent{fill:#3a4d66;animation:wave 2.8s ease-in-out infinite}
.led{fill:#5ee6a8;animation:breathe 4s ease-in-out infinite}
.slot{fill:#34506e;animation:fill 2.4s ease-in-out infinite}
.bit{fill:#8fa3bd;animation:spin .9s linear infinite}
.spark{fill:#f2c85b;animation:spark 1.3s ease-out infinite}
.tread{fill:#5d6f8a}
.smoke{fill:#d3dce8;animation:puff 2.6s ease-out infinite}
@keyframes wave{0%{fill:#3a4d66}14%{fill:#5cc8ff}34%{fill:#4a7cab}52%,100%{fill:#3a4d66}}
@keyframes breathe{0%,100%{fill:#2f8f69}50%{fill:#7dffc0}}
@keyframes fill{0%,100%{fill:#34506e}30%{fill:#5ee6a8}}
@keyframes spin{0%,100%{fill:#5d6f8a}50%{fill:#eef3fa}}
@keyframes spark{0%{opacity:1}70%,100%{opacity:0}}
@keyframes puff{0%{opacity:0}25%{opacity:.95}100%{opacity:0}}
@media (prefers-reduced-motion:reduce){.vent,.led,.slot,.bit,.spark,.smoke{animation:none}.vent{fill:#44597a}.slot{fill:#5ee6a8}}
'@

$w = $padX * 2 + $cols * $cw
$h = $padY * 2 + $script:rows * $lh
$lines = New-Object System.Collections.Generic.List[string]
for ($row = 0; $row -lt $script:rows; $row++) {
    $used = @(0..($cols - 1) | Where-Object { $cells.ContainsKey("$row,$_") })
    if (-not $used) { continue }
    $last = $used[-1]
    $text = New-Object System.Text.StringBuilder
    $run = ''; $key = $null
    for ($c = 0; $c -le $last + 1; $c++) {
        $cell = if ($c -le $last) { $cells["$row,$c"] }
        $next = if ($cell) { "$($cell.Class)|$($cell.Style)" } else { $key }
        if ($c -gt $last -or ($cell -and $next -ne $key -and $run.Length -gt 0)) {
            $escaped = [Security.SecurityElement]::Escape($run)
            if ($null -eq $key -or $key -eq '|') { $null = $text.Append($escaped) }
            else {
                $class, $style = $key.Split('|')
                $attributes = ''
                if ($class) { $attributes += " class=`"$class`"" }
                if ($style) { $attributes += " style=`"$style`"" }
                $null = $text.Append("<tspan$attributes>$escaped</tspan>")
            }
            $run = ''
        }
        if ($c -gt $last) { break }
        if ($cell) { $key = $next; $run += $cell.Ch } else { $run += ' ' }
    }
    $lines.Add(('<text x="{0}" y="{1}" textLength="{2}" lengthAdjust="spacing" xml:space="preserve">{3}</text>' -f $padX, ($padY + $row * $lh + 14), (($last + 1) * $cw), $text.ToString()))
}

$svg = @"
<svg xmlns="http://www.w3.org/2000/svg" width="$w" height="$h" viewBox="0 0 $w $h" role="img" aria-labelledby="t d">
<title id="t">Terraria Automated Drill</title>
<desc id="d">Colored ASCII art: the words auto drill above a drill tank on treads, smoke rising from its stack, whose turning bit cuts into ore-flecked rock while its cargo slots fill, over a rippling band of slashes.</desc>
<style>$css</style>
<rect width="$w" height="$h" rx="14" fill="#0f1822"/>
<rect x="0.5" y="0.5" width="$($w - 1)" height="$($h - 1)" rx="13.5" fill="none" stroke="#243447"/>
$($lines -join "`n")
</svg>
"@

$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'assets\banner.svg'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
[IO.File]::WriteAllText($out, $svg.Replace("`r`n", "`n") + "`n")
'wrote {0}  ({1}x{2}, {3} rows)' -f $out, $w, $h, $script:rows
