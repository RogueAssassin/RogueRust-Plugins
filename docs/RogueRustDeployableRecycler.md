# RogueRustDeployableRecycler

> Recyclers that players buy from merchants, place in their base and customise.

**Version:** `1.0.0`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.83 or newer

[Plugin source](../plugins/RogueRustDeployableRecycler.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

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
| `roguerustdeployablerecycler.use` | Players | Buying, placing and managing recyclers |
| `roguerustdeployablerecycler.upgrade` | Players | Buying speed and efficiency upgrades |
| `roguerustdeployablerecycler.link` | Players | Linking boxes |
| `roguerustdeployablerecycler.nocost` | Nobody | Recyclers and upgrades for free |
| `roguerustdeployablerecycler.vip` | Nobody | A higher placement limit (3 by default) |
| `roguerustdeployablerecycler.admin` | Admins | Managing any recycler, and the admin commands |

## Commands

| Command | Who | What it does |
|---|---|---|
| `/recycler` (or `/rec`) | Players | Opens the settings of the recycler you are looking at |
| `/recycler shop` | Admins | Opens the buy panel anywhere |
| `/recycler here` | Admins | Shows the name of the vending machine you are looking at |
| `rrdr.give <steam id> [amount]` | Console, admins | Gives recyclers to an online player, for web stores |

## Configuration

`oxide/config/RogueRustDeployableRecycler.json` (Carbon: `carbon/configs/`).

| Setting | Default |
|---|---|
| Most recyclers each player may have placed (0 = no limit) | `1` |
| Higher limits by permission | `vip` = 3 |
| Price | 750 scrap, 15 high quality metal |
| Item skin ID (inventory picture) | `2406283172`, the [Recycler](https://steamcommunity.com/sharedfiles/filedetails/?id=2406283172) Workshop item by SHooTeR |
| Shops that sell it (part of the shop name) | `Tools` |
| Sell at every NPC vending machine | `false` |
| Must be placed on a building block | `true` |
| Speed upgrades (whole numbers, 1 to 20) | x1, x2 (250 scrap), x4 (750 scrap) |
| Efficiency upgrades | 50%, 60% (500 scrap), 70% (1500 scrap) |
| Blacklisted items | None |
| Furthest distance for a linked box | `6` metres |

Shop names differ between monuments. Look at a shop and type `/recycler here`, then add part of that name to the list.

## Installation

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), then place `RogueRustDeployableRecycler.cs` in the plugin directory.

## Updating

Replace the `.cs` file. Your configuration and placed recyclers are kept. Records are cleared automatically on a map wipe.
