# Changes to the engine

Based on Brutal Assault v0.29 (source commit `974524d7`), changed in December 2026. The exact changes are in [ENGINE-CHANGES.patch](ENGINE-CHANGES.patch).

## Weapons
- Bullets fly at the speed of each weapon's round and drop on the way (`g_bulletFlight`)
- Rounds go through people according to their cartridge, slower with each one, or stay in them (`g_bulletBodies`, `code/fgame/bg_ballistics.h`)
- Which rounds take a limb off depends on the cartridge
- Reloads that depend on what is left in the magazine, one by one for bolt-action rifles (`g_reloadChamber`)
- A separate key for striking with the gun, since the right mouse button aims
- Aiming down the sights fitted to the HRRTM weapons (`cg_adsHrrtm`)
- 0.1.2: the front sight of the Kar98, the BAR and the Mosin-Nagant stands in the rear notch, and the bolt-action rifles stay on target while walking (Shift). Opening the bolt to load one by one has an animation of its own, `reload_open`

## Bodies
- The dead stay as ragdolls instead of being replaced by static bodies
- Fixes for bodies restored from saved games

## Co-op (`g_brutalCoop`, set by the host)
- Gore, ragdolls, ballistics, reloads and organ damage work in the co-op game type
- The server takes the place of a body or a dropped item from the nearest living player only, and organ hits only from the player who fired
- A friend's round that does no damage leaves no wound
- The server itself knows when a sound is over, so scripts waiting for a line of dialogue go on
- Players no longer destroy the vehicle they start in, and may take a vehicle's gun
- A friend sitting in your own place isn't drawn
- Room for bigger levels: `MAX_MSGLEN` 98304, `MAX_GAMESTATE_CHARS` 65536. Because of this, players need the same build as the host

## Other
- The console works during the game
- A way out of the truck at the start of the first mission

# Changes to the co-op scripts

- Unbalanced brackets fixed in five Breakthrough scripts of the HaZardModding Co-op Mod
- `e3l1` to `e3l4` and all nine Spearhead missions converted, with shared functions in `coop_mod/brutal.scr`
