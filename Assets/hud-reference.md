# HUD reference: layout and function

Source: one gameplay screenshot from Shadowrun (2007), 1965×1080, supplied by Chris
on 2026-12-06. This is a **layout and function reference only**. UnityPB's HUD must
be original: no icons, palette, typeface, wording or panel shapes copied from it.
What is worth taking is *where things sit, what they tell you, and why*.

Confidence tags: **[seen]** is plainly visible. **[likely]** is inferred from the
image plus the manual summary in `docs/feature-gap.md`. **[guess]** is a guess and
should be checked against more footage before anything is built on it.

## Overall layout

```
+--------------------------------------------------------------+
| [item 1]                                   (o) [ability] ... |
| [item 2]                                       [weapon 50/295]|
| Callout text from a teammate                                  |
|                                                              |
|        <(o) off-screen marker      ( crosshair )             |
|                                                              |
| o                                                     |#|    |
| o                                                     |#|    |
| o   pips      ^ team/zone                         3:12|#|    |
| o            Main Plaza                               +      |
+--------------------------------------------------------------+
```

- Everything hugs the four corners; the centre third is empty except the
  crosshair and a world marker. The view is unobstructed.
- Left side = **you and your team** (items, callouts, resource pips, location).
  Right side = **what you can do right now** (ability, weapon, ammo, health, time).
- Panels are small, square, semi-transparent and share one accent colour. Text is
  used only for numbers, the callout and the place name.
- The first-person weapon viewmodel fills the bottom-right, and the health bar sits
  *beside* it rather than over it.

## Elements

### 1. Item / tech slots, top-left [seen; meaning likely]
Two stacked square tiles, one above the other. Top shows a head/face symbol, bottom
a circular arrow. Probably the two **secondary equip slots** (tech or magic carried
in addition to the selected ability). The circular arrow reads as a revive/recall
type ability **[guess]**. No count or cooldown is visible on either, so they are
either passive or ready.

*UnityPB mapping:* two of the four ability slots planned in `CLAUDE.md`. Each tile
needs a ready / cooling / no-energy / suppressed state (suppressed for the planned
tech field that blocks magic).

### 2. Teammate callout, under the item slots [seen]
Yellow-green text: `<teammate>: four enemies <place>`. A contact report with a
count and a **named map location**. Most likely triggered by a teammate's quick
command (the manual lists call-for-backup / report-contact / call-for-revive on the
d-pad) **[likely]**. Probably fades after a few seconds **[guess]**.

*UnityPB mapping:* a short-lived team message feed. Needs named map zones (see 7)
to produce the place name. Cheap to build and very good for teamplay, especially
on mobile where voice chat is rare. Not present today.

### 3. Selected ability, top-right [seen; dots likely]
A square tile with an ability symbol, and **three small dots** in a column to its
left. The dots are most likely the ability's **resource cost or charges**
**[likely]**; they match the colour of the pips in element 6, so "costs three of
those" is the best reading.

*UnityPB mapping:* the active ability slot. Show its essence cost in the same visual
unit as the essence display, so the player can compare at a glance.

### 4. Weapon and ammo, top-right under the ability [seen]
A weapon silhouette with `50/295`: rounds in magazine / reserve. No fire mode or
reload prompt visible in this frame.

*UnityPB mapping:* `WeaponData` (name, icon) plus magazine and reserve from the
weapon component. Today `Marker` has no magazine model; that is the gap. Flash or
recolour the magazine number when low, and show a reload state.

Note the grouping: **ability over weapon**, both top-right. The two things you
choose between in a fight sit together, away from the vitals.

### 5. Crosshair, centre [seen]
A thin, faint circle with a short brighter arc on one side. The circle is likely
the **spread/bloom** indicator **[likely]**; the brighter arc could be a hit marker
or damage-direction cue **[guess]**. A small red mark sits above it in the scene,
probably an enemy/target marker in the world **[guess]**.

*UnityPB mapping:* a spread-sized reticle driven by the weapon's current spread,
plus a hit marker. Keep it thin on mobile; it already shares space with the touch
look area.

### 6. Column of pips, bottom-left [seen; meaning likely]
Seven gold circles stacked vertically. Best reading: the **magic/tech resource
pool** in whole units (essence in the source) **[likely]**. The manual describes
three states for that resource (available, locked by what you carry, spent and
regenerating); all seven here look identical, so this frame shows a full pool.

*UnityPB mapping:* the **essence** pool. Two options:
- Discrete pips (as here): very readable, works well at small sizes and on
  phones, pairs naturally with ability costs shown as dots (element 3).
  **Chosen**, on the strength of the buy menu: see
  [buy-menu-reference.md](buy-menu-reference.md), which shows every ability
  priced in these same pips. A shared unit is the whole argument — "this
  costs two of those" needs no number.
