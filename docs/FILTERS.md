# Writing a filter

A filter is one JSON file with a list of rules. Each rule says which items it is for and what to draw on them. This page describes everything a filter can do in ItemHighlight 0.7.0, for people and for AI assistants.

- [A small filter](#a-small-filter)
- [How items are matched](#how-items-are-matched)
- [The file](#the-file), [rules](#rules), [mods](#mods), [waystone totals](#waystone-totals), [what is drawn](#what-is-drawn)
- [Finding ids](#finding-ids)
- [Examples](#examples)
- [What a filter can't do](#what-a-filter-cant-do)
- [Testing and sharing](#testing-and-sharing)
- [For AI assistants](#for-ai-assistants)

You don't have to write JSON by hand: make rules in the plugin's window, then click **Copy my rules as a filter** in the **Filters** tab.

## A small filter

Marks rare rings that have at least 60 life and at least one of two resistances of 30% or more:

```json
{
  "format": 1,
  "name": "Good rings",
  "author": "Me",
  "rules": [
    {
      "name": "Life and a resistance",
      "label": "keep",
      "color": "#40E060",
      "items": [{ "id": "class:Ring", "name": "All: Rings" }],
      "rarities": [2],
      "mods": [
        { "mod": "IncreasedLife", "need": "Must", "min": [60] },
        { "mod": "FireResistance", "need": "Some", "min": [30] },
        { "mod": "ColdResistance", "need": "Some", "min": [30] }
      ],
      "atLeast": 1,
      "why": "Has {mods}"
    }
  ]
}
```

## How items are matched

1. A rule matches an item only if **every** condition in it holds. A condition that isn't there doesn't matter.
2. There are three kinds of rules, and each kind is matched on its own:

| Kind | How to make one | On one item |
|---|---|---|
| Border | the normal kind | only the **first** that matches |
| Orb | has an `icon` | only the **first** that matches |
| Note | has `"also": true` and no `icon` | the first **two** that match |

3. "First" means the order in the file, from the top. **Put the more special and more valuable rules above the general ones.** With several filters, the order of the filters in the plugin comes first.
4. A rule without any condition never matches.

There is no "or" between conditions. Write two rules instead. Inside a rule, `items` and `rarities` are lists of which one has to fit, and `Some` mods are an "at least N of these".

## The file

| Field | Type | Meaning |
|---|---|---|
| `rules` | list | **Required.** The rules, best first. At most 5,000 |
| `format` | number | The layout of the file. Always `1` |
| `name` | text, up to 60 characters | Name of the filter; without it, the file's name is shown |
| `author` | text, 40 | Who made it |
| `about` | text, 400 | What it is for. Shown before someone subscribes |
| `updated` | text, 30 | Date of this version, for example `2026-12-27` |
| `league` | text, 60 | The league it is for |
| `look` | object | How its marks are drawn, see [the look](#the-look) |

The file has to be valid JSON in UTF-8, no bigger than 4 MB. Texts that are too long are cut off. A plain list of rules (`[ ... ]`) works too.

**A rule with an unknown field, orb or total is left out completely**, and the plugin shows how many were. This is on purpose: without one of its conditions, a rule would mark too many items. So don't add fields of your own, such as comments, to rules, items or mods.

## Rules

### Conditions

| Field | Type | The item fits if |
|---|---|---|
| `items` | list of `{ "id", "name" }` | it is one of these. `id` is a base item (`Metadata/Items/Rings/FourRing6`) or a whole class (`class:Ring`). `name` is only shown in the editor. Up to 100 |
| `rarities` | list of numbers | its rarity is one of these: `0` normal, `1` magic, `2` rare, `3` unique |
| `mods` | list | its mods fit, see [mods](#mods). Up to 100 |
| `atLeast` | number, usually 1 | it has at least this many of the `Some` mods |
| `minSum` | number, usually 0 | the weighted sum of the `Sum` mods is at least this |
| `minAffixes` | number | it has at least this many prefixes and suffixes |
| `maxAffixes` | number | it has at most this many prefixes and suffixes |
| `openPrefix` | true | there is room for another prefix |
| `openSuffix` | true | there is room for another suffix |
| `corrupted` | true or false | it is corrupted (`true`), or isn't (`false`) |
| `minUses` | number | it is a tablet with at least this many uses left. A new one has 10 |
| `totals` | object | it is a waystone whose totals are at least these, see [waystone totals](#waystone-totals) |

- Implicits and mods from corruption don't count as prefixes or suffixes.
- Room: magic items have one prefix and one suffix. Rare items have three of each, but rare tablets and jewels only two. Normal items count as having room, uniques never do.

### Marks

| Field | Type | Meaning |
|---|---|---|
| `name` | text, 80 | Name in the list of rules |
| `group` | text, 40 | Heading in the list. Rules that stand together and have the same group are shown under it, and can be switched off at once |
| `on` | true or false, usually true | `false` offers the rule switched off |
| `color` | text, usually `#40E060` | Color of the border and the label, as `#RRGGBB` |
| `tier` | text | `S`, `A`, `B`, `C` or `D`: the colors of a price tier, instead of `color` |
| `label` | text, 16 | Short text on the item, such as a price |
| `icon` | text | Makes it an orb rule: `transmute`, `augment`, `regal`, `alchemy`, `exalt`, `vaal` or `novaal` |
| `also` | true | Makes it a note, shown along with other marks |
| `why` | text, 200 | The reason, shown in the item's tooltip |

`why` and `label` can hold placeholders:

| Placeholder | Where | Becomes |
|---|---|---|
| `{mods}` | `why` | the item's mods that the rule asks for (not the `Not` ones) |
| `{totals}` | `why` | the item's totals that the rule asks for |
| `{sum}` | `why` and `label` | the item's weighted sum |

## Mods

| Field | Type | Meaning |
|---|---|---|
| `mod` | text | **Required.** The id of the mod type, from [mods.tsv](mods.tsv) |
| `need` | text, usually `Must` | `Must`, `Some`, `Not` or `Sum`, see below |
| `min` | list of numbers | The least each number of the mod may be, in the order of its text. `null` for any. Without it, any roll fits |
| `weight` | number, usually 1 | Only for `Sum`: what one point of the mod adds. Can be negative |
| `text` | text | Only shown to people. If it has no `#` in it, `{mods}` uses it as a short name |

| `need` | The item |
|---|---|
| `Must` | has to have it |
| `Some` | has to have at least `atLeast` of all the `Some` mods in this rule |
| `Not` | must not have it. With `min`, only a roll that high is forbidden |
| `Sum` | gets the mod's **first** number times `weight` added to its sum. It needs at least one of the `Sum` mods, and a sum of at least `minSum` |

- Numbers are the ones the game shows on the item, not a tier. In "#% reduced ...", a bigger number is a bigger reduction.
- If a mod has several numbers, `min` has a place for each: "Adds # to # Fire Damage" at 10 or more to anything is `[10, null]`.
- With negative weights, set `minSum` too: it is 0 if you leave it out.

## Waystone totals

The totals at the top of a waystone's tooltip, in percent. All that are listed have to be reached.

| Key | Total |
|---|---|
| `eff` | Monster Effectiveness |
| `mrar` | Monster Rarity |
| `iir` | Item Rarity |
| `pack` | Pack Size |
| `drop` | Waystone Drop Chance |

Waystone bases are `Metadata/Items/Maps/MapKeyTier1` to `MapKeyTier16`, the class is `class:Map`. Tablets are `class:TowerAugmentation`.

## What is drawn

- **Border rule:** a border, and the `label` at the top left.
- **Orb rule:** the orb's picture at the bottom left. `novaal` draws nothing. It stops the orb rules below it, for example to keep a valuable map from getting the Vaal Orb.
- **Note:** the `label` at the bottom right. An item without a border rule also gets a border from its first note. A note that asks for less of the same totals than the one before it is left out.
- **Tooltip:** the `why` of all of them, in place of the item's flavor text.

### The look

| Field of `look` | From, to | Usually | Meaning |
|---|---|---|---|
| `border` | | `Line` | `Line`, `Dotted` or `Corners` |
| `thickness` | 1, 6 | 1.5 | Thickness of the border in pixels |
| `inset` | 0, 12 | 5 | Distance from the edge of the item's cell in pixels |
| `textSize` | 0.5, 1.5 | 0.8 | Size of labels, as a share of the overlay's text |
| `orbSize` | 0.25, 0.7 | 0.42 | Size of orbs, as a share of a cell |

It is the same for the whole filter. Players can choose their own look instead.

## Finding ids

The lists are tab-separated text with a heading, made from the game's data. Search them for the text you see in the game.

| List | Columns |
|---|---|
| [items.tsv](items.tsv) | `id`, `name`, `class`, `class name`. Put `class:` before the `class` to mean all of it |
| [mods.tsv](mods.tsv) | `mod`, `slot` (prefix, suffix, corrupted), `text`, `numbers` (lowest to highest roll of each number), `rolls on` (item classes) |
| [other-mods.tsv](other-mods.tsv) | `mod`, `slot`, `text`, `numbers` of mods that don't roll normally: implicits, uniques, crafting |

- In `text`, each `#` is a number, and ` / ` is a line break. A mod with several lines is one mod; its numbers are counted through all lines.
- Different mods can have nearly the same text. "#% increased Rarity of Items found" is `ItemFoundRarityIncrease` as a suffix and `ItemFoundRarityIncreasePrefix` as a prefix. To accept both, use `Some` or `Sum` with both.
- An id can mislead, so go by the text: `RitualRareMonsters` is about magic monsters.
- Waystone mods also have lines that the game doesn't show, such as "#% more Waystones found in Area". They make up the totals.

## Examples

Each of these goes into `rules`.

**A weighted sum.** Resistances count fully, resistance to all elements three times. The label shows the result:

```json
{ "name": "Resistances 80+", "label": "{sum}", "tier": "B", "items": [{ "id": "class:Ring" }, { "id": "class:Amulet" }], "rarities": [2],
  "mods": [
    { "mod": "FireResistance", "need": "Sum" }, { "mod": "ColdResistance", "need": "Sum" }, { "mod": "LightningResistance", "need": "Sum" },
    { "mod": "AllResistances", "need": "Sum", "weight": 3 }
  ],
  "minSum": 80, "why": "{sum}% resistance: {mods}" }
```

**A tablet with a price.** Full uses, not corrupted, one mod at a high roll and another at any:

```json
{ "name": "Omens 65+ and Rerolls", "label": "300", "tier": "S", "group": "Tablets: Ritual",
  "items": [{ "id": "Metadata/Items/TowerAugment/RitualAugment", "name": "Ritual Tablet" }], "rarities": [2], "corrupted": false, "minUses": 10,
  "mods": [{ "mod": "RitualOmenChance", "need": "Must", "text": "Omens", "min": [65] }, { "mod": "RitualAdditionalReroll", "need": "Must", "text": "Rerolls" }],
  "why": "Worth 300 Chaos: {mods}" }
```

**A waystone by its totals,** and a note next to its price:

```json
{ "name": "Monster Rarity 60+", "label": "40", "tier": "B", "items": [{ "id": "Metadata/Items/Maps/MapKeyTier15" }], "rarities": [2], "totals": { "mrar": 60 }, "why": "Worth 40 Chaos: {totals}" }
```

```json
{ "name": "Good for Ritual", "label": "Rit", "also": true, "color": "#FF8A80", "items": [{ "id": "class:Map" }], "totals": { "pack": 30 }, "why": "Good for Ritual: {totals}" }
```

**Which orb to use next.** The first keeps the second away from good maps:

```json
{ "name": "Don't corrupt", "icon": "novaal", "items": [{ "id": "class:Map" }], "rarities": [2], "corrupted": false, "totals": { "mrar": 60 } }
```

```json
{ "name": "Corrupt full maps", "icon": "vaal", "items": [{ "id": "class:Map" }], "rarities": [2], "corrupted": false, "minAffixes": 6, "why": "Corrupt: six mods and nothing special" }
```

**Room for one more suffix:**

```json
{ "name": "Exalt for a suffix", "icon": "exalt", "items": [{ "id": "class:TowerAugmentation" }], "rarities": [2], "corrupted": false, "minUses": 10, "maxAffixes": 3, "openSuffix": true, "why": "Exalt: a suffix is still free" }
```

**None of two mods:**

```json
{ "name": "Fast boots without resistances", "color": "#60C8FF", "items": [{ "id": "class:Boots" }],
  "mods": [{ "mod": "MovementVelocity", "need": "Must", "min": [25] }, { "mod": "FireResistance", "need": "Not" }, { "mod": "ColdResistance", "need": "Not" }] }
```

## What a filter can't do

- Mark items on the ground or change what drops. It marks items in the stash, the inventory, the equipment and the War Spoils window.
- Hide items, play sounds, click, or anything else but draw. A filter is only data.
- Look up prices. A price is just the text in `label`, so it is as old as the filter.
- Ask for the **most** a number may be. Only minimums exist, but `Not` with `min` forbids high rolls.
- Ask for item level, quality, sockets, defences, damage, requirements, stack size or a mod's tier.
- Ask for a unique by its name. Use its base item and rarity `3`.

## Testing and sharing

1. Save the text as a `.json` file and put it on GitHub, in a Gist, or on any server with https.
2. In the plugin, open the **Filters** tab, paste the link and click **Look up**. It shows the number of rules, how many were left out, or what is wrong with the file. Links to a page on GitHub work as they are.
3. Click **Subscribe**. Subscribers get changes within about an hour, or with **Check now**. GitHub can take up to five minutes to serve a new version. A link to one commit never changes.

To try a file on your own computer first, run `python -m http.server` in its folder and look up `http://127.0.0.1:8000/my-filter.json`.

**Paste** in the **Rules** tab also takes rules, but it doesn't complain about unknown fields, so it isn't a test.

## For AI assistants

If someone asks you to write or change a filter:

1. **Never guess an id.** Get every `mod` from mods.tsv (or other-mods.tsv) and every item `id` from items.tsv. A wrong id isn't reported as an error, the rule just never matches. If you can't open the lists, ask the person for the lines you need. Direct links:
   - `https://raw.githubusercontent.com/APXEOLOG/GameHelper2-ItemHighlight/main/docs/mods.tsv` (85 KB)
   - `https://raw.githubusercontent.com/APXEOLOG/GameHelper2-ItemHighlight/main/docs/items.tsv` (470 KB)
   - `https://raw.githubusercontent.com/APXEOLOG/GameHelper2-ItemHighlight/main/docs/other-mods.tsv` (390 KB)
2. Check in `rolls on` that the mod can be on that kind of item, and in `numbers` that your `min` can be reached.
3. Use only the fields on this page, spelled exactly like this. One unknown field, a comment field included, and the whole rule is left out.
4. Order the rules: special before general, valuable before cheap, `novaal` before `vaal`. For each rule, ask whether one above it already takes all its items.
5. For "A or B" conditions, write one rule for each. For "at least N of these", use `Some` with `atLeast`.
6. Don't invent prices. Ask where they come from, and set `updated` to the day they were collected.
7. If something isn't possible, say so and name the closest thing that is. See [what a filter can't do](#what-a-filter-cant-do).
8. Answer with one complete, valid JSON file: no comments, no trailing commas, nothing left out with "...". Fill in `why`, so that players see the reason in the game.
9. Tell the person to check it with **Look up**, and that the number of rules it shows should be the number you wrote, with none left out.
