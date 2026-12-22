# RogueRustRaidBases

> Tiered raid bases that appear around the map with locked doors, defences and weighted loot.

**Version:** `1.2.2`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.83 or newer (4.4.84 on Carbon, for automatic permissions)

[Plugin source](../plugins/RogueRustRaidBases.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.2.2:** Hammer upgrades are now refused with the form Rust currently sends (it includes the skin), as well as the older form. Nothing else changes. See "Getting in" under Features for everything that keeps a raid base sealed.
- **1.2.1:** The plugin no longer listens to damage on the whole server while no raid base is standing. It subscribes when the first base spawns and stops when the last is gone. Nothing changes for players.
- **1.2.0:** Every level now draws from eleven kinds of loot: guns, ammo, armor, clothing, resources, components, electrical, supplies, explosives (including timed explosives at higher levels), weapon attachments, and scrap with tech trash. Each item has a drop percentage, the guaranteed draws land in different boxes each time, and scrap is no longer blocked. Upgrading replaces the tiers and loot tables; the old config is kept as `.1.1.bak`.
- **1.1.0:** Level 1 to 4 loot with guns, ammo, clothing and resources per tier, and stocked tool cupboards. Upgrading replaces the tiers and loot tables; the old config is kept as `.1.0.bak`. Guns, tools and clothing can drop skinned (RogueRustSkins), bases can take building skins and colours, and they can no longer be demolished, rotated or bulk-changed.
- **1.0.0:** First release.

## Features

- **Generated bases:** a core room with the tool cupboard and loot, ringed by one or two layers of walls. Each layer's doorway faces the opposite way.
- **Four tiers:** Easy, Medium, Hard and Expert, each picked by weight.
- **Defences:** code-locked doors, shotgun traps and rooftop auto turrets.
- **Levelled loot:** each tier has its own guns, ammo, armor, clothing, resources, components, electrical items, supplies, explosives, weapon attachments, scrap and tech trash. Every base is a random mix of all of them.
- **Stocked cupboards:** every base has a tool cupboard with building resources to match its tier.
- **Prize loot:** attachments such as the Military Silencer and Variable Zoom Scope, rolled once per base and placed in the core.
- **Boom stays rare:** one chance per base, not per box.
- **Skins:** guns, tools and clothing have a 75% chance of a skin from RogueRustSkins (2.3.12 or newer), or from the `Skin IDs` listed on a loot entry. Each tier can also set a `Building Skin ID` and `Building Colour`.
- **No SAM sites** in any loot by default. Scrap is in the loot, in modest amounts.
- **Map markers and chat notices** when a base appears, is cleaned out and goes.
- **Tidy:** bases never decay, cannot be removed or upgraded, leave no loot behind when they go, and are not written to the save file.
- **Getting in:** the doors are code-locked with a random code and the only way through is explosives or rockets. Team and clan sharing (Locker) never applies, because a raid base has no owner. Players cannot remove, pick up, upgrade, demolish or rotate its parts. The one exception is an admin: a vanished admin with `roguerustadminmenu.vanish.unlock` opens any lock on the server, and admin removal mode can remove parts. Both are admin tools, not player routes.

| Tier | Spawn weight | Walls (outer / core) | Size | Turrets | Traps | Boxes | Prize chance | Boom chance |
|---|---:|---|---|---:|---:|---:|---:|---:|
| Easy | 45 | Wood / Stone | 3x3 | 0 | 1 | 3 | 10% | 4% |
| Medium | 30 | Stone / Metal | 3x3 | 1 | 2 | 5 | 25% | 8% |
| Hard | 18 | Stone / Metal | 5x5 | 2 | 3 | 6 | 40% | 15% |
| Expert | 7 | Metal / Armoured | 5x5 | 4 | 4 | 8 | 75% | 25% |

## Loot

> **Status:** not yet tested in-game. Feedback on tiers and loot is welcome.

Each tier has its own level of loot. Easy is Lvl1, Medium Lvl2, Hard Lvl3 and Expert Lvl4.

Every base gets at least one draw from each of its level's eleven tables, shuffled so they land in different boxes each time. The rest of its draws follow these weights, which rise slightly with the level for explosives and attachments (Lvl1 4% and 4%, Lvl4 10% and 8%): Guns 10, Ammo 14, Armor 9, Clothing 7, Resources 20, Components 10, Electrical 6, Supplies 6, Scrap 6 and, by level, Explosives and Attachments.

| Tier | Level | Items per box | Cupboard wood | Stone | Metal fragments | High quality metal |
|---|---|---:|---:|---:|---:|---:|
| Easy | Lvl1 | 5 | 1500 | 1000 | 200 | 0 |
| Medium | Lvl2 | 5 | 3000 | 3000 | 1000 | 10 |
| Hard | Lvl3 | 6 | 5000 | 6000 | 3000 | 40 |
| Expert | Lvl4 | 7 | 8000 | 10000 | 6000 | 150 |

Stack amounts below are multiplied by the tier: Easy x1, Medium x1.5, Hard x2, Expert x3. Weapons, clothing and attachments are never multiplied.

Prize and boom are rolled once per base: Easy and Medium use **Prize** and **Boom**; Hard uses **Prize Elite** and **Boom**; Expert gets two **Prize Elite** items and uses **Boom Elite**.

Each item below shows its amount, then its chance on each draw from that table.

**Lvl1 Guns:** Hunting Bow 1 (23%); Crossbow 1 (15%); Eoka Pistol 1 (19%); Nailgun 1 (15%); Waterpipe Shotgun 1 (15%); Revolver 1 (12%).

**Lvl1 Ammo:** Wooden Arrow 12-32 (32%); Handmade Shell 8-20 (26%); Nailgun Nails 12-32 (21%); Pistol Bullet 20-60 (21%).

**Lvl1 Armor:** Wood Chestplate 1 (19%); Wood Armor Pants 1 (19%); Wood Armor Helmet 1 (15%); Bucket Helmet 1 (15%); Hide Vest 1 (11%); Hide Pants 1 (11%); Hide Boots 1 (11%).

**Lvl1 Clothing:** Burlap Shirt 1 (19%); Burlap Trousers 1 (19%); Burlap Shoes 1 (15%); Burlap Headwrap 1 (15%); Leather Gloves 1 (12%); T-Shirt 1 (12%); Beenie Hat 1 (8%).

**Lvl1 Resources:** Wood 500-1000 (24%); Stones 400-900 (24%); Metal Fragments 150-400 (15%); Cloth 40-100 (15%); Leather 30-80 (10%); Low Grade Fuel 30-80 (12%).

**Lvl1 Components:** Rope 2-5 (24%); Sewing Kit 2-4 (19%); Metal Pipe 2-5 (19%); Road Signs 2-4 (19%); Metal Blade 2-5 (19%).

**Lvl1 Electrical:** Switch 1-3 (27%); Splitter 1-3 (22%); Electrical Branch 1-4 (22%); Small Rechargeable Battery 1-2 (16%); Timer 1-2 (14%).

**Lvl1 Supplies:** Bandage 3-6 (34%); Medical Syringe 2-5 (23%); Apple 2-5 (14%); Hatchet 1 (14%); Pickaxe 1 (14%).

**Lvl1 Explosives:** Charcoal 50-150 (30%); Gun Powder 20-60 (26%); Sulfur 20-60 (21%); Low Grade Fuel 20-50 (13%); Beancan Grenade 1 (11%).

**Lvl1 Attachments:** Weapon flashlight 1 (33%); Simple Handmade Sight 1 (33%); Weapon Lasersight 1 (20%); Muzzle Brake 1 (13%).

**Lvl1 Scrap:** Scrap 10-30 (77%); Tech Trash 1-2 (23%).

**Lvl2 Guns:** Revolver 1 (23%); Semi-Automatic Pistol 1 (19%); Double Barrel Shotgun 1 (19%); Pump Shotgun 1 (14%); Custom SMG 1 (12%); Crossbow 1 (14%).

**Lvl2 Ammo:** Pistol Bullet 20-60 (33%); 12 Gauge Buckshot 8-20 (24%); Handmade Shell 8-20 (14%); Wooden Arrow 12-32 (14%); 5.56 Rifle Ammo 20-60 (14%).

**Lvl2 Armor:** Coffee Can Helmet 1 (20%); Road Sign Jacket 1 (20%); Road Sign Kilt 1 (20%); Road Sign Gloves 1 (16%); Wood Chestplate 1 (8%); Bone Armor 1 (6%); Hazmat Suit 1 (8%).

**Lvl2 Clothing:** Hoodie 1 (23%); Pants 1 (23%); Boots 1 (19%); T-Shirt 1 (14%); Boonie Hat 1 (12%); Sunglasses 1 (9%).

**Lvl2 Resources:** Wood 500-1000 (19%); Stones 400-900 (19%); Metal Fragments 150-400 (21%); High Quality Metal 5-15 (7%); Cloth 40-100 (12%); Low Grade Fuel 30-80 (12%); Sulfur 100-300 (10%).

**Lvl2 Components:** Gears 2-5 (18%); Metal Pipe 2-5 (18%); Metal Spring 1-3 (14%); Road Signs 2-4 (14%); Sheet Metal 2-4 (14%); Tarp 1-3 (14%); Semi Automatic Body 1-2 (9%).

**Lvl2 Electrical:** Large Solar Panel 1-2 (20%); Medium Rechargeable Battery 1 (15%); Root Combiner 1-3 (20%); Door Controller 1-2 (20%); HBHF Sensor 1-2 (15%); Siren Light 1-2 (10%).

**Lvl2 Supplies:** Medical Syringe 2-5 (56%); Large Medkit 1-2 (24%); Wooden Ladder 1-2 (16%); Supply Signal 1 (4%).

**Lvl2 Explosives:** Gun Powder 40-120 (26%); Sulfur 50-150 (23%); Charcoal 100-250 (19%); Beancan Grenade 1-2 (15%); Satchel Charge 1 (8%); Explosives 2-6 (8%); Timed Explosive Charge 1 (2%).

**Lvl2 Attachments:** Weapon flashlight 1 (17%); Simple Handmade Sight 1 (17%); Weapon Lasersight 1 (17%); Muzzle Brake 1 (17%); Muzzle Boost 1 (12%); Holosight 1 (12%); 8x Zoom Scope 1 (8%).

**Lvl2 Scrap:** Scrap 20-60 (67%); Tech Trash 1-3 (33%).

**Lvl3 Guns:** Thompson 1 (22%); Custom SMG 1 (17%); MP5A4 1 (13%); Semi-Automatic Rifle 1 (17%); Pump Shotgun 1 (13%); Python Revolver 1 (13%); Assault Rifle 1 (4%).

**Lvl3 Ammo:** Pistol Bullet 20-60 (29%); 5.56 Rifle Ammo 20-60 (34%); 12 Gauge Slug 8-20 (15%); HV Pistol Ammo 20-60 (12%); HV 5.56 Rifle Ammo 20-60 (10%).

**Lvl3 Armor:** Metal Facemask 1 (19%); Metal Chest Plate 1 (19%); Riot Helmet 1 (15%); Road Sign Jacket 1 (11%); Road Sign Kilt 1 (11%); Coffee Can Helmet 1 (9%); Hazmat Suit 1 (11%); Heavy Plate Helmet 1 (2%); Heavy Plate Jacket 1 (2%); Heavy Plate Pants 1 (2%).

**Lvl3 Clothing:** Jacket 1 (19%); Hoodie 1 (19%); Pants 1 (19%); Boots 1 (19%); Tactical Gloves 1 (14%); Baseball Cap 1 (10%).

**Lvl3 Resources:** Metal Fragments 150-400 (25%); High Quality Metal 5-15 (17%); Stones 400-900 (14%); Wood 500-1000 (14%); Sulfur 100-300 (11%); Low Grade Fuel 30-80 (11%); Cloth 40-100 (8%).

**Lvl3 Components:** Gears 2-5 (18%); Metal Spring 1-3 (18%); Semi Automatic Body 1-2 (14%); SMG Body 1 (14%); Rifle Body 1 (7%); Tech Trash 1-3 (14%); Sheet Metal 2-4 (14%).

**Lvl3 Electrical:** Large Solar Panel 1-2 (20%); Medium Rechargeable Battery 1 (20%); Laser Detector 1-2 (15%); CCTV Camera 1-2 (15%); Targeting Computer 1 (12%); Smart Switch 1-2 (12%); Tesla Coil 1 (7%).

**Lvl3 Supplies:** Medical Syringe 2-5 (50%); Large Medkit 1-2 (29%); Jackhammer 1 (14%); Supply Signal 1 (7%).

**Lvl3 Explosives:** Gun Powder 100-250 (18%); Sulfur 100-250 (18%); Explosives 5-15 (15%); Satchel Charge 1 (15%); F1 Grenade 1 (11%); Explosive 5.56 Rifle Ammo 8-16 (11%); Timed Explosive Charge 1 (7%); Rocket 1 (5%).

**Lvl3 Attachments:** Holosight 1 (19%); Muzzle Boost 1 (15%); Muzzle Brake 1 (15%); 8x Zoom Scope 1 (15%); Extended Magazine 1 (11%); Weapon Lasersight 1 (11%); Military Silencer 1 (9%); Targeting Attachment 1 (6%).

**Lvl3 Scrap:** Scrap 30-80 (60%); Tech Trash 2-4 (40%).

**Lvl4 Guns:** Assault Rifle 1 (19%); LR-300 Assault Rifle 1 (15%); Bolt Action Rifle 1 (11%); M39 Rifle 1 (11%); MP5A4 1 (15%); Spas-12 Shotgun 1 (11%); M92 Pistol 1 (11%); L96 Rifle 1 (4%); M249 1 (2%).

**Lvl4 Ammo:** 5.56 Rifle Ammo 20-60 (39%); HV 5.56 Rifle Ammo 20-60 (20%); Incendiary 5.56 Rifle Ammo 20-60 (12%); HV Pistol Ammo 20-60 (15%); 12 Gauge Slug 8-20 (15%).

**Lvl4 Armor:** Metal Facemask 1 (21%); Metal Chest Plate 1 (21%); Riot Helmet 1 (13%); Hazmat Suit 1 (11%); Road Sign Kilt 1 (9%); Heavy Plate Helmet 1 (9%); Heavy Plate Jacket 1 (9%); Heavy Plate Pants 1 (9%).

**Lvl4 Clothing:** Hoodie 1 (19%); Pants 1 (19%); Boots 1 (19%); Tactical Gloves 1 (19%); Jacket 1 (14%); Baseball Cap 1 (10%).

**Lvl4 Resources:** High Quality Metal 5-15 (28%); Metal Fragments 150-400 (22%); Sulfur 100-300 (16%); Stones 400-900 (12%); Wood 500-1000 (12%); Low Grade Fuel 30-80 (9%).

**Lvl4 Components:** Rifle Body 1 (22%); SMG Body 1 (17%); Tech Trash 1-3 (26%); Gears 2-5 (17%); Metal Spring 1-3 (17%).

**Lvl4 Electrical:** Auto Turret 1 (11%); Targeting Computer 1 (18%); CCTV Camera 1-2 (18%); Large Solar Panel 1-2 (18%); Large Rechargeable Battery 1 (14%); Tesla Coil 1 (11%); Memory Cell 1-2 (9%).

**Lvl4 Supplies:** Large Medkit 1-2 (35%); Medical Syringe 2-5 (41%); Jackhammer 1 (15%); Supply Signal 1 (9%).

**Lvl4 Explosives:** Explosives 10-30 (17%); Timed Explosive Charge 1 (17%); Satchel Charge 1 (13%); Explosive 5.56 Rifle Ammo 8-16 (13%); F1 Grenade 1 (10%); Rocket 1 (10%); Sulfur 150-400 (10%); High Velocity Rocket 1 (5%); Incendiary Rocket 1 (5%).

**Lvl4 Attachments:** Military Silencer 1 (18%); Variable Zoom Scope 1 (14%); Extended Magazine 1 (14%); Holosight 1 (14%); Burst Module 1 (11%); 8x Zoom Scope 1 (11%); Muzzle Boost 1 (11%); Targeting Attachment 1 (7%).

**Lvl4 Scrap:** Scrap 40-100 (53%); Tech Trash 2-5 (47%).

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
| Items never placed in loot | `samsite`, `ammo.rocket.sam`, `ammo.rocket.mlrs` |

Each entry under `Tiers` sets its walls, doors, defences, box counts, items per box, cupboard stock, loot mix and prize and boom chances. Each table under `Loot Tables` is a list of item, minimum, maximum and weight. A higher weight means the item turns up more often.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustRaidBases.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration is kept, except that upgrading from 1.0.0 replaces the tiers and loot tables (old file saved as `.1.0.bak`). Bases that are up are removed on unload.