- A bar: finer-grained, better if essence regenerates smoothly. Tried first,
  and replaced. The objection it answered — that essence refills
  continuously and pips quantise it — is instead handled by filling the
  leading pip fractionally.
The locking model is now the model, and pips make it easy, as this said they
would: locked pips drawn in a different hue at the *top* of the column, spent
pips empty, available pips full.

### 7. Team / zone indicator and place name, bottom-left [seen; meaning likely]
A small cluster of triangle markers above the text `Main Plaza`. The text is the
**name of the zone you are standing in** **[likely]**. The triangles look like a
compact **direction indicator for teammates or objectives** rather than a full
minimap **[guess]**.

*UnityPB mapping:* named trigger volumes per map area ("Courtyard", "Roof", ...)
feed both this label and the callouts in element 2. The test arena would need a
few named zones. A full minimap is optional; this frame suggests the source did
without one.

### 8. Off-screen marker, mid-left [seen; meaning likely]
A white circular icon with a face/skull symbol and an arrow pointing left, pinned
to the screen edge area. It marks **something important outside the view**,
probably a teammate, possibly a downed one waiting for a revive **[likely]**.

*UnityPB mapping:* screen-edge indicators for downed teammates (bleed-out 20 s,
3 s hold to revive is the draft) and later for an objective. Show remaining
bleed-out time on the marker so teammates can prioritise.

### 9. Health bar, bottom-right [seen]
A tall vertical bar with an outlined frame. The green fill is current health; the
darker red section above it is health lost. Roughly 80–85% full in this frame.
Vertical rather than horizontal, tucked against the right edge beside the weapon
viewmodel.

*UnityPB mapping:* **built**, 2026-12-06, as `HealthBar`, once `Health` became
100 points. Three departures from the above, all for the same reason:

- **Bottom-centre, not bottom-right.** On touch, bottom-right is fire and jump —
  the mobile clash this document warns about, and the one that already moved
  essence to the top-left and the clock to the top-centre. Bottom-centre is
  empty on both devices, so one layout serves both and nothing has to branch.
- **Horizontal, not vertical**, which is simply the shape that fits the space
  that was free.
- **The track is the lost portion**, rather than a second driven fill: what
  shows through behind the fill *is* the damage taken, in a darker red, which is
  what the note above asks for. With no passive regen, that reading matters.

A tick every 25 HP is in, and it does more than help read damage values: it
turns "about half" into "two more of those". The number is printed beside the
bar rather than over it, because a label on a fill that changes colour
underneath is the one place this HUD would have had to fight itself for
contrast.

A bar and not the pips the essence meter uses, deliberately. Essence is spent
in whole named amounts — *this costs two of those* — so quantising it is the
useful thing. Damage arrives in arbitrary numbers: 20 from a torso hit, 40 from
a head, 17 from the same gun at forty metres. Pips would round all of that into
the same picture. What you need from health is "how much of me is left" and
"will the next one kill me", and a continuous bar answers both.

### 10. Round timer, left of the health bar [seen]
`3:12`, small, bottom-right. Round time remaining **[likely]**.

*UnityPB mapping:* **built**, 2026-12-06, as `RoundTimer`. Needed a round length
first: rounds ended only by elimination, so "time remaining" was not a number the
game had. `RoundManager.roundLength` is 180 s and running out is a **draw**, not a
win for whoever has most bodies left — that is a design decision and not one to
smuggle in behind a clock.

**Moved to top-centre.** Bottom-right is fire and jump on touch, the same clash
that moved essence to the top-left. Top-centre is clear on both devices and is
where the genre usually puts a round timer.

This document said "hide it in free roam", and that turned out to be half
right. Free roam has no deadline, so it shows a **dimmed count-up** instead —
how long you have been at it. Chris asked for that once he found the clock
invisible while testing alone, which it was: bots are off by default, so every
solo session is free roam and there was nothing to count down to. Only between
rounds is the label hidden outright.

The two modes are kept visibly apart on purpose. A countdown is bright and
warns near the end; a count-up is faint, because nothing happens when it gets
anywhere, and a clock that looks like a deadline and is not is worse than no
clock.

This entry used to add "under Fusion it must come from networked tick state, not
a coroutine", which was right and is honoured: the time left is derived from the
tick the round started on, not counted down, so the only thing that has to become
networked state is that one number.

### 11. Plus icon, under the health bar [seen; meaning guess]
A small yellow plus. Likely signals that **healing is available or in progress**
(a health station or healing ability nearby, or a heal being received) **[guess]**.

*UnityPB mapping:* a heal-available / being-healed cue next to health. Fits the
"healing only from abilities, pickups and teammates" rule, because the player has
no other way to know a heal is coming.

## What is *not* on this HUD

Worth noting because it was clearly a choice:

