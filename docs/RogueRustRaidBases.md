# RogueRustRaidBases

> Tiered raid bases that appear around the map with locked doors, defences and weighted loot.

**Version:** `1.10.1`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.94 or newer

[Plugin source](../plugins/RogueRustRaidBases.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.10.1:** A base still spawns when the file of recent spots is busy (for example held by antivirus or a backup). The file is now saved in the background and retried.
- **1.10.0:** Bases can be built on steeper ground: `Largest Height Difference Under A Terraced Base` now defaults to 6 m (was 3.5 m), and a config still on 3.5 is raised once. A new base also keeps away from the last 12 spots (`Keep This Far From Recent Raid Base Spots`, 400 m), unless nowhere else can be found, and each search tries more places.
- **1.9.3:** Looking for a place for a new base is spread over server ticks, so a built-up map no longer causes a hitch while it searches. A base can take a few seconds to appear, and if no place is found the reason follows the first reply.
- **1.9.2:** Tells other plugins when a base appears or is looted, which RogueRustDiscordFeed uses.
- **1.9.1:** On the map, Hard is now a brighter orange and Expert a deep red, so the two are easy to tell apart (an existing config still on the old colours is updated). Every player sees each base's difficulty colour on the map once they wake up: green Easy, yellow Medium, orange Hard, red Expert. A slow loader could miss it before.
- **1.9.0:** The tool cupboard room is somewhere different in each base, on the ground or any of three floors above it, with equal odds, reached through locked ladder hatches from the ground floor core room. The hatches have to be blown open like the doors, and count towards the explosives put back; raiders then need ladders to climb up. Floor plans can be flipped, and each tier has two new variants (Shack, Lookout, Bunkhouse, Maze, Citadel, Ambush, Labyrinth, Keep). Variants can set their own guard numbers. Saved variant settings are replaced by the new defaults once (the old file is kept as `.1.8.bak`). Needs RogueRust 4.4.94 or newer.
- **1.8.0:** One line in the console for each base built. `Diagnostic Logging` brings back the loot, size and guard position lines. Needs RogueRust 4.4.92 or newer.
- **1.7.0:** Scientists guard raid bases: some around the base, and on tougher tiers some inside who appear when the base is first damaged. Needs RogueRust 4.4.91 or newer.
- **1.6.1:** The spawn commands take a variant name, so an admin can build a particular one, for example `/raidbase spawn expert gauntlet here`.
- **1.6.0:** The explosives it costs to get in are put back. For every base the plugin works out the cheapest way through each door on the way in (rockets, satchels, C4 or beancans, from the doors' real health and the explosives' real damage), turns that into sulfur, and puts back a percentage of it in the core boxes: Easy 100%, Medium 125%, Hard 150%, Expert 200%. A loot counter above the hotbar shows each nearby player how many items are left in the base and turns to "cleared" at zero. Ten new layouts and indoor guard turrets (RogueRust 4.4.89). Doors get tougher the deeper you go, decoy doors lead into trapped side rooms, indoor guard turrets stay off until the base is first attacked, and every core holds a guaranteed share of loot. Older variant settings are replaced by the new defaults once (the old file is kept as `.1.5.bak`).

- **1.5.1:** Bases on sloping ground are checked before they are built: a plan is thrown away if the terrain would come up through a floor or an item would stand under the ground, and another place is tried. The way in is put where the doorstep is closest to the ground outside, with a stair outside the door when it is more than a step up (and no entrance is used that a stair cannot reach, such as the edge of a cliff). The log line for each base says if anything ended up below the ground. The default for the largest height difference under a terraced base is now 3.5 m (a 3.5 m setting is lowered once).
- **1.5.0:** Bases come in four sizes (3x3, 5x5, 7x7 and 9x9) and ten shapes: square ring, cross, fat cross, L-shape, T-shape, H-shape, octagon, diamond, diagonal and courtyard. They can have up to three storeys, and on sloping ground they are built in terraces that follow the land instead of needing a flat spot. The floor plans, doors, site finding, loot tables and blocklist now live in the RogueRust extension (4.4.87), so the plugin is about half the size it was and the plans are unit tested. Each variant lists its sizes and shapes by weight; Hard and Expert variants reach 7x7 and 9x9 and several have upper storeys. Bigger bases hold more traps, boxes and turrets, and when there is not enough room for a big base a smaller one is built instead. The loot tables are no longer written to your config; only the ones you change are kept, under `Loot Table Overrides`, and tables you had already edited are carried over. `Items Never Placed In Loot` now takes patterns such as `ammo.rocket.*`. The old file is kept beside the new one as `.1.4.bak`.
- **1.3.0:** No two bases of a tier are alike. Boxes, traps and the cupboard stand against the inside of a wall using their own measured depth, so none poke through. Shotgun traps are placed on the wall opposite a doorway and face it. Each tier now has variants, picked by weight when a base spawns, and each variant picks one of four floor plans: square ring, cross, L-shape or courtyard. A variant can change the defences, the walls and doors, the loot lean and the prize chance. Players are not told which variant they are walking into. Your existing tiers, tables and settings are kept; each tier gets the default variants added. `/raidbase spawn` and `rrraid.spawn` take an optional layout name for testing.
- **1.2.2:** Hammer upgrades are now refused with the form Rust currently sends (it includes the skin), as well as the older form. Nothing else changes. See "Getting in" under Features for everything that keeps a raid base sealed.
- **1.2.1:** The plugin no longer listens to damage on the whole server while no raid base is standing. It subscribes when the first base spawns and stops when the last is gone. Nothing changes for players.
- **1.2.0:** Every level now draws from eleven kinds of loot: guns, ammo, armor, clothing, resources, components, electrical, supplies, explosives (including timed explosives at higher levels), weapon attachments, and scrap with tech trash. Each item has a drop percentage, the guaranteed draws land in different boxes each time, and scrap is no longer blocked. Upgrading replaces the tiers and loot tables; the old config is kept as `.1.1.bak`.
- **1.1.0:** Level 1 to 4 loot with guns, ammo, clothing and resources per tier, and stocked tool cupboards. Upgrading replaces the tiers and loot tables; the old config is kept as `.1.0.bak`. Guns, tools and clothing can drop skinned (RogueRustSkins), bases can take building skins and colours, and they can no longer be demolished, rotated or bulk-changed.
- **1.0.0:** First release.

## Designs

The floor plans, tiers and variants are drawn on the [raid base designs page](https://plugins.roguegaming.com.au/designs.html).

## Scientists

These are the game's newer scientists, unchanged. They appear when a player is within 150 m and are removed when nobody is within 200 m; ones you kill stay dead. They do not damage the base, and its turrets ignore them. No more than 40 are alive across the server.

| Tier | Outdoor guards | Indoor defenders | Mix (rifle / shotgun / heavy) |
|---|---:|---:|---|
| Easy | 2 | 0 | rifle only |
| Medium | 3 | 1 | 2 / 1 / 0 |
| Hard | 4 | 2 | 2 / 1 / 1 |
| Expert | 5 | 3 | 1 / 1 / 2 |

Each tier sets `Outdoor Guards`, `Indoor Defenders` and `Guard Mix`. `Scientists Guard Raid Bases` turns them all off.

## Features

- **Generated bases:** a core room with the tool cupboard and loot, behind one or two layers of walled rooms. There is one door from outside and one into each room on the way in, so there is no straight run to the core. Rooms off that path have no door at all: they are sealed, and the only way in is through a wall.
- **Twenty shapes in four sizes (ten more with RogueRust 4.4.89: U-shape, windmill, wedge, cloister, S-shape, four towers, long hall, hook, C-shape and comb):** square ring, cross, fat cross, L-shape, T-shape, H-shape, octagon, diamond, diagonal and courtyard, at 3x3, 5x5, 7x7 and 9x9. Rooms get deeper towards the core. There is one way in from outside; rooms off the path to the core are sealed, so a base is a puzzle of doors and walls. The core is always inside the building, and every outer wall, foundation and roof piece uses the tier's outer material, so nothing on the outside shows where the core is.
- **Variants (a surprise):** every tier has variants such as Trapper, Fortress, Vault and Warchest. Each changes some of the defences, walls, loot lean or prize chance and chooses its floor plans by weight. The chat notice and map marker show only the tier, so players find out when they get there. Admins can see the variant and layout in the server log.
- **Multi-level and terraced:** a variant can add one or two sealed upper storeys over some of the rooms, with roof turrets and boxes up there; they are reached by blowing through a floor. The core itself can be upstairs, walled in by the rooms around it and reached through locked ladder hatches from the ground floor. On sloping ground, up to the terrace limit in `Location`, the base is built in rooms that follow the land in steps, each room at one height. The way in to the core never needs a step: doors only join rooms at the same height, and the walls between rooms at different heights are built from both sides. Flat ground still gets a flat base.
- **Four tiers:** Easy, Medium, Hard and Expert, each picked by weight.
- **Defences:** code-locked doors, shotgun traps and auto turrets. Half the turrets stand indoors facing a doorway, hidden until the door is open; the rest are roof sentries, the first watching the way in and the others spread as far apart as they can be (RogueRust 4.4.89).
- **Tougher the deeper you go:** the doors between the entrance and the core use their own grade (Metal on Easy and Medium, Armoured on Hard and Expert).
- **Decoy doors:** Medium, Hard and Expert bases have one or two extra doors into side rooms that are not the way in. Each hides a shotgun trap facing the door and a box. Never part of the way to the core, and never counted in the explosives that are put back.
- **Sleeping guards:** the indoor guard turrets are switched off until the first hit on any part of the base, then power up together. Roof sentries are always on. The setting is under General.
- **Guaranteed loot:** each tier always puts a fixed share in a core box (scrap, ammunition, refined metal, and at the top gears and tech parts) on top of the rolls.
- **Boom comes back:** the cost of blasting through every door on the way in is returned in the core boxes, more for harder tiers, so a raid never loses explosives overall. `/raidbase cost` shows the sums.
- **Loot counter:** each player near a base sees "N of M items left" just above their hotbar, and "cleared" when it is empty. Nobody else sees it. It can be turned off and its range changed.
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
| `/raidbase spawn [tier] [variant] [layout] [here]` | Admins | Builds a base somewhere suitable, or in front of you. After the tier, in any order: one of its variants (`gauntlet`), a floor plan written as one word (`fourtowers`), and `here` |
| `/raidbase clear` | Admins | Removes every raid base |
| `/raidbase cost` | Admins | For each base: its doors, how many rockets, satchels or C4 each takes, the explosives put back and the items left |
| `rrraid.spawn [tier] [variant] [layout]` | Console, admins | Builds a base, for schedulers |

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

Each tier has a `Variants` list. A variant has a name, a spawn weight, its sizes (`3x3`, `5x5`, `7x7`, `9x9` to weight; empty keeps the tier's size), its layouts (name to weight; empty allows any) and optional changes: turrets, traps, core boxes, outer boxes (`-1` keeps the tier's number), outer and core walls and doors (empty keeps the tier's), a loot amount multiplier, a prize chance change in percent points, and `Loot Mix Multipliers`, which multiply every loot table whose name ends with the given word (for example `Guns` or `Resources`). Set a variant's weight to `0` to turn it off.

Each entry under `Tiers` sets its walls, doors, defences, box counts, items per box, cupboard stock, loot mix and prize and boom chances. The loot tables themselves (levels 1 to 4 for guns, ammo, armor, clothing, resources, components, electrical items, supplies, explosives, attachments and scrap, plus Prize and Boom) are built into the RogueRust extension. To change one, copy it under `Loot Table Overrides` with the same name: an override replaces the built-in table, and a new name adds one. A table is a list of item, minimum, maximum and weight; a higher weight means the item turns up more often. `Items Never Placed In Loot` lists short names that must never be given, and `*` matches anything: `ammo.rocket.*` blocks every rocket, `*.armor.*` every armour piece. It is added to the extension's shared blocklist (SAM sites and their rockets are always blocked), which covers cupboard stock as well. `Location` adds `Build In Terraces On Sloping Ground`, the largest height difference a terraced base may stand on, and the terrace step in metres. A tier or variant's `Storeys` is 1 to 4. A variant's `Tool Cupboard Floor` weighs `Ground`, `1`, `2` and `3` (empty, the default, gives each the same chance), and its `Outdoor Guards` and `Indoor Defenders` replace the tier's unless `-1`. `Tool Cupboard Room Moves With Each Base` under `General` can be turned off.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustRaidBases.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration is kept, except that upgrading from 1.0.0 replaces the tiers and loot tables (old file saved as `.1.0.bak`). Bases that are up are removed on unload.
