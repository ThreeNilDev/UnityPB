# Buy menu reference: weapons, magic, tech, team

Source: five Shadowrun (2007) screenshots of the round-start buy menu, sent by Chris
on 2026-12-06. As with [hud-reference.md](hud-reference.md), this is a reference
for **how the menu works and what it shows**, not something to copy. Names, prices,
icons and palette below are the source game's, recorded so we can reason about
them; UnityPB needs its own.

Everything here is **[seen]** in the screenshots unless tagged **[inferred]**.
The screenshots come from a YouTube video, so only the highlighted row on each page
has its details visible. **Stats for every other item are unknown for now**; Chris
is looking for a source.

## When it appears

- At the **start of each round**, while `Waiting for round to start...N` counts down
  bottom-right. The game world stays visible, tinted, behind the menu.
- It stays usable **after the round starts**: two frames show the round clock
  (`3:52`, `3:39`, `3:32`) running with the menu still open. So buying is not locked
  to the countdown **[inferred: probably only near spawn or for a short time]**.
- The HUD stays drawn around it: LB/LT slots top-left with the item names printed
  beside them, RB slot and weapon top-right, zone name bottom-left.

## Structure

1. **Root menu**: a ring-framed list with the cash total on top (`$2500 CASH`) and
   four entries: **WEAPONS, MAGIC, TECH, TEAM**.
2. **Category page**: two panes. Left is a list of name + cost; right is a detail
   card for the highlighted row with `PRESS A TO PURCHASE`, an icon, stats and a
   one-line description. Footer: `B BACK`, `A SELECT`.
3. Rows you **cannot afford are greyed out** but still listed and still selectable
   for reading their details.
4. Cash sits at the top of every page, so you always see what you have left.

## Weapons tab

| Weapon | Cost |
| --- | --- |
| SMG | $500 |
| Rifle | $500 |
| Shotgun | $750 |
| Katana | $1000 |
| Minigun | $1250 |
| Sniper Rifle | $2500 |
| Rocket Launcher | $5000 |

Detail card: weapon silhouette and **five stat bars of 7 segments**: Damage,
Accuracy, Rate of Fire, Ideal Range, Ammo count. For the Rifle they read roughly
Damage 2, Accuracy 6, Rate of Fire 5, Ideal Range 6, Ammo count unclear (all
segments look dim). **All other weapons: stats unknown.** The pistol is free and
always carried (`12/108` before any purchase). A bought SMG arrives with `50/300`.

## Magic tab

| Magic | Cost |
| --- | --- |
| Tree of Life | $2000 |
| Resurrect | $2000 |
| Strangle | $2000 |
| Gust | $2000 |
| Smoke | $2000 |
| Teleport | $2250 |
| Summon | $3000 |

Detail card: icon, then two pip rows:
- **Each use**: gold pips, the essence spent every cast (Strangle: 2).
- **Essence Held**: white pips, **how much of the essence pool the magic uses**
  (Strangle: 2). Confirmed by Chris: the white pips are its usage.
- A one-line description (Strangle: "Choke off paths and trap enemies").

Seen only for Strangle. **Each-use, held and description for the other six magics:
unknown.**

The gold pips are the same as the 7-pip column bottom-left of the HUD, which
settles what that column is: the essence pool.

## Tech tab

| Tech | Cost |
| --- | --- |
| Glider | $2000 |
| Enhanced Vision | $2000 |
| Smartlink | $2000 |
| AntiMagic Generator | $1500 |
| Wired Reflexes | $2000 |

Detail card: icon, **Essence loss** (Glider: None), and a description (Glider:
"Jump higher & fall slower"). Tech has no per-use cost shown; its price in magic
terms is the essence it removes from your pool while carried.

Seen only for Glider. **Essence loss and description for the other four techs:
unknown.**

## Team tab