- **No money display** in combat. Money probably only appears in the buy menu.
- **No scoreboard or team-alive count** visible. Likely on a held button.
- **No kill feed** in this frame (may simply be empty).
- **No minimap.** Location comes from the place name and callouts instead.
- **No ability cooldown timers** visible; nothing is cooling down here.

## Suggested HUD for UnityPB (original)

| Corner | Contents | Depends on |
| --- | --- | --- |
| Top-left | Up to 3 secondary ability slots; team message feed below | Ability system, team messages |
| Top-right | Active ability with essence cost; weapon icon and mag/reserve | `AbilityData`, weapon magazine model |
| Centre | Spread reticle, hit marker; screen-edge markers for downed allies | Spread value, Downed state |
| Bottom-left | Essence pips; current zone name | essence pool, named zones |
| Bottom-right | Vertical 100 HP bar with lost-health shading; round timer; heal cue | HP rewrite, `RoundManager` |

**Mobile clash.** On touch the bottom-right is already taken by fire and jump, and
the bottom-left by the move stick and crouch (see `CLAUDE.md`, Controls). The
source layout puts health and essence exactly there. On touch, move health and the
timer to the top-centre or the right edge above the buttons, and essence above the
stick, or into the top-left with the ability slots. Decide this before laying out
the Canvas, because HUD child order is already load-bearing for touch input.

**Original look.** Pick our own accent colour, our own icon set and our own
typeface. A good test: a screenshot of our HUD should not be recognisable as this
game's if the scene behind it were blanked.

## Built against this, so far (2026-12-06)

Only two of the elements above exist yet. Both departed from the source layout,
and the reasons are the useful part:

- **Essence, element 6.** Built as `EssenceMeter`: a column of pips, the leading
  one part-lit so smooth regeneration still reads, and reserved pips drawn in a
  different hue at the **top** of the column — so assigning an ability visibly
  takes the top off the pool rather than eating into what you have. That is the
  point of the ability model, so the HUD had to make it visible. **Moved to the
  top-left**, per the mobile clash note: bottom-left is the stick and crouch.
- **Ability slots, element 3.** Built as `AbilitySlotTile`, one per slot, in a
  column up the **right edge above the jump button** rather than in the corners.
  On touch the tile is the button, so it has to be under the thumb that is
  already on fire and jump; and "right side = what you can do right now" is this
  document's own reading of the layout. A bracket down one side and the key it
  answers to beside it, after the source's paired slot tiles.
- **The cost dots, element 3** — guessed here as "the ability's resource cost"
  and confirmed by the buy menu. Built, and as **two** rows rather than one,
  because the buy menu shows two prices for every ability: gold for what a use
  costs, pale for what it holds while carried or running. A tile with no gold
  pips and two pale ones is free to use and costs a fifth of your pool to carry.
- **Text, at last.** TextMesh Pro's essential resources were extracted from the
  ugui package and committed under `Assets/TextMesh Pro` on 2026-12-06, so a
  fresh clone needs nobody to run `Window > TextMeshPro > Import TMP Essential
  Resources`. Each tile therefore carries two labels: the ability's **name**,
  to the left of the tile and right-aligned so every name ends at the same
  place, and the **key** as a digit in the corner rather than that many dots.
  The name is the one thing the pips cannot say — "costs two, holds none" does
  not tell you it is Teleport — and it is what the source prints beside its own
  slot tiles. State is still colour: ready, too expensive, running, empty, with
  the name tinted to match so an ability you cannot afford reads as one piece.

Two rules came out of building it. The key digit is **hidden on touch**: there
is no 2 key on a phone, where the tile is the button. And no label is ever a
raycast target, because an ability name is a wide invisible rectangle lying
across the touch look area, which would swallow the drag that turns the camera.

Still no text anywhere else. Numbers for essence, health and ammo stay on the
debug HUD, and the source does not print them either — the pips are the number.

One reading is now confirmed rather than inferred: "No ability cooldown timers
visible; nothing is cooling down here" is not a quiet frame. There are no
cooldowns in the source at all — the manual never mentions one, and the buy menu
prices every ability in essence instead — and UnityPB has adopted that, so no
element of this HUD will ever show one.

## On how close to the source this should look

Chris has asked for the HUD to sit closer to these screenshots, and the structure
above does: tiles with brackets, a pip column, prices in pips, an accent colour on
dark panels. That is the generic grammar of the genre and there is nothing to
protect in it.

What stays ours is the part that actually identifies the original: its specific
burnt-orange on red-brown, the notched hexagonal panel outlines, the corporate
chevron motif, and the typeface. The colours here are serialised fields on
`EssenceMeter` and `AbilitySlotTile`, so the palette is a knob rather than a
rewrite.

The "Original look" test above still stands and is still the one to
apply: blank the scene behind a screenshot of our HUD, and it should not be
mistaken for theirs.
