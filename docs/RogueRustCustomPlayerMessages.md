# RogueRust Custom Player Messages

**Version:** `3.1.13`  
**Author:** RogueAssassin  
**Game:** Rust  
**Frameworks:** Oxide / Carbon  
**Required extension:** [Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases) 4.4.69 or newer

Custom connect/disconnect messages and public player-list commands powered by RogueRust, with optional country lookup, privacy-aware player lists, persistent country caching and migrated localization.

## Recent Changes

- **3.1.13:** New setting `Show staff chat names in the normal player colour` (off by default). The game shows owner and moderator names in green in chat; with this on they show in the same blue as everyone else. Their powers and the server logs are unchanged.
- **3.1.12:** The country lookup timing no longer includes the wait for the web service, so it no longer raises a false slow-plugin warning.
- **3.1.11:** Saving a newly looked-up country during play no longer waits for the disk on the server's main thread.
- **3.1.9:** The first join after a load now really is fast. 3.1.8 warmed the plugin's own code, but most of the 23 ms was Oxide's chat formatter, which every broadcast goes through and which builds its tables the first time it is used. The formatter and the player language lookup now run once while the plugin loads, with nothing sent.
- **3.1.8:** The first join after the plugin loads no longer takes about 20 ms. The join code now runs once while the plugin loads, so Mono compiles it then instead of during a player's connect.
- **3.1.7:** Requires RogueRust 4.4.75. Permissions are granted automatically the first time the plugin loads: the admin group gets `roguerustcustomplayermessages.admin`. Each is granted once, so a permission you revoke stays revoked, and a permission you had already granted to a group is left as you set it.
- **3.1.6:** The config file is rewritten only when something in it changes, instead of on every load. When the plugin version changes, the previous file is kept as `RogueRustCustomPlayerMessages.json.v<old version>.bak` before the update is saved. Requires RogueRust 4.4.69 or later. From RogueRust 4.4.71 no `.bak` copy is made: the file is updated in place, your settings are kept, and only new settings are added.
- **3.1.5:** The plugin's title is now RogueRustCustomPlayerMessages, matching its file name, so installers that check the name accept it. Config, data and language files are unchanged.
- **3.1.4:** The plugin's internal version now matches its published version, so the config file records the right version (the previous release still wrote the version before it).
- **3.1.3:** No code changes were needed. Checked against the 10 November 2026 Rust build and Oxide.Rust 2.0.7900.
- A config file that cannot be read is copied to `<name>.json.invalid` before the defaults are written, so a typo no longer costs every setting.

## Features

- Configurable join and leave broadcasts
- Optional disconnect reasons
- Optional country name or country-code display on join
- Country lookup caching and failed-request throttling
- Privacy permission for hidden players
- Optional normal chat name colour for owners and moderators
- Admin visibility of hidden players
- `/online`, `/players` and `/who` player-list commands
- Legacy config, data and language migration

## Compatibility

Designed for supported Rust servers running **Oxide** or **Carbon** with the RogueRust extension installed.

## Dependencies

### Required

- **[Oxide.Ext.RogueRust](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases)**

The default country lookup uses the free `ip-api.com` HTTP endpoint. Country display can be disabled if external lookup is not wanted.

## Permissions

- `roguerustcustomplayermessages.hidden` — hides the player from join/leave broadcasts and public player listings. Default: nobody (grant it yourself).
- `roguerustcustomplayermessages.admin` — allows a player to see hidden players in player-list commands. Native admins can also see hidden players. Default: admins (admin group).

## Commands

### `/online`
Canonical command: `roguerust.online`. Shows the number of visible online players. Console use is supported. Cooldown: 1 second.

### `/players`
Canonical command: `roguerust.players`. Lists visible online players. Alias: `/who`. Console use is supported. Cooldown: 1 second.

## Configuration

Configuration is stored in `CustomPlayerMessages.json` / the framework-generated config for the plugin name.

### Message Settings

- **Show join message** — default `true`.
- **Show leave message** — default `true`.
- **Show disconnect reason** — default `true`.
- **Show country in join message** — default `true`.
- **Use country code instead of country name** — default `false`.

### Country Lookup Settings

- **Country lookup timeout in seconds** — default `5`; constrained to `1–30` seconds.
- **Country cache lifetime in hours** — default `24`; constrained to `1–168` hours.
- **Failed country lookup cache lifetime in minutes** — default `5`; constrained to `1–60` minutes.
- **Minimum seconds between requests to the country lookup host** — default `0.25`; constrained to `0–10` seconds.
- **Country lookup URL** — default `http://ip-api.com/json/{0}?fields=status,message,country,countryCode`. The `{0}` address placeholder is required.

## Default Configuration

```json
{
  "Message Settings": {
    "Show join message": true,
    "Show leave message": true,
    "Show disconnect reason": true,
    "Show country in join message": true,
    "Use country code instead of country name": false
  },
  "Country Lookup Settings": {
    "Country lookup timeout in seconds": 5.0,
    "Country cache lifetime in hours": 24,
    "Failed country lookup cache lifetime in minutes": 5,
    "Minimum seconds between requests to the country lookup host": 0.25,
    "Country lookup URL (HTTP is required by ip-api's free endpoint)": "http://ip-api.com/json/{0}?fields=status,message,country,countryCode"
  },
  "Version (DO NOT CHANGE)": {
    "Major": 3,
    "Minor": 1,
    "Patch": 6
  }
}
```

## Stored Data

Country results are persisted under the RogueRust data layout at `RogueRust/RogueRustCustomPlayerMessages/country-cache.json`. IP addresses are not stored directly as cache keys; the plugin hashes the address before caching the country result and expiry.

The previous `CustomPlayerMessages/country-cache` data location is migrated when the current cache is empty.

## Localization

Messages are stored at `lang/<language>/RogueRust/RogueRustCustomPlayerMessages/messages.json`. The plugin migrates supported legacy language locations and provides defaults for join, leave, local-network and player-list messages.

## Networking and Performance

Country requests use RogueRust HTTP services with a bounded 32 KiB response, configurable timeout and host interval, and two-attempt retry policy for timeout/rate-limit/server errors. Duplicate lookups for the same address are coalesced while a request is pending. Cache saves are debounced.

## Configuration Migration

The plugin automatically migrates the v3.0.0 flat configuration into the grouped RogueRust family layout and writes the current version back to disk.

## Installation

1. Install a supported Rust server with Oxide or Carbon.
2. Install the latest [Oxide.Ext.RogueRust DLL](https://github.com/RogueAssassin/Oxide.Ext.RogueRust/releases).
3. Download [RogueRustCustomPlayerMessages.cs](../plugins/RogueRustCustomPlayerMessages.cs).
4. Place it in the framework plugin directory.
5. Review the generated configuration and permissions.

## Updating

Replace the `.cs` file with the newer revision. Existing configuration, cache data and supported legacy language files are migrated where applicable. Do not manually change `Version (DO NOT CHANGE)`.

## Source

[View the plugin source](../plugins/RogueRustCustomPlayerMessages.cs)

[Back to documentation index](README.md) · [Back to plugin catalogue](../README.md)