A roster: **TEAMMATE | MAGIC | TECH**. One row per teammate (eight names in the
frame). Each row shows the **full icon set** of 7 magics and 5 techs, with owned
ones lit and the rest dimmed, so you can read the team's whole loadout at a glance:
several teammates carry Resurrect, one carries Enhanced Vision, nobody has Smoke.
The footer action is **A GIFT** instead of Select: you pick a teammate to give them
money (the manual says in $250 steps).

This is a team-composition tool as much as a shop: it answers "does anyone have
revive?" before the round starts.

## What one round of buying looked like

Reading the frames in order:

1. Round start: **$2500**, pistol only, a Grenade already on LB (two of them).
2. Bought **Enhanced Vision** ($2000), which went to LT. Cash **$500**.
3. Weapons page: only SMG and Rifle are affordable at $500; the rest are greyed.
   Bought the **SMG**, which replaced the pistol in the weapon slot (`50/300`).
4. A later round: cash **$3130**, Enhanced Vision and SMG still held. So **money and
   purchases carry over** between rounds. After the SMG the balance was $0, so the
   $3130 was earned since (kills, revives, round result) or is a per-round grant
   plus earnings **[inferred]**; the odd amount says it is not a flat allowance.

## Slots

- **Weapon** (top-right): one primary, replacing the free pistol **[inferred: the
  pistol is probably still reachable]**.
- **LB, LT, RB**: three slots for grenades, magic and tech. Grenades come in a pair
  (the manual says two with every purchase).
- Nothing in the frames shows what happens when all three are full.

## Mapping to UnityPB

| Source | UnityPB today | What it would need |
| --- | --- | --- |
| Cash, carried between rounds | No currency | A per-player `[Networked]` balance, awarded at round end and for events |
| Weapons with 5 stat bars | `WeaponData` exists, no magazine | Price, magazine/reserve, and normalised stats for the card |
| Magic: each-use cost + amount held | **Built.** `AbilityData.EssenceCost` and `EssenceInvested` | Nothing; the HUD tiles already draw both as pip rows |
| Tech: essence loss, no use cost | **Built.** `EssenceLocked`, with `EssenceCost` 0 | Nothing; `WiredReflexesAbility` is exactly this |
| Three ability slots + weapon | Four, as the array length | Decide 3 or 4 when the buy menu is designed |
| Team tab with gifting | Nothing | Roster read from team list; gift is one RPC |
| Menu usable after round start | `RoundManager` coroutine | A buy window: time limit, spawn zone, or both |

## Decisions this raises

Three of these have since been settled; the rest are still Chris's call.

1. **Is there a buy system at all?** `CLAUDE.md` says undecided and not to build one
   without asking. These screenshots show the source used money as the glue for
   everything: loadout, team support (gifting) and rewarding healers. Without a buy
   step, loadouts would have to come from the type (race) or a free pick per round.
   **Still open.**
2. ~~**Essence model: cooldowns or held + per-use?**~~ **Settled 2026-12-06:** held
   plus per-use, and no cooldowns anywhere. These screenshots were part of the
   evidence — the source shows both numbers on every magic and a cooldown on none.
   See the design decisions in `CLAUDE.md`.
3. **Three slots or four?** The source has three (LB, LT, RB) plus the weapon;
   `CLAUDE.md` drafts four. **Deferred rather than decided:** the slot count is the
   length of the loadout array, so it is one number in the inspector and nothing in
   code depends on it. Worth settling when the buy menu is designed, not before.
4. **Buy window.** Countdown only, a fixed time into the round, or only near spawn.
   **Still open.**
5. **Does money carry over, and how is it earned?** Carry-over makes a losing team
   poorer unless there is a loss bonus. **Still open.**
6. **Mobile.** A two-pane list with a detail card works on a phone if rows are
   tap targets of at least ~48 px and the detail card shows on tap, not on hover. A
   ring-shaped frame wastes space on a narrow landscape screen; a full-height side
   panel would suit touch better. **Still open.**

