<#
.SYNOPSIS
  One unattended Hourglass self-test round in the r2modman TEST profile.

.DESCRIPTION
  1. Refuses if the game is running.
  2. Copies ONLY the built Hourglass plugin files (bin\Release\SpellBrigadeHourglassMage.dll and the mod assets the
     csproj packages) into the TEST profile's plugins\SpellBrigadeHourglassMage folder. Build first:
       dotnet build src\SpellBrigadeHourglassMage -c Release
  3. Arms the Hourglass config only (com.stefanws0.spellbrigadehourglassmage.cfg): Debug.VisualSelfTest = true,
     Debug.SelfTestAutoRun = true, Debug.SelfTestScope = -Scope, and Wound.PopMinTicks when -PopMinTicks is given.
     The self-test switches VisualSelfTest back off when it finishes.
  4. Launches the game with the TEST profile (the BepInEx doorstop arguments r2modman uses) and waits for it to exit;
     after -TimeoutSeconds it closes the game process it started, and only that one.
  5. Prints the deployed DLL's md5, whether the Test Kit config is unchanged, and the new selftest folder.
  It never writes the Test Kit config or anything outside the Hourglass plugin folder and the Hourglass config, except
  the shared launch lock C:\Users\stefa\Documents\SpellBrigadeMods\game.lock (owner, profile, start, pid, gamepid): it
  waits while another live owner holds it, then holds it for the WHOLE script run (pid = this script's PID, so the lock
  never goes stale while a game restarts) and deletes it in a finally.
  It only watches and closes the process it launched, or a TheSpellBrigade started within 8 s of that launch while it
  holds the lock (Steam restarting the exe); never a game someone else started.
  The config is armed right before the launch and disarmed in a finally (VisualSelfTest, SelfTestAutoRun off, the
  balance keys and PopMinTicks put back), also after a timeout or an abort, so TEST is never left armed.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\selftest-round.ps1 -Scope WoundOnly
#>
param(
    [ValidateSet('WoundOnly', 'Soak', 'TickProcs', 'LastGrainOnly', 'Full')]
    [string]$Scope = 'WoundOnly',
    [ValidateRange(0, 100)]
    [int]$PopMinTicks = -1,
    [ValidateRange(60, 7200)]
    [int]$TimeoutSeconds = 600,
    # balance rounds: play as a vanilla wizard (-1 = Horatio), start at a party level, a longer in-mod watchdog
    [ValidateRange(-1, 99)]
    [int]$Character = -1,
    [ValidateRange(0, 40)]
    [int]$StartLevel = 0,
    [ValidateRange(2, 120)]
    [int]$WatchdogMinutes = 4,
    # balance: Soak against one enemy (the others despawned) instead of the Test Kit's horde
    [switch]$SingleTarget,
    # balance: the vanilla wizard's skin (a SkinId; -1 = the save's). StarMage's default skin 32 starts with Starfall.
    [ValidateRange(-1, 9999)]
    [int]$Skin = -1,
    # balance: Borrowed Time red upgrades for the soak, e.g. '205' (Chain) or '205,207'
    [string]$Grants = '',
    # balance (Test Kit 0.3.24+): red variants for the starting attack, e.g. 'ExtraProjectile=2|Pierce=1'; a leading '~'
    # grants them only after the first control window (that window is the no-reds reference)
    [string]$Variants = '',
    # visual: 16 full-screen captures 0.25 s apart 20 s into the soak, plus split-bolt close-ups (Debug.SelfTestBurstCaptures)
    [switch]$BurstCaptures,
    # visual: Borrowed Time's icon (Fire, Ice, Fire+Lightning) in the HUD slot, a level-up card, the red and infusion stores (Debug.SelfTestIconCaptures)
    [switch]$IconCaptures,
    # visual: 0.9.29 release checks: Earth Last Grain close-ups, a second bubble, the cheat-death save (Debug.SelfTestReleaseCheck)
    [switch]$ReleaseCheck,
    # skins: the skin tour instead of the self-test (Debug.SkinCaptureTour, e.g. 'outfit'): walks in from the menus, captures, quits
    [string]$SkinTour = '',
    # tuning that STAYS (not put back): Hourglass config values, e.g. 'PopFactor=2;SplitScale=0.4' (set under the lock, game closed)
    [string]$Set = '',
    # balance: every element and pair for 25 s each in one soak (Debug.SelfTestMatrix)
    [switch]$Matrix,
    [string]$MatrixElements = '',
    [ValidateRange(1, 10)]
    [int]$MatrixPasses = 2
)

