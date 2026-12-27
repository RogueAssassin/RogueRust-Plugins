# RogueRustDiscordFeed

> Posts what is happening on your server to a Discord channel.

**Version:** `1.0.2`  
**Author:** RogueAssassin  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.95 or newer

[Plugin source](../plugins/RogueRustDiscordFeed.cs) · [Back to plugin catalogue](../README.md)

## Recent Changes

- **1.0.2:** Says "An Easy raid base" and "An Expert raid base".
- **1.0.1:** Each event has its own icon. An event with its own webhook uses that webhook's name and picture, and the test message lists which events each webhook carries.
- **1.0.0:** First release.

## Features

Messages go one way, from the server to Discord, through a channel webhook. No bot is needed.

| Event | Message | Needs |
|---|---|---|
| Server online | The server has finished starting | |
| Raid base spawned / looted | Difficulty and grid square | RogueRustRaidBases 1.9.2 or newer |
| Heli crash inbound / landed | The grid square is given once it has crashed | RogueRustHeliCrash |
| Cargo Ship arrived | | |
| Airdrop | Grid square | |
| Bradley destroyed | Grid square and who destroyed it | |
| Patrol Helicopter destroyed | Grid square and who shot it down | |

- Events close together are combined into one message.
- Player names are shown as plain text and can never ping a role or `@everyone`.
- The webhook URL is never written to the server log.

## Setup

1. In Discord, open the channel's settings, choose **Integrations**, then **Webhooks**, create one and copy its URL.
2. Paste it into `Webhook URL` in the config file, then reload the plugin.
3. Run `discordfeed test`.

Anyone who has the URL can post in your channel. Keep it out of chat, screenshots and source control. If it gets out, delete the webhook in Discord and make a new one.

## Icons and separate webhooks

Each event has an `Icon` shown before its message. It takes an ordinary emoji, or the code of an emoji uploaded to your server: send `\:name:` in Discord to see the code, such as `<:rr_airdrop:123456789>`. Leave it empty for no icon.

To give an event its own sender, create another webhook in Discord, set its name and picture there, and paste its URL into that event's `Webhook URL For This Event`. The webhooks can all post to the same channel. Events left empty use the main webhook and the `Name Shown On Messages` setting.

If RogueRustHeliCrash also has its own `Discord Webhook URL` set, leave that empty to avoid two messages for one crash.

## Configuration

| Setting | Default | What it does |
|---|---|---|
| Webhook URL | empty | Where messages go. Empty switches the feed off |
| Name Shown On Messages | RogueRust | The sender name in Discord |
| Show The Map Grid Square | true | Turn off to keep locations secret |
| Seconds To Collect Events Into One Message | 5 | From 1 to 300 |
| Events | all on | For each event: on or off, its icon, its own webhook URL if wanted, and its colour |

## Permissions and commands

| Command | Who | What it does |
|---|---|---|
| `/discordfeed` | Admins | Says how many events and webhooks are in use |
| `/discordfeed test` | Admins | Sends a test message to each webhook in use |

Both also work from F1 and the server console without the slash. Permission `roguerustdiscordfeed.admin` allows them for players who are not server admins.

## Installation and updating

Install the latest [RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases), place `RogueRustDiscordFeed.cs` in the plugin directory and let it load. The config file is created on first load. To update, replace the file and let it reload; your settings are kept.
