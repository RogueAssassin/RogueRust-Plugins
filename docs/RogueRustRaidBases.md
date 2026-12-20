# RogueRustRaidBases

> Tiered raid bases that appear around the map with locked doors, defences and weighted loot.

**Version:** `1.0.0`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.83 or newer (4.4.84 on Carbon, for automatic permissions)

[Plugin source](../plugins/RogueRustRaidBases.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.0.0:** First release.

## Features

- **Generated bases:** a core room with the tool cupboard and loot, ringed by one or two layers of walls. Each layer's doorway faces the opposite way.
- **Four tiers:** Easy, Medium, Hard and Expert, each picked by weight.
- **Defences:** code-locked doors, shotgun traps and rooftop auto turrets.
- **Weighted loot:** each tier mixes resources, components, electrical items, supplies and weapons.
- **Prize loot:** attachments such as the Military Silencer and Variable Zoom Scope, rolled once per base and placed in the core.
- **Boom stays rare:** one chance per base, not per box.
- **No SAM sites or scrap** in any loot by default.
- **Map markers and chat notices** when a base appears, is cleaned out and goes.
- **Tidy:** bases never decay, cannot be removed or upgraded, leave no loot behind when they go, and are not written to the save file.

| Tier | Spawn weight | Walls (outer / core) | Size | Turrets | Traps | Boxes | Prize chance | Boom chance |
|---|---:|---|---|---:|---:|---:|---:|---:|
| Easy | 45 | Wood / Stone | 3x3 | 0 | 1 | 3 | 10% | 4% |
| Medium | 30 | Stone / Metal | 3x3 | 1 | 2 | 5 | 25% | 8% |
| Hard | 18 | Stone / Metal | 5x5 | 2 | 3 | 6 | 40% | 15% |
| Expert | 7 | Metal / Armoured | 5x5 | 4 | 4 | 8 | 75% | 25% |

## Loot

> **Status:** first release, not yet tested in-game. Feedback on tiers and loot is welcome.

Each box draws its items from the tables below, according to the tier's loot mix:

| Tier | Items per box | Amount | Resources | Components | Electrical | Supplies | Weapons |
|---|---:|---:|---:|---:|---:|---:|---:|
| Easy | 4 | x1 | 45% | 25% | 20% | 10% | 0% |
| Medium | 5 | x1.5 | 35% | 25% | 25% | 10% | 5% |
| Hard | 6 | x2 | 30% | 25% | 25% | 10% | 10% |
| Expert | 7 | x3 | 25% | 25% | 25% | 10% | 15% |

The amount multiplier applies to stacks only, never to weapons, attachments, prize or boom.

Prize and boom are rolled once per base: Easy and Medium use **Prize** and **Boom**; Hard uses **Prize Elite** and **Boom**; Expert gets two **Prize Elite** items and uses **Boom Elite**.

Each item below shows its amount, then its chance on each draw from that table.

**Resources:** Wood 500-1000 (20%); Stones 400-900 (20%); Metal Fragments 150-400 (20%); High Quality Metal 5-15 (8%); Cloth 40-100 (10%); Leather 30-80 (6%); Low Grade Fuel 30-80 (10%); Sulfur 100-300 (6%).

**Components:** Gears 2-5 (12%); Metal Pipe 2-5 (12%); Metal Spring 1-3 (10%); Metal Blade 2-5 (10%); Road Signs 2-4 (10%); Rope 2-5 (10%); Tarp 1-3 (8%); Sheet Metal 2-4 (8%); Sewing Kit 2-4 (8%); Semi Automatic Body 1-2 (6%); SMG Body 1 (4%); Rifle Body 1 (2%); Tech Trash 1-3 (4%).

**Electrical:** Large Solar Panel 1-2 (9%); Small Rechargeable Battery 1-2 (9%); Medium Rechargeable Battery 1 (6%); Large Rechargeable Battery 1 (2%); Electrical Branch 1-4 (9%); Root Combiner 1-3 (7%); Splitter 1-3 (7%); Switch 1-3 (7%); Timer 1-2 (6%); Memory Cell 1-2 (5%); HBHF Sensor 1-2 (6%); Laser Detector 1-2 (5%); Door Controller 1-2 (6%); Siren Light 1-2 (4%); Tesla Coil 1 (2%); Smart Switch 1-2 (4%); CCTV Camera 1-2 (4%); Targeting Computer 1 (3%); Auto Turret 1 (1%).

**Supplies:** Medical Syringe 2-5 (32%); Large Medkit 1-2 (13%); Pistol Bullet 20-60 (19%); 5.56 Rifle Ammo 20-60 (16%); 12 Gauge Buckshot 8-20 (16%); Supply Signal 1 (3%).

**Weapons:** Semi-Automatic Pistol 1 (28%); Pump Shotgun 1 (22%); Thompson 1 (17%); Custom SMG 1 (17%); Semi-Automatic Rifle 1 (14%); Assault Rifle 1 (3%).

**Prize:** Holosight 1 (29%); Muzzle Boost 1 (23%); Muzzle Brake 1 (23%); Extended Magazine 1 (14%); 8x Zoom Scope 1 (11%).

**Prize Elite:** Military Silencer 1 (30%); Variable Zoom Scope 1 (30%); Extended Magazine 1 (18%); Burst Module 1 (12%); L96 Rifle 1 (6%); M249 1 (3%).

**Boom:** Beancan Grenade 1-3 (50%); Satchel Charge 1-2 (30%); Explosive 5.56 Rifle Ammo 8-20 (20%).

**Boom Elite:** Satchel Charge 2-4 (38%); Explosive 5.56 Rifle Ammo 20-40 (23%); Explosives 5-15 (15%); Timed Explosive Charge 1 (12%); Rocket 1 (12%).

## Permissions

| Permission | Default | Allows |
|---|---|---|
| `roguerustraidbases.use` | Players | Listing the raid bases |
| `roguerustraidbases.admin` | Admins | Spawning and removing bases |

## Commands

| Command | Who | What it does |
|---|---|---|
| `/raidbase` (or `/rb`) | Players | Lists the bases, their grid square and time left |
| `/raidbase spawn [tier] [here]` | Admins | Builds a base somewhere suitable, or in front of you |
| `/raidbase clear` | Admins | Removes every raid base |
| `rrraid.spawn [tier]` | Console, admins | Builds a base, for schedulers |

## Configuration

`oxide/config/RogueRustRaidBases.json` (Carbon: `carbon/configs/`).

| Setting | Default |
|---|---|
| Spawn automatically | `true`, every 30 to 60 minutes |
| Most bases at once | `3` |
| Fewest players online to spawn | `1` |
| Minutes a base lasts | `60`, plus up to 30 while players are there |
| Minutes before removal once cleaned out | `5` |
| Distance kept from player bases / players | `50` m / `80` m |
| Items never placed in loot | `samsite`, `ammo.rocket.sam`, `ammo.rocket.mlrs`, `scrap` |

Each entry under `Tiers` sets its walls, doors, defences, box counts, items per box, loot mix and prize and boom chances. Each table under `Loot Tables` is a list of item, minimum, maximum and weight. A higher weight means the item turns up more often.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustRaidBases.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration is kept. Bases that are up are removed on unload.
