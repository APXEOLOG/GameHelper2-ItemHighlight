# ItemHighlight

A GameHelper2 plugin that marks items in your inventory and stash that match your rules with a thin border, a price tag or the orb to use next, like a loot filter for items you already have.

![What the marks mean, how to set the plugin up, and how to make your own rules](docs/infographic.png)

- Open the inventory and click **Highlight** next to it, or click **Open rules and filters** in the plugin's settings.
- A rule can ask for item types, rarities and mods. Mods are searched by the text the game shows, and each can have a minimum roll.
- A mod is **must have**, **one of** (with "at least N" of them), **must not** or **adds to sum**.
- **Adds to sum** is the trade site's weighted sum: each mod's number times its weight, added up, with a minimum. `{sum}` in the text on the item or in the description shows the result.
- A rule can also ask for an open prefix or suffix, the number of mods, corrupted or not, and the uses a tablet has left.
- For waystones, a rule can ask for the totals at the top of the tooltip: Monster Effectiveness, Monster Rarity, Item Rarity, Pack Size and Waystone Drop Chance.
- A rule draws a border (in its own color or in a price tier's, S to D, with NeverSink's colors) or shows an orb. The first border rule and the first orb rule that fit an item mark it, so put the best ones on top.
- A rule can be set to show along with other marks: its text goes to the bottom right, up to two per item. Good for short notes, such as which content a map suits, next to a price.
- Rules with the same group are shown together and can be folded away or switched off at once.
- Items offered in the War Spoils window are marked too. This can be switched off in the settings.
- The border can be a line, dots or corners (**Look**, next to "My rules" in the Filters tab), and sits inside the item's cell so the game's own frame stays visible.
- A key can make a rule from the item under the mouse. It is off until you turn it on in the settings (F6 unless you change it).
- **Copy** and **Paste** share rules as text.
- A rule can have a description. It's shown in the item's tooltip in place of the flavor text or instructions, or just above the tooltip if the item has none. `{mods}` in it becomes the mods the item was marked for, `{totals}` the waystone totals the rule asks for. With a border rule and an orb rule, both are shown.
- Marks under the game's tooltip are hidden while it is open; all others stay. This can be switched off in the settings.

It only reads the game and draws. It never clicks or types.

## Install

Needs GameHelper2 **3.0.14 or later**.

1. Open **Settings → Plugins → Add from GitHub** and enter `https://github.com/APXEOLOG/GameHelper2-ItemHighlight`. Updates come from there too.
2. Confirm the installation, then enable **ItemHighlight** in the plugin list.
3. For prices of tablets and waystones, click **Open rules and filters** in its settings, and in the **Filters** tab subscribe to **Tablets** or **Waystones**.

By hand: extract `ItemHighlight.zip` from [Releases](https://github.com/APXEOLOG/GameHelper2-ItemHighlight/releases) into `Plugins\ItemHighlight` and click **Reload all plugins**. Rules, filters and settings are kept in `Plugins\ItemHighlight\config`.

## Filters from other people

In the **Filters** tab, paste a link to a filter file and click **Look up**. You see what it is before you subscribe. Links to a file on GitHub or to a Gist can be copied straight from the browser.

- The plugin asks at the start and then every hour whether there is a new version, and downloads it only if there is one. If something goes wrong, the last good version stays in use.
- Each filter can be switched off, moved up or down, or removed. When several rules fit an item, the one from the upper row marks it; "My rules" is a row too.
- You can't change someone else's rules, but you can switch single ones off, which survives updates, or copy one to your own rules.
- A filter also says how its marks look: line, dots or corners, thickness, and the size of texts and orbs. Tick **Use my look** to draw it like your own rules instead.
- Switching off a whole group, such as "Tablets: orbs", also covers rules that later versions add to it.
- A filter is only data. Rules that this version of the plugin doesn't fully understand are left out, and it says how many.
- The server that holds the file sees your IP address, as with any download. The plugin sends nothing else about you.

To share your own rules, click **Copy my rules as a filter**, save the text as a `.json` file, fill in the name and author, and put it on GitHub or any other server with https:

```json
{ "format": 1, "name": "My filter", "author": "Me", "about": "What it is for", "updated": "2026-12-27", "league": "",
  "look": { "border": "Line", "thickness": 1.5, "inset": 5, "textSize": 0.8, "orbSize": 0.42 }, "rules": [ ... ] }
```

**[Writing a filter](docs/FILTERS.md)** describes the format, everything a rule can ask for, and where to find the ids, with examples. It is written so that you can also hand it to an AI assistant and tell it what you want marked.

## Rules made by a program

A program can add rules by writing `config/import.json`: `{"group": "Tablets", "replaces": ["old rule name"], "rules": [...]}`. The plugin replaces that group (and its parts, such as "Tablets: Abyss"), keeps all other rules, keeps what you switched off, and saves the rules from before as `rules.json.before-import`.

Mod data comes from [RePoE](https://github.com/repoe-fork/repoe-fork). The orb pictures are the game's own art, from poe.ninja.