$ErrorActionPreference = 'Stop'
$Repo = Split-Path -Parent $PSScriptRoot
$ProfileDir = Join-Path $env:APPDATA 'r2modmanPlus-local\TheSpellBrigade\profiles\test'
$BepInEx = Join-Path $ProfileDir 'BepInEx'
$Plugin = Join-Path $BepInEx 'plugins\SpellBrigadeHourglassMage'
$Cfg = Join-Path $BepInEx 'config\com.stefanws0.spellbrigadehourglassmage.cfg'
$Kit = Join-Path $BepInEx 'config\com.stefanws0.spellbrigadetestkit.cfg'
$Captures = Join-Path $BepInEx 'HourglassCaptures'
$Game = 'C:\Program Files (x86)\Steam\steamapps\common\The Spell Brigade\TheSpellBrigade.exe'
$AppId = '2904000'

function Get-Md5([string]$Path) { if (Test-Path $Path) { (Get-FileHash -Algorithm MD5 $Path).Hash.ToLower() } else { 'missing' } }

# 0. the shared launch queue (all threads using the game on this PC): wait while another owner holds the lock with a
#    live PID (30 s polls, up to 15 min); a lock whose PID is gone is stale. Then take it until the game has exited.
$Lock = 'C:\Users\stefa\Documents\SpellBrigadeMods\game.lock'
function Get-LockPid {
    if (-not (Test-Path $Lock)) { return $null }
    # either format the threads write: pid=123 or JSON "pid": 123
    $line = Select-String -Path $Lock -Pattern '^\s*"?pid"?\s*[=:]\s*(\d+)' | Select-Object -First 1
    if ($line) { return [int]$line.Matches[0].Groups[1].Value } else { return $null }
}
$script:gamePid = 0
function Write-Lock {
    $dir = Split-Path -Parent $Lock
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
    # pid = this script (alive for the whole round, so the lock can't go stale while the game restarts); gamepid = its game
    $body = "owner=Hourglass`r`nprofile=TEST`r`nstart=$($lockStart.ToString('s'))`r`npid=$PID`r`ngamepid=$($script:gamePid)`r`n"
    [IO.File]::WriteAllText($Lock, $body, (New-Object Text.UTF8Encoding($false)))
}
function Test-LockOurs { return (Get-LockPid) -eq $PID }
$waitUntil = (Get-Date).AddMinutes(15)
while ($true) {
    $lp = Get-LockPid
    if ($null -eq $lp -or -not (Get-Process -Id $lp -ErrorAction SilentlyContinue)) { break }
    if ((Get-Date) -ge $waitUntil) { Write-Output "ABORT: the game lock is still held (pid $lp) after 15 min."; exit 3 }
    Write-Output "Waiting for the game lock (held by pid $lp)."
    Start-Sleep -Seconds 30
}
$lockStart = Get-Date
Write-Lock
$armedKeys = @{}   # key -> (section, value before arming), put back in the finally
$started = $null
$ids = @()
try {

# 1. the game must be closed
if (Get-Process -Name 'TheSpellBrigade' -ErrorAction SilentlyContinue) { Write-Output 'ABORT: The Spell Brigade is running.'; exit 2 }
if (-not (Test-Path $Plugin)) { Write-Output "ABORT: no Hourglass folder in the TEST profile ($Plugin)."; exit 2 }
$kitBefore = Get-Md5 $Kit

# 2. the built plugin files only
$dll = Join-Path $Repo 'src\SpellBrigadeHourglassMage\bin\Release\SpellBrigadeHourglassMage.dll'
if (-not (Test-Path $dll)) { Write-Output "ABORT: not built ($dll)."; exit 2 }
$assets = Join-Path $Repo 'assets'
$files = @(Get-Item $dll)
foreach ($pattern in '*.hgm', '*.hga', '*.png', '*.bundle') { $files += Get-ChildItem -Path $assets -Filter $pattern -File }
foreach ($name in 'PocketWatchHands.json', 'CandleFlame.json', 'CuckooHands.json', 'CuckooBird.json') { $files += Get-Item (Join-Path $assets $name) }
foreach ($f in $files) { Copy-Item -LiteralPath $f.FullName -Destination $Plugin -Force }
Write-Output ("Copied {0} Hourglass files; DLL md5 built {1}, deployed {2}." -f $files.Count, (Get-Md5 $dll), (Get-Md5 (Join-Path $Plugin 'SpellBrigadeHourglassMage.dll')))

# 3. arm the Hourglass config right before the launch (UTF-8 without BOM, as BepInEx writes it)
function Get-Key([string]$t, [string]$key) {
    $m = [regex]::Match($t, "(?m)^$([regex]::Escape($key)) = (.*?)\r?$")
    if ($m.Success) { return $m.Groups[1].Value } else { return $null }
}
$text = [IO.File]::ReadAllText($Cfg)
function Set-Key([string]$t, [string]$section, [string]$key, [string]$value) {
    if (-not $armedKeys.ContainsKey($key)) { $armedKeys[$key] = @($section, (Get-Key $t $key)) }
    $rx = "(?m)^$([regex]::Escape($key)) = .*$"
    if ($t -match $rx) { return [regex]::Replace($t, $rx, "$key = $value") }
    $hdr = "[$section]"
    $i = $t.IndexOf($hdr)
    if ($i -lt 0) { return $t + "`r`n$hdr`r`n$key = $value`r`n" }
    $j = $i + $hdr.Length
    return $t.Substring(0, $j) + "`r`n$key = $value" + $t.Substring($j)
}
$text = Set-Key $text 'Debug' 'VisualSelfTest' 'true'
$text = Set-Key $text 'Debug' 'SelfTestAutoRun' 'true'
$text = Set-Key $text 'Debug' 'SelfTestScope' $Scope
$text = Set-Key $text 'Debug' 'SelfTestWatchdogMinutes' "$WatchdogMinutes"  # the mod quits its own game after this
$text = Set-Key $text 'Debug' 'SelfTestCharacter' "$Character"
$text = Set-Key $text 'Debug' 'SelfTestStartLevel' "$StartLevel" 
$text = Set-Key $text 'Debug' 'SelfTestSkin' "$Skin"
$text = Set-Key $text 'Debug' 'SelfTestGrants' "$Grants"
$text = Set-Key $text 'Debug' 'SelfTestVariants' "$Variants"
$text = Set-Key $text 'Debug' 'SelfTestBurstCaptures' ($(if ($BurstCaptures) { 'true' } else { 'false' }))
$text = Set-Key $text 'Debug' 'SelfTestIconCaptures' ($(if ($IconCaptures) { 'true' } else { 'false' }))
$text = Set-Key $text 'Debug' 'SelfTestReleaseCheck' ($(if ($ReleaseCheck) { 'true' } else { 'false' }))
$text = Set-Key $text 'Debug' 'SkinCaptureTour' "$SkinTour"
if ($SkinTour) { $text = Set-Key $text 'Debug' 'VisualSelfTest' 'false'; $text = Set-Key $text 'Debug' 'SelfTestAutoRun' 'false' }
$text = Set-Key $text 'Debug' 'SelfTestMatrix' ($(if ($Matrix) { 'true' } else { 'false' }))
$text = Set-Key $text 'Debug' 'SelfTestMatrixElements' "$MatrixElements"
$text = Set-Key $text 'Debug' 'SelfTestMatrixPasses' "$MatrixPasses"
$text = Set-Key $text 'Debug' 'SelfTestSingleTarget' ($(if ($SingleTarget) { 'true' } else { 'false' }))
# pairs split on '|' (or ';' when no '|' is given); the value may itself hold '=' and ';' (e.g. ElementDamageScale)
foreach ($pair in ($(if ($Set.Contains('|')) { $Set -split '\|' } else { $Set -split ';' }))) {
    if ($pair -notmatch '^\s*([A-Za-z]+)\s*=\s*(.+?)\s*$') { continue }
    $k = $Matches[1]; $v = $Matches[2]
    $rxk = "(?m)^$([regex]::Escape($k)) = .*$"
    if ($text -match $rxk) { $text = [regex]::Replace($text, $rxk, "$k = $v"); Write-Output "Set (stays): $k = $v" } else { Write-Output "Set: no key '$k' in the Hourglass config; skipped." }
}
if ($PopMinTicks -ge 0) { $text = Set-Key $text 'BorrowedTime.Wound' 'PopMinTicks' "$PopMinTicks" }
[IO.File]::WriteAllText($Cfg, $text, (New-Object Text.UTF8Encoding($false)))
Write-Output ("Armed: " + ((Select-String -Path $Cfg -Pattern '^(VisualSelfTest|SelfTestAutoRun|SelfTestScope|SelfTestWatchdogMinutes|SelfTestCharacter|SelfTestStartLevel|PopMinTicks) = ').Line -join ', '))

# 4. launch with the TEST profile and wait
$started = Get-Date
$env:SteamAppId = $AppId
$env:SteamGameId = $AppId
$target = Join-Path $BepInEx 'core\BepInEx.Unity.IL2CPP.dll'
# the primary monitor, a fixed 1600x900 window (a test game on the second, vertical monitor got stuck)
$proc = Start-Process -FilePath $Game -ArgumentList @('--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$target`"",
    '-monitor', '1', '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900') -PassThru
Write-Output "Launched the game (pid $($proc.Id))."
$script:gamePid = $proc.Id
Write-Lock
$deadline = $started.AddSeconds($TimeoutSeconds)
$ids = @($proc.Id)
# a stuck game: Hourglass logs a heartbeat at least every 15 s from the menus on; if its log lines stop for 120 s
# (after the first 60 s of loading), the round closes its own game
$Log = Join-Path $BepInEx 'LogOutput.log'
$lastCount = -1; $lastChange = Get-Date
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 5
    $count = 0
    try { $count = @(Select-String -Path $Log -Pattern '\[(Info|Warning|Error|Message) *:SpellBrigadeHourglassMage\]' -ErrorAction Stop).Count } catch { }
    if ($count -ne $lastCount) { $lastCount = $count; $lastChange = Get-Date }
    elseif (((Get-Date) - $started).TotalSeconds -gt 60 -and ((Get-Date) - $lastChange).TotalSeconds -gt 120) {
        Write-Output "SILENT: no Hourglass log line for 120 s: closing the game this round started."
        break
    }
    # Steam may restart the exe it was handed: only a process started within 8 s of OUR launch, while we hold the lock,
    # is that restart. Anything later is someone else's game: never adopted, never closed.
    if (Test-LockOurs) {
        $restart = @(Get-Process -Name 'TheSpellBrigade' -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -ge $started.AddSeconds(-1) -and $_.StartTime -le $started.AddSeconds(8) })
        foreach ($p in $restart) { if ($ids -notcontains $p.Id) { $ids += $p.Id; $script:gamePid = $p.Id; Write-Lock; Write-Output "Steam restarted the game (pid $($p.Id))." } }
    }
    $alive = @(Get-Process -Id $ids -ErrorAction SilentlyContinue)
    if ($alive.Count -eq 0 -and ((Get-Date) - $started).TotalSeconds -gt 30) { break }
}
$left = @(Get-Process -Id $ids -ErrorAction SilentlyContinue)
if ($left.Count -gt 0) {
    Write-Output "TIMEOUT after $TimeoutSeconds s: closing the game this round started."
    foreach ($p in $left) { $null = $p.CloseMainWindow() }
    Start-Sleep -Seconds 10
    Get-Process -Id $ids -ErrorAction SilentlyContinue | Stop-Process -Force
}
Write-Output ("Game closed after {0:0} s." -f ((Get-Date) - $started).TotalSeconds)
# keep this round's log before another thread's game in the same profile overwrites it
$keep = Join-Path $Captures ("round_{0:yyyyMMdd_HHmmss}.log" -f $started)
try { if (-not (Test-Path $Captures)) { New-Item -ItemType Directory -Path $Captures | Out-Null }; Copy-Item -LiteralPath $Log -Destination $keep -Force; Write-Output "Round log: $keep" } catch { Write-Output "Round log not kept ($($_.Exception.Message))." }
# and the Test Kit's damage log of this round (balance rounds), read-only copy
$dmg = Join-Path $BepInEx 'SpellBrigadeTestKit-damage.log'
if ((Test-Path $dmg) -and (Get-Item $dmg).LastWriteTime -ge $started) {
    $keepDmg = Join-Path $Captures ("round_{0:yyyyMMdd_HHmmss}_damage.log" -f $started)
    Copy-Item -LiteralPath $dmg -Destination $keepDmg -Force; Write-Output "Damage log: $keepDmg"
}
}
finally {
    # disarm (also after a timeout, a kill of the game or an abort): self-test off, the balance keys and PopMinTicks back
    try {
        if ($armedKeys.Count -gt 0) {
            $t = [IO.File]::ReadAllText($Cfg)
            foreach ($k in @($armedKeys.Keys)) {
                $before = $armedKeys[$k][1]
                $defaults = @{ 'SelfTestMatrixElements' = ''; 'SelfTestMatrixPasses' = '2'; 'SelfTestMatrix' = 'false'; 'SelfTestGrants' = ''; 'SelfTestVariants' = ''; 'SelfTestBurstCaptures' = 'false'; 'SelfTestIconCaptures' = 'false'; 'SelfTestReleaseCheck' = 'false'; 'SkinCaptureTour' = ''; 'SelfTestSkin' = '-1'; 'SelfTestSingleTarget' = 'false'; 'SelfTestCharacter' = '-1'; 'SelfTestStartLevel' = '0' }
                $v = if ($k -in 'VisualSelfTest', 'SelfTestAutoRun') { 'false' } elseif ($null -ne $before) { $before } elseif ($defaults.ContainsKey($k)) { $defaults[$k] } else { $null }
                if ($null -ne $v) { $t = [regex]::Replace($t, "(?m)^$([regex]::Escape($k)) = .*$", "$k = $v") }
            }
            [IO.File]::WriteAllText($Cfg, $t, (New-Object Text.UTF8Encoding($false)))
            Write-Output ("Disarmed: " + ((Select-String -Path $Cfg -Pattern '^(VisualSelfTest|SelfTestAutoRun|SelfTestScope|SelfTestCharacter|SelfTestStartLevel|PopMinTicks) = ').Line -join ', '))
        }
    } catch { Write-Output "WARNING: could not disarm the Hourglass config ($($_.Exception.Message))." }
    if (Test-LockOurs) { Remove-Item $Lock -ErrorAction SilentlyContinue; Write-Output 'Game lock released.' }
}

# 5. results
if ((Get-Md5 $Kit) -eq $kitBefore) { Write-Output 'Test Kit config unchanged.' } else { Write-Output 'WARNING: the Test Kit config changed during the run (the game or the Test Kit wrote it).' }
$new = Get-ChildItem -Path $Captures -Directory -Filter 'selftest_*' -ErrorAction SilentlyContinue | Where-Object { $_.CreationTime -ge $started } | Sort-Object CreationTime | Select-Object -Last 1
if ($new) { Write-Output "Selftest folder: $($new.FullName)" } else { Write-Output 'Selftest folder: none created this round.' }
