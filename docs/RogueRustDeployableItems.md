# RogueRustDeployableItems

> Deployable items that players buy from merchants and place in their base: a customisable recycler, and the Test Generator.

**Version:** `1.4.2`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.83 or newer (4.4.87 for the Test Generator)

[Plugin source](../plugins/RogueRustDeployableItems.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.4.2:** The recycler settings window is solid, so the loot screen no longer shows through it.
- **1.4.1:** Close is on the recycler window itself, not in a bar across the screen.
- **1.4.0:** The windows are restyled to match the `/info` menu. The recycler settings window now blurs the world behind it and has Close in a top bar.
- **1.3.2:** The Test Generator is now a late-game purchase by default: 15,000 scrap, 5,000 low grade fuel and 20 sheet metal. The buy panel writes whole thousands as 15K so a long price fits. A price has to fit in a player's inventory, so keep the stacks in mind if you change it (scrap stacks to 1,000, low grade fuel to 500).
- **1.3.1:** The Test Generator row needs RogueRust 4.4.87 or newer, which fixes item pictures that made the game client disconnect the player. On an older extension the shop shows the recycler only.
- **1.3.0:** Adds the Test Generator to the buy panel as a second row. It has its own name, price, amount, picture, per-player limit (with higher limits by permission), floor rule and pick-up rule, all under `Test Generator` in the config. A placed generator is picked up by the plugin, so the item comes back marked and follows the same rules when placed again.
- **1.2.1:** Fixes the rename: the old settings file is now copied across on first load, and permissions from the old name are no longer registered (they still work).
- **1.2.0:** Renamed from RogueRustDeployableRecycler, so it can sell more than recyclers. Settings are copied from the old file on first load, placed recyclers carry over, and permissions granted under the old names (`roguerustdeployableitems.*`) keep working. New grants use `roguerustdeployableitems.*`. Delete the old plugin file when you add this one; message edits in the old lang file are not copied.
- **1.1.4:** The buy panel sits in the empty space above the inventory instead of over the top of the vending window.
- **1.1.3:** The shop panel and the settings menu use the colours of the game's own shop windows (dark body, grey header, green stripe, orange buy button).
- **1.0.0:** First release.

## Features

- **Buy from merchants:** a buy panel appears when a player opens a matching NPC shop.
- **Easy to spot:** the item has its own recycler picture in the inventory and on the buy panel.
- **Place it in a base:** on a floor or foundation, with a per-player limit. If the floor is destroyed, the recycler drops as an item with its contents.
- **Who can use it:** only the owner, their team, or anyone authorised on the tool cupboard.
- **Options:** start when items go in, and tell the owner when it finishes.
- **Do not recycle:** choose item categories the recycler leaves alone.
- **Upgrades:** buy higher speed and efficiency. A speed of x4 handles four times as much each cycle. Upgrades stay with the recycler when it is picked up.
- **Linked boxes:** pull items from one box and put the results in another.
- **Rotate and pick up** from the menu.
- **Test Generator:** the old 100-power generator, sold in the same panel. Placed on a floor or foundation, limited per player, and picked up by its owner, their team or anyone with building privilege (your choice).
- **Protected from removal:** the Removal Tool cannot remove a placed recycler. Pick it up from its menu instead.

Map recyclers are not changed.

## How to use

1. Buy a recycler from a matching shop.
2. Place it on a floor. It turns into a recycler.
3. Hit it with a hammer, look at it and type `/recycler`, or press **Recycler settings** while it is open.
4. To link a box, press **Link input** or **Link output**, then open the box within 30 seconds.

## Permissions

| Permission | Default | Allows |
|---|---|---|
| `roguerustdeployableitems.use` | Players | Buying, placing and managing recyclers |
| `roguerustdeployableitems.upgrade` | Players | Buying speed and efficiency upgrades |
| `roguerustdeployableitems.link` | Players | Linking boxes |
| `roguerustdeployableitems.nocost` | Nobody | Recyclers and upgrades for free |
| `roguerustdeployableitems.vip` | Nobody | A higher placement limit (3 by default) |
| `roguerustdeployableitems.admin` | Admins | Managing any recycler, and the admin commands |

## Commands

| Command | Who | What it does |
|---|---|---|
| `/recycler` (or `/rec`) | Players | Opens the settings of the recycler you are looking at |
| `/recycler shop` | Admins | Opens the buy panel anywhere |
| `/recycler here` | Admins | Shows the name of the vending machine you are looking at |
| `rrdr.give <steam id> [amount]` | Console, admins | Gives recyclers to an online player, for web stores |

## Configuration

`oxide/config/RogueRustDeployableItems.json` (Carbon: `carbon/configs/`).

| Setting | Default |
|---|---|
| Most recyclers each player may have placed (0 = no limit) | `1` |
| Higher limits by permission | `vip` = 3 |
| Price | 750 scrap, 15 high quality metal |
| Item skin ID (inventory picture) | `2406283172`, the [Recycler](https://steamcommunity.com/sharedfiles/filedetails/?id=2406283172) Workshop item by SHooTeR |
| Shops that sell it (part of the shop name) | `Tools` |
| Sell at every NPC vending machine | `false` |
| Must be placed on a building block | `true` |
| Test Generator: sell it, name, skin, picture shown, amount | on, `Test Generator`, plain, the Small Generator picture, 1 |
| Test Generator price | 15,000 scrap, 5,000 low grade fuel, 20 sheet metal |
| Test Generator most each player may have placed (0 = no limit) | `2`, `vip` = 4 |
| Test Generator must be placed on a building block | `true` |
| Test Generator who can pick it up (0 owner, 1 owner and team, 2 building privilege) | `1` |
| Speed upgrades (whole numbers, 1 to 20) | x1, x2 (250 scrap), x4 (750 scrap) |
| Efficiency upgrades | 50%, 60% (500 scrap), 70% (1500 scrap) |
| Blacklisted items | None |
| Furthest distance for a linked box | `6` metres |

Shop names differ between monuments. Look at a shop and type `/recycler here`, then add part of that name to the list.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustDeployableItems.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration and placed recyclers are kept. Records are cleared automatically on a map wipe.