## What this document has already changed

The two pip rows are the most useful thing in these screenshots, and they are
built. `AbilitySlotTile` draws each slot's price as the source's buy menu does:
a gold row for what a use costs and a pale row for what the ability holds while
it is carried or running. `EssenceMeter` draws the pool in the same pip unit,
taken from the meter itself so the two cannot drift apart, which is what makes
"this costs two of those" readable without a number.

That split was not invented for the HUD — it is the shape of `AbilityData`, and
these screenshots are part of why.

## Keeping it original

Our version should differ in names, icons, palette, frame shape and wording. The
useful ideas are generic and fine to reuse: cost always visible, greyed rows you
can still inspect, the per-use vs reserved cost shown as two pip rows, and a team
loadout grid with gifting.

## What has been built from this (2026-12-06)

**The menu's shape, with none of its economy.** `BuyMenu` on the HUD canvas,
opened with Tab, draws four pages — Weapons, Magic, Tech, Types — as a list
pane and a detail card with the two price rows, which is the structure
recorded above. What it does not have is money, a purchase, or any change to
a loadout, because decision 1 is still open and an economy would settle it by
accident.

Three departures from the source, all deliberate:

- **Types replaces Team.** A roster of other players is not something this
  game has, and the four types are the thing most worth being able to read in
  one place. The team tab and its gifting stay in the table above as the plan.
- **Every entry is listed with a build status**: Built, Part built, or Not
  built yet, as a colour down the rows and in words on the card, with a
  `MISSING` line naming what is absent. That is the whole reason the screen
  exists — Chris asked for it as a visual representation of what is left —
  and it is the same idea as this document's point 3, where unaffordable rows
  stayed listed and readable. Different reason, same courtesy.
- **Nothing planned is priced.** This document already records that stats and
  costs for everything but the one highlighted row are unknown, and the manual
  has no ability costs at all. So a planned entry reads `not costed` rather
  than drawing a price nobody has chosen. An entry becomes priced by having
  its `AbilityData` assigned, and then the figures come off the asset, so the
  menu can never misquote what the HUD shows.

**Names: the source's own, as placeholders.** Reversed on the day it was
written. I first replaced all ten with originals, and Chris pointed out that
without icons or silhouettes an unfamiliar name tells you nothing — which was
right, and worse than that, I had chosen *evocative* originals when the names
in this document are mostly plain descriptions. Teleport, Resurrect, Summon,
Smoke, Gust and Glider are ordinary words; that is why they read at a glance,
and it was never Shadowrun that made them clear.

So the cards show the names recorded above, and each entry carries a
`proposedName` holding the original to swap in — Revive, Heal Totem, Snare,
Sentry, Cloak, Shove, Reflex Boost, Laser Sight, Scan, Glide, Magic Jammer.
The footer on the menu says the names are placeholders. Of the twelve, the
only ones that are really Shadowrun's rather than plain English are
**Smartlink** and **Wired Reflexes**, both tabletop coinages, and arguably
**Tree of Life**; what is recognisable is the *set*, not the words.

**Still open and untouched:** points 1, 4, 5 and 6 — whether there is a buy
system, the buy window, how money is earned and whether it carries over, and
how any of this should behave on a phone. Point 3, three slots or four, is
visible in the menu as four, which is still only the array length.

**Icons.** Each card now carries a glyph: four or five rectangles arranged by
`GlyphDrawer`, chosen from a `GlyphShape` on the entry. An up arrow for
Teleport, two barrels for the shotgun, an X for AntiMagic, a widening pulse
for Enhanced Vision. The source's cards had real icons and these are not
that — but every image in this project is already a sprite-less box, so a
glyph made of boxes costs nothing and waits on nobody, and it is what makes
a placeholder name legible. The four types get silhouettes that differ in
build rather than in detail, because how big a target each is happens to be
the actual difference between them.
