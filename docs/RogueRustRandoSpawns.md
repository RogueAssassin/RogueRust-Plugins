# RogueRustRandoSpawns

> RogueRust-powered random respawn system with biome weighting, topology/zone protection, cached spawn generation and compatibility hooks.

**Version:** `2.1.13`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.86 or newer

[Plugin source](../plugins/RogueRustRandoSpawns.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **2.1.13:** Each biome has a spawn chance weight, so the harsher biomes can be made rare without turning them off. A config written by an earlier version gets `100` for every biome, which keeps the even split until you change it.
- **2.1.12:** New spawn points made during play (when a biome runs short) are made a little each server tick instead of all at once, and the old points stay in use until the new set is ready. This happens at most once every ten minutes. `/randospawns.regenerate` still does it all at once.
- **2.1.10:** The saved spawn points are now tied to the map version, not just the seed and size. A server that keeps one seed across Rust updates used to reuse spawn points chosen for last month's map. Needs RogueRust 4.4.86, which provides the map version. A cache saved by an older version is regenerated once.
- **2.1.9:** Unloading or reloading the plugin no longer rewrites the spawn cache when nothing changed. The cache is saved on unload only if spawn points were pruned or a save was still pending, so a reload or shutdown skips that work (the unload took about 130 ms on a test server before this change).
- **2.1.8:** Requires RogueRust 4.4.75. Permissions are granted automatically the first time the plugin loads: the admin group gets `roguerustrandospawns.admin`. Each is granted once, so a permission you revoke stays revoked, and a permission you had already granted to a group is left as you set it.
- **2.1.7:** The config file is updated in place: settings already in your file keep their values, and only settings new in this release are added. With RogueRust 4.4.71 or later no `.bak` copy is made, and the log lists the settings that were added. A biome added to Rust in a later release is added to `Biomes` with its defaults; the biomes already in your file keep their settings.
- **2.1.6:** The config file is rewritten only when something in it changes, instead of on every load. When the plugin version changes, the previous file is kept as `RogueRustRandoSpawns.json.v<old version>.bak` before the update is saved. Requires RogueRust 4.4.69 or later.
- **2.1.5:** The plugin's internal version now matches its published version, so the config file records the right version (the previous release still wrote the version before it).
- **2.1.4:** The spawn cache takes its version from the plugin's version constant instead of separate copies. Checked against the 10 November 2026 Rust build and Oxide.Rust 2.0.7900.
- A config file that cannot be read is copied to `<name>.json.invalid` before the defaults are written, so a typo no longer costs every setting.
- Generation and spawn configuration sections now use deterministic RogueRust family ordering.

## Features

- Random cached respawn points generated across the playable map radius.
- Biome-specific enable state and minimum-online-player thresholds.
- Terrain slope, topology, building/deployable distance and zone validation.
- Persistent spawn cache tied to world seed and world size.
- Automatic regeneration when cache/biome coverage becomes too small.
- Optional ZoneManager blocked-zone integration.
- Admin spawn visualization and regeneration commands.
- Compatibility API hooks for other plugins.

## Optional integration

`ZoneManager` — used only when blocked zone IDs are configured.

## Permissions

- `roguerustrandospawns.admin` — administrative visualization/regeneration commands. Default: admins (admin group).

## Commands

- `/showspawns` — aliases `roguerust.showspawns`, `randospawns.show`; draws generated points for 30 seconds. Player-only, 2-second cooldown.
- `/randospawns.regenerate` — alias `roguerust.randospawns.regenerate`; regenerates the cache. Console allowed, 10-second cooldown.

## Configuration

Configuration file: `config/RogueRustRandoSpawns.json`

### Generation Options

| Setting | Default | Validation |
| --- | ---: | --- |
| Generation attempts | `4000` | minimum `100` |
| Maximum slope (degrees) | `45` | `0-89` |
| Distance from buildings (metres) | `18` | `>= 0` |
| Map radius used for spawn generation | `0.95` | `0.1-1.0` |
| Vertical spawn offset | `0.15` | — |
| Ground probe height | `8` | minimum `1` |
| Persist generated spawn cache | `true` | — |
| Minimum cached points before regeneration | `250` | minimum `1` |
| Regenerate when a biome falls below this many points | `10` | minimum `0` |
| Maximum nearby entities checked per candidate | `64` | minimum `8` |

### Spawn Options

Biome defaults for a new config file:

| Biome | Enabled | Minimum online players | Spawn chance weight |
| --- | --- | ---: | ---: |
| Arctic | `true` | `30` | `1` |
| Tundra | `true` | `20` | `4` |
| Arid | `true` | `10` | `20` |
| Temperate | `true` | `1` | `70` |
| Jungle | `true` | `1` | `5` |

Weights are compared only between the biomes unlocked by the player count. With fewer than 10 players online the defaults give Temperate about 93% of random respawns and Jungle 7%. A weight of `0` means the biome is only used when no other unlocked biome has a valid spot. A file that predates this setting is given `100` for every biome.

Other defaults:

- Blocked zone IDs: empty.
- Blocked topologies: `Cliff`, `Cliffside`, `Lake`, `Ocean`, `Monument`, `Offshore`, `River`, `Swamp`, `Rail`.
- Maximum biome selection attempts per respawn: `8`.
- Candidate checks per biome: `12`.

## Data

Spawn cache key:

`RogueRustRandoSpawns/spawn-cache`

The cache stores world seed, world size, plugin version and per-biome vectors. A cache is rejected when it belongs to a different map seed/size. Legacy `RogueRust/RogueRustRandoSpawns/spawn-cache` is migrated.

## Localization

`lang/<language>/RogueRust/RogueRustRandoSpawns/messages.json`

## Developer API

- `GetSpawnPointAtBiome(string biomeType)` — returns a `Vector3` or `null`.
- `DisableSpawnSystem()` — temporarily lets Rust's normal respawn system handle players.
- `EnableSpawnSystem()` — re-enables RogueRust random spawns.
- `GetSpawnPoint()` — returns an unrestricted cached spawn or `null`.
- `RegenerateSpawnPoints()` — regenerates and returns total point count.

## Performance notes

Spawn generation occurs at initialization/regeneration rather than every respawn. Respawns select from cached biome lists and revalidate a limited number of candidates. Nearby entity checks are capped, depleted biomes trigger coalesced regeneration, and persistent caches avoid expensive regeneration on every restart.

## Installation and updating

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), place `RogueRustRandoSpawns.cs` in the plugin directory, optionally install ZoneManager, then review biome/topology rules. Existing cache is automatically invalidated when the map seed/size changes.
