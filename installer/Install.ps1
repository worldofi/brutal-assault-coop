# Installs Brutal Assault Co-op into a Medal of Honor: Allied Assault folder.
# The original game files are only read. Everything new goes into the "BrutalCoop" folder and four launchers.
param([string]$GameDir = '', [switch]$NoShortcuts, [switch]$Quiet)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
function Finish([int]$code) { if (-not $Quiet) { Read-Host 'Press Enter to close' | Out-Null }; exit $code }
function Is-Game([string]$d) { $d -and (Test-Path -LiteralPath (Join-Path $d 'main')) -and @(Get-ChildItem -LiteralPath (Join-Path $d 'main') -Filter 'pak0.pk3' -ErrorAction SilentlyContinue).Count }

try {
    Write-Host ''
    Write-Host 'Brutal Assault Co-op - installer' -ForegroundColor Cyan
    Write-Host ''
    if (-not $GameDir) {
        foreach ($d in (Split-Path -Parent $here), (Split-Path -Parent (Split-Path -Parent $here))) { if (Is-Game $d) { $GameDir = $d; break } }
    }
    while (-not (Is-Game $GameDir)) {
        if ($Quiet) { throw "There is no game in '$GameDir' (no main\pak0.pk3)." }
        $GameDir = (Read-Host 'Folder of the game (the one with "main" in it)').Trim('"', ' ')
    }
    $GameDir = (Resolve-Path -LiteralPath $GameDir).ProviderPath.TrimEnd('\')
    $root = Join-Path $GameDir 'BrutalCoop'
    if (@(Get-Process openmohaa -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$root\*" }).Count) { throw 'The game is running. Close it first.' }
    $bin = Join-Path $here 'bin'
    if (-not (Test-Path -LiteralPath (Join-Path $bin 'openmohaa.exe'))) { throw 'installer\bin\openmohaa.exe is missing. Download the release, or build the engine first (see README.md).' }

    Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem
    Add-Type -Path (Join-Path $here 'Builder.cs'), (Join-Path $here 'Textures.cs') -ReferencedAssemblies System.Core, System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem

    Write-Host "Game folder: $GameDir"
    Write-Host 'Reading the archives...'
    $n = [BrutalBuilder]::Scan($GameDir)
    Write-Host "  $n files"
    foreach ($l in [BrutalBuilder]::Log) { Write-Host "  $l" -ForegroundColor DarkYellow }

    $extras = @([BrutalBuilder]::Extras($GameDir, (Join-Path $here 'data')))
    if ($extras.Count) {
        Write-Host ''
        Write-Host 'Other mods found. This mod was made without them:' -ForegroundColor Yellow
        foreach ($x in $extras) {
            $p = $x -split '\|'
            if ([int]$p[1]) { Write-Host "  MAY CAUSE TROUBLE  $($p[0]) - changes $($p[1]) scripts, models or animations, for example $($p[3])" -ForegroundColor Yellow }
            else { Write-Host "  probably harmless  $($p[0])" }
        }
        Write-Host '  If aiming, reloading or a mission goes wrong, move those that may cause trouble out of the game folder and run the installer again.'
        Write-Host '  In co-op, everybody should have the same mods.'
        Write-Host ''
    }

    $needs = @{ GAME = 'the original game or its expansion'; HRRTM = 'HiRes Realism Mod v1.01 (HRRTM)'; HZM = 'HaZardModding Co-op Mod'; LOCKNLOAD = "Lock 'n Load"; IRONSIGHTS = 'the Iron Sights mods' }
    $sets = @(
        @{ Data = 'aa_compat', 'aa_characters', 'aa_weapons', 'aa_reloads', 'aa_textures'; Name = 'Allied Assault'; Dir = 'main' },
        @{ Data = , 'breakthrough'; Name = 'Breakthrough'; Dir = 'maintt' },
        @{ Data = , 'spearhead'; Name = 'Spearhead'; Dir = 'mainta' },
        @{ Data = , 'coop_aa_breakthrough'; Name = 'Co-op: Allied Assault and Breakthrough'; Dir = 'maintt' },
        @{ Data = , 'coop_spearhead'; Name = 'Co-op: Spearhead'; Dir = 'mainta' })
    $ready = @()
    foreach ($s in $sets) {
        if (-not (Test-Path -LiteralPath (Join-Path $GameDir $s.Dir))) { Write-Host "$($s.Name): skipped, there is no $($s.Dir) folder." -ForegroundColor DarkYellow; continue }
        $miss = @(foreach ($d in $s.Data) { [BrutalBuilder]::Missing((Join-Path $here "data\$d.txt")) }) | Select-Object -Unique
        if (@($miss).Count) {
            Write-Host "$($s.Name): $(@($miss).Count) files are missing or of another version." -ForegroundColor Yellow
            $miss | Group-Object { ($_ -split ' ')[0] } | ForEach-Object { Write-Host "    $($_.Count) from $($needs[$_.Name]), for example $((($_.Group[0]) -split ' ', 2)[1])" -ForegroundColor Yellow }
            continue
        }
        $ready += $s
    }
    if (-not @($ready | Where-Object { $_.Dir -eq 'main' }).Count) { throw 'Allied Assault itself could not be prepared. See the list above and README.md, "What you need".' }

    foreach ($d in 'bin', 'profile\main', 'profile-coop\main') { New-Item -ItemType Directory -Force -Path (Join-Path $root $d) | Out-Null }
    Copy-Item -Path (Join-Path $bin '*') -Destination (Join-Path $root 'bin') -Recurse -Force
    foreach ($d in 'profile\main', 'profile-coop\main') { Copy-Item -Path (Join-Path $here 'assets\*.pk3') -Destination (Join-Path $root $d) -Force }
    Write-Host 'Making the textures and packs. This takes a minute or two.'
    foreach ($s in $ready) {
        Write-Host "Preparing $($s.Name)..."
        foreach ($d in $s.Data) { $c = [BrutalBuilder]::Build((Join-Path $here "data\$d.txt"), $root); Write-Host "  $d`: $c files" }
    }
    Copy-Item -Path (Join-Path $root 'profile\main\zzz_brutal_*.pk3') -Destination (Join-Path $root 'profile-coop\main') -Force

    $names = @('Brutal Assault')
    if (@($ready | Where-Object { $_.Name -eq 'Breakthrough' }).Count) { $names += 'Brutal Breakthrough' }
    if (@($ready | Where-Object { $_.Name -eq 'Spearhead' }).Count) { $names += 'Brutal Spearhead' }
    if (@($ready | Where-Object { $_.Name -like 'Co-op*' }).Count) { $names += 'Brutal Co-op' }
    foreach ($x in $names) {
        Copy-Item -LiteralPath (Join-Path $here "launchers\$x.cmd") -Destination $GameDir -Force
        if (-not $NoShortcuts) {
            $sh = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) "$x.lnk"))
            $sh.TargetPath = Join-Path $GameDir "$x.cmd"; $sh.WorkingDirectory = $GameDir; $sh.IconLocation = (Join-Path $root 'bin\openmohaa.exe') + ',0'; $sh.Save()
        }
    }
    Write-Host ''
    Write-Host "Done. Start the game with: $($names -join ', ')" -ForegroundColor Green
    Write-Host "To uninstall, delete the BrutalCoop folder (your saves are in it) and these launchers."
    Finish 0
} catch {
    Write-Host ''
    Write-Host "Installation failed: $($_.Exception.Message)" -ForegroundColor Red
    Finish 1
}
