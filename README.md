# RogueRust Plugins

A maintained collection of **Rust server plugins** from **RogueRust, created by RogueAssassin**, designed around **Oxide and Carbon compatibility** with shared RogueRust services where applicable.

**Running live on:** [AU] RogueRust \| 10x Gather \| 1000x Stacks \| Monthly Wipe

**Website:** [plugins.roguegaming.com.au](https://plugins.roguegaming.com.au) — the catalogue, documentation and downloads in one place.

**Current plugins require RogueRust 4.4.75 or newer (4.4.94 recommended).** They declare a default level for each permission, which older DLLs do not understand, so they will not compile against them. HeliLeashControl has no permissions and still runs on 4.4.69 or newer. BuildingManager 1.2.5 or newer requires 4.4.83. DeployableItems requires 4.4.83, or 4.4.87 for the Test Generator. RaidBases requires 4.4.94. Locker requires 4.4.85. GridPower 2.1.0 and RandoSpawns 2.1.10 require 4.4.86.

**Default permissions:** the first time a plugin loads, RogueRust grants its player permissions to Oxide's `default` group, which every player is in, and its admin permissions to the `admin` group. Each permission is granted once. Revoke one and it stays revoked, and a permission you had already granted to a group is left as you set it. Permissions that change what someone sees or get round normal rules (such as `roguerustbuildingmanager.nocost`, `roguerustskins.bypassauth`, `roguerustremovaltool.override` and the DeathNotes opt-outs) are never granted automatically. To turn automatic grants off, set `Auto Grant Default Permissions` to `false` in `oxide/data/RogueRust/permission_defaults.json`. Each plugin's documentation lists the default for every permission.

The repository is framework-neutral: documentation describes plugin behaviour and requirements without treating either supported mod framework as secondary.

## Plugin Catalogue

| Plugin | Version | Description | Source |
|---|---:|---|---|
| **[RogueRustAdminMenu](docs/RogueRustAdminMenu.md)** | `2.5.21` | RogueRust administration workspace with F1-style RogueUI and shared administration services. | [Source](plugins/RogueRustAdminMenu.cs) |
| **[RogueRustBackpackAmmo](docs/RogueRustBackpackAmmo.md)** | `1.0.1` | Moves ammo from your backpack into your inventory when the held weapon runs out. | [Source](plugins/RogueRustBackpackAmmo.cs) |
| **[RogueRustBlueprintManager](docs/RogueRustBlueprintManager.md)** | `2.1.10` | Blueprint management with legacy permission/config compatibility. | [Source](plugins/RogueRustBlueprintManager.cs) |
| **[RogueRustBuildingManager](docs/RogueRustBuildingManager.md)** | `1.3.2` | Upgrade, downgrade, skin and wallpaper a whole base, or grade blocks as you place or hammer them. | [Source](plugins/RogueRustBuildingManager.cs) |
| **[RogueRustCraftingController](docs/RogueRustCraftingController.md)** | `2.1.9` | Crafting control with RogueRust integration. | [Source](plugins/RogueRustCraftingController.cs) |
| **[RogueRustCustomPlayerMessages](docs/RogueRustCustomPlayerMessages.md)** | `3.1.13` | Custom connect/disconnect messages and player-list commands. | [Source](plugins/RogueRustCustomPlayerMessages.cs) |
| **[RogueRustDayNightScheduler](docs/RogueRustDayNightScheduler.md)** | `3.1.9` | Day/night duration scheduling and protected time controls. | [Source](plugins/RogueRustDayNightScheduler.cs) |
| **[RogueRustDeathNotes](docs/RogueRustDeathNotes.md)** | `2.5.13` | Death notification engine with native GUI output and player controls. | [Source](plugins/RogueRustDeathNotes.cs) |
| **[RogueRustDeployableItems](docs/RogueRustDeployableItems.md)** | `1.4.2` | Recyclers and Test Generators players buy from merchants and place in their base. | [Source](plugins/RogueRustDeployableItems.cs) |
| **[RogueRustDiscordFeed](docs/RogueRustDiscordFeed.md)** | `1.0.2` | Posts server events, such as raid bases, heli crashes and Bradley kills, to Discord. | [Source](plugins/RogueRustDiscordFeed.cs) |
| **[RogueRustEventDirector](docs/RogueRustEventDirector.md)** | `1.7.0` | Managed Rust world-event scheduling with vanilla-spawn suppression (including Bradley), dry-land airdrop and crate placement, Bradley and airdrop map markers, startup staggering, randomized GameTips and CH47 crate direction. | [Source](plugins/RogueRustEventDirector.cs) |
| **[RogueRustFuelStackOptimizer](docs/RogueRustFuelStackOptimizer.md)** | `2.1.10` | Optimises dedicated Rust fuel containers through cached discovery. | [Source](plugins/RogueRustFuelStackOptimizer.cs) |
| **[RogueRustFurnaceSplitter](docs/RogueRustFurnaceSplitter.md)** | `2.1.11` | Furnace splitting, fuel management, ETA and responsive UI. | [Source](plugins/RogueRustFurnaceSplitter.cs) |
| **[RogueRustGridPower](docs/RogueRustGridPower.md)** | `2.1.2` | Automatic streetlights, player-grid power, diagnostics and wooden-ladder support for managed power poles. | [Source](plugins/RogueRustGridPower.cs) |
| **[RogueRustHackableCrateTracker](docs/RogueRustHackableCrateTracker.md)** | `2.3.1` | Reports who starts hacking a locked crate, who loots it, and crates left unopened after they unlock. | [Source](plugins/RogueRustHackableCrateTracker.cs) |
| **[RogueRustHeliCrash](docs/RogueRustHeliCrash.md)** | `1.1.2` | A malfunctioning patrol helicopter flies in and crashes; the site is marked, guarded and reported until looted. | [Source](plugins/RogueRustHeliCrash.cs) |
| **[RogueRustHeliLeashControl](docs/RogueRustHeliLeashControl.md)** | `2.1.9` | Keeps damaged Patrol Helicopters near the last valid attacker. | [Source](plugins/RogueRustHeliLeashControl.cs) |
| **[RogueRustRaidBases](docs/RogueRustRaidBases.md)** | `1.10.1` | Tiered raid bases in twenty layouts, with hidden variants, multi-level and terraced builds, locked doors, turrets and weighted loot. | [Source](plugins/RogueRustRaidBases.cs) |
| **[RogueRustRandoSpawns](docs/RogueRustRandoSpawns.md)** | `2.1.13` | Random respawns with biome weighting and topology/zone protection. | [Source](plugins/RogueRustRandoSpawns.cs) |
| **[RogueRustRemovalTool](docs/RogueRustRemovalTool.md)** | `2.0.11` | RogueRust-native building and deployable removal tool. | [Source](plugins/RogueRustRemovalTool.cs) |
| **[RogueRustServerInfo](docs/RogueRustServerInfo.md)** | `1.8.2` | In-game server information and command reference panel that lists the commands each player can use. | [Source](plugins/RogueRustServerInfo.cs) |
| **[RogueRustLocker](docs/RogueRustLocker.md)** | `1.6.1` | Auto lock, auto close, helicopter code locks and team or clan access for locks and tool cupboards, with a settings panel. | [Source](plugins/RogueRustLocker.cs) |
| **[RogueRustServerRestarter](docs/RogueRustServerRestarter.md)** | `2.1.9` | Safe scheduled restarts with chat/game-tip/GUI warnings. | [Source](plugins/RogueRustServerRestarter.cs) |
| **[RogueRustSkins](docs/RogueRustSkins.md)** | `2.3.15` | Performance-first native Rust skin browser. | [Source](plugins/RogueRustSkins.cs) |
| **[RogueRustStackGuard](docs/RogueRustStackGuard.md)** | `1.2.1` | Stops items that hold other items, skulls, heads and named items from being merged into a stack. | [Source](plugins/RogueRustStackGuard.cs) |
| **[RogueRustTurretLimitOverride](docs/RogueRustTurretLimitOverride.md)** | `2.1.11` | Configures Rust turret interference ConVars. | [Source](plugins/RogueRustTurretLimitOverride.cs) |

## Documentation

Every plugin has an individual documentation page. The release documentation standard includes source-verified features, permissions, commands, configuration defaults/examples, persistent data/localization, integrations/API where applicable, performance notes, installation and updating.

**[Release-readiness checklist](docs/RELEASE_READINESS.md)**

## RogueRust Extension

These plugins are built around the RogueRust extension and shared services. Download the latest DLL release here:

**[Oxide.Ext.RogueRust releases](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases)**

## Installation

1. Run a supported Rust server with **Oxide** or **Carbon**, on **Windows or Linux**. The plugins and the RogueRust DLL are the same files on both systems.
2. Download and install the latest RogueRust DLL from **[Oxide.Ext.RogueRust releases](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases)**.
3. Download the desired `.cs` from [`plugins/`](plugins/).
4. Place it in the framework plugin directory (`oxide/plugins` or `carbon/plugins`).
5. Review its documentation/configuration and grant only required permissions.

## Repository Layout

- `plugins/` — current plugin source files.
- `docs/` — individual plugin documentation and release-readiness guidance.
- `site/` and `scripts/Build-Site.ps1` — the template and generator for the website.
- `README.md` — plugin catalogue and project overview.

## Support

Use GitHub Issues for reproducible bugs or documentation corrections. Include plugin version, framework, Rust server version, relevant logs/errors and configuration details.

## License

No blanket license is declared by this repository at this time. Unless a plugin source file states otherwise, all rights remain with its respective author.
