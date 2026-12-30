# Brutal Assault Co-op

An unofficial fan mod for **Medal of Honor: Allied Assault** and its expansions **Spearhead** and **Breakthrough**.
It joins the gore, wounds and ragdolls of Brutal Assault with co-op for the campaigns, period uniforms and more realistic weapons.

> **Work in progress.** Every mission loads and starts in co-op, but the campaigns have not been played from start to finish, and co-op has only been tested with two copies of the game on one computer, not over the internet.

## What it does

**Single player, all three games**
- Dismemberment, wounds, organs and ragdolls from Brutal Assault
- Rounds with a flight time and a drop, going through people as far as their cartridge takes them
- Rifle and machine gun damage closer to the real cartridges
- Reloading that depends on the magazine: rounds in the chamber, bolt-action rifles topped up one round at a time
- Sharper character, uniform and weapon textures in period colours, with pockets and patches: the installer makes them on your computer from your own copies
- A key for striking with the rifle butt (`V`), aiming down the sights, lying prone
- Soldiers dressed for the place and the year in the expansions; some German paratroopers in Italy carry the FG 42, and you can pick it up

**Co-op, up to 4 players**
- Allied Assault, Breakthrough and Spearhead campaigns
- The gore, ragdolls, ballistics and reloads work for every player
- Built on the HaZardModding Co-op Mod. The last four Breakthrough missions and all of Spearhead, which that mod doesn't cover, are converted here

## What you need

- 64-bit Windows 10 or 11
- [Microsoft Visual C++ Redistributable 2015-2022, x64](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist)
- Your own copy of **Medal of Honor: Allied Assault War Chest**, English, patched to 1.11 (`main\pak7.pk3` is there)
- These mods in the game folder, **from their own authors**. They are not included:

| Mod | Files | Where |
|---|---|---|
| HiRes Realism Mod (HRRTM) 1.01 | `zzzzzz-HRRTM_Pak1` to `Pak7` in `main` | [ModDB](https://www.moddb.com/mods/hi-res-realism-texture-mod) |
| HaZardModding Co-op Mod (2.05) | `zzzzzz_co-op_hzm_mod_mohaa.pk3` in `maintt` | [ModDB](https://www.moddb.com/mods/medal-of-honor-coop-hazardmodding) |
| Iron Sights | `zuser-ironsights.pk3` in `main` and in `maintt`, `zzMG42_ironsights.pk3` in `main` | Listed with checksums in [CREDITS.md](CREDITS.md) |

The installer compares files by their contents, so the archives may have other names. If something is missing or is another version, it says what.

### Other mods

Play with a clean game and only the mods above if you can. This mod's own files go before those of the mods in the game folder, but another mod that changes weapons, animations, uniforms or mission scripts this one doesn't cover can still break aiming, reloading, the look of the soldiers or a co-op mission. The installer lists the other mods it finds and says which may cause trouble. It doesn't change or remove them.

In co-op, everybody should have the same mods.

## Installing

1. Download the release zip and extract it anywhere, for example into a new folder inside the game folder.
2. Run `installer\Install.cmd`. If it doesn't find the game, it asks for its folder.
3. Start the game with one of the new launchers: **Brutal Assault**, **Brutal Breakthrough**, **Brutal Spearhead** or **Brutal Co-op**.

The installer takes about a minute, longer on older computers: it makes 179 textures out of the original ones. The packs take about 175 MB.

The installer only reads the original game files. Everything new goes into a `BrutalCoop` folder, four launchers in the game folder and their desktop shortcuts. Settings and saves are kept in `BrutalCoop` too, apart from those of the original game.

**To uninstall,** delete `BrutalCoop`, the launchers and the shortcuts. Your saves are in that folder.

## Playing co-op

1. The host starts **Brutal Co-op**, chooses `1` and types a mission.
2. The others choose `2` and type the host's IP address. Everybody needs the same version of this mod.
3. Join the Allies. After a mission changes, press fire to get back in.

Over the internet the host needs UDP port 12203 forwarded, or use a VPN. The game is not announced on public server lists.

In the converted missions the story follows one of the players. The others come back to life beside them and are brought along when they are left far behind. In cars, boats and planes everyone sits in the same place; only the leading player gets the tank or the mounted gun.

## Settings

Open the console with `Insert`.

| Variable | What it does |
|---|---|
| `cg_gore 0` | turns the gore off |
| `g_bulletFlight 0` | rounds hit at once, dead straight |
| `g_bulletBodies 0` | the game's own rule for rounds going through people |
| `g_reloadChamber 0` | the original reloads |
| `g_ads 0`, `g_prone 0`, `g_lean 0` | turn off aiming down the sights, lying prone, leaning |
| `g_brutalCoop 0` | (host) co-op without the gore, ballistics and reloads |

## Known limits

- A script may still get stuck somewhere in the converted co-op missions.
- Bodies may lie a little differently for each player.
- There is no slow-motion kill cam in co-op.
- Co-op hands out the weapons by mission; you can't pick them in the menu.
- The sharper textures are enlarged and recoloured from the originals; they hold no detail that wasn't there.

## Building the engine

Run `build-engine.cmd`. It needs the Visual Studio 2022 Build Tools (C++ and CMake) and [winflexbison](https://github.com/lexxmark/winflexbison); set `WINFLEXBISON` to its folder. The result goes to `installer\bin`.

[ENGINE-CHANGES.patch](ENGINE-CHANGES.patch) holds all the changes against Brutal Assault v0.29. [CHANGES.md](CHANGES.md) describes them.

## Statement

I did not make the mods this project builds on. They belong to their authors, listed in [CREDITS.md](CREDITS.md). My part is the changes and the work of joining them together, made **with the help of AI (Claude by Anthropic)**, which wrote the code and the documentation.

This project contains no files of the original game, of HRRTM, of the HaZardModding Co-op Mod or of the Iron Sights mods. The installer puts the result together on your computer from your own copies.

This is an unofficial fan project. It is not affiliated with or endorsed by Electronic Arts, OpenMoHAA or the authors of the mods named here. Medal of Honor is a trademark of Electronic Arts. If you are one of the authors and something here bothers you, please open an issue.

## License

The engine and the installer are under the [GNU GPL v2](LICENSE.txt). The licenses of the other parts are in [CREDITS.md](CREDITS.md) and in `licenses`.
