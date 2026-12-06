# Feature gap: Shadowrun (2007) vs UnityPB

What a player could do in the 2007 Shadowrun FPS that they cannot do in UnityPB
today, and what each of the four types should do differently.

**How to read this.** The "UnityPB today" column is from the code as it stands,
not from intent. Where a system half exists, it says so. Nothing here is
committed to; it is a menu, ordered at the end.

**Sourcing.** Everything about Shadowrun below comes from the official Xbox 360
manual unless marked otherwise. That is a primary source, so the ability
descriptions and race traits here are reliable. Exact costs, damage numbers and
essence pip totals are **not** in the manual and are not stated here.

**Originality.** Comparing against Shadowrun to find gaps is ordinary design
research. Shadowrun's own ability names — Teleport, Tree of Life, Resurrect,
Strangle, Smoke, Gust, Summon, Glider, Smartlink, Enhanced Vision, Wired
Reflexes, AntiMagic Generator — appear below only to say what the gap *is*. The
names proposed for UnityPB's own features are deliberately different, and the
mechanics are built around systems this project already has: stances, cover, hit
zones, the round loop.

**Those original names exist, but are not the ones on screen.** On
2026-12-06 the catalogue menu needed names, and after first replacing all ten
Chris decided the menu should show the ones below instead, as development
placeholders: without icons or silhouettes an unfamiliar name tells you
nothing. Note that the names in this section are mostly plain descriptions —
Teleport, Resurrect, Summon, Smoke, Gust, Glider — which is exactly why they
read at a glance, so the clarity was never coming from them being
Shadowrun's.

The originals are kept per entry in
`Assets/_Project/Settings/GameCatalogue.asset` as `proposedName`: Revive, Heal
Totem, Snare, Sentry, Cloak and Shove for the magic; Reflex Boost, Laser
Sight, Scan, Glide and Magic Jammer for the tech. They have to go in before
anything ships, and the menu footer says so on screen. The carve-out is
recorded in `CLAUDE.md`, which also records that it covers the menu only —
not filenames, not class names, not the HUD.

A note on the type names: `CLAUDE.md` records a decision to keep races original,
with draft names Veilborn / Freeholder / Bulwark / Lodestone. Human, Dwarf, Elf
and Troll are generic folklore names and not protectable, but they are also
Shadowrun 2007's exact playable roster. Using them is a defensible choice; it is
just a different one from what is written down. The archetypes map one to one, so
nothing is lost either way:

| Draft name | Chosen name | Archetype as drafted |
| --- | --- | --- |
| Veilborn | **Elf** | frail, high magic |
| Freeholder | **Human** | balanced, more money |
| Bulwark | **Troll** | tanky, low magic, shield |
| Lodestone | **Dwarf** | magic-drain, fast regen |

---

## 1. Movement

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Jump (A button) | **Done.** Space / pad A / on-screen button, with coyote and buffer windows. | A crouched jump stands up first and is refused with no headroom. |
| Crouch (left stick click) | **Done.** Stand / crouch / prone, with per-stance hitbox sets. | Prone is further than Shadowrun went. |
| Teleport 8 m in the direction you are moving, through walls; up or down by casting while jumping or crouched | `TeleportAbility`. | **Built**, 2026-12-06. Vertical included: airborne goes up, crouched goes down. |
| Glide, and take no fall damage | Nothing. No fall damage either. | **Missing.** Depends on jump existing. |
| Run to cover, peek from it | **Done**, and better. NavMesh run-to-cover, cover state machine, tap-a-marker to move. | Shadowrun had no cover system. This is the project's strongest system — worth protecting when netcode lands. |

## 2. Weapons and shooting

Shadowrun's full list was nine: **Pistol** (free to all, low stopping power),
**SMG** (high rate of fire, poor accuracy), **Rifle** (semi-auto, one zoom
level), **Shotgun** (lethal close, falls off hard), **Sniper Rifle** (two zoom
levels; *must* be scoped to fire or you melee instead), **Minigun** (very high
rate of fire, spin-up delay, very heavy), **Rocket Launcher** (large area, slow
reload, expensive ammo), **Katana** (moderate damage, but devastating from
behind — the target bleeds out), and **Grenade** (≈2 m blast; two free with
every buy; does not occupy the weapon slot).

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Carry and swap weapons (Y), drop one (hold Y) | One `Marker` with one `WeaponData`. | **Missing.** Needs a loadout slot model. Blocks the buy system. |
| Nine distinct weapons | One projectile marker. | **Missing.** `WeaponData` is the right seam — mostly data, not code. |
| Melee, with a backstab that causes bleed-out | Nothing. | **Missing.** Needs a swing arc and a damage-over-time path. |
| Grenades | Nothing. | **Missing.** `PaintballPool` is a usable pooling pattern. |
| Reload (X) | Nothing. Marker fires while held. | **Missing.** Magazine size and reload time belong in `WeaponData`. |
| Zoom (right stick click) | Nothing. | **Missing.** Camera FOV change plus a spread multiplier. |
| Pick up a dropped weapon (hold X) | Nothing. | **Missing**, and it is what makes running dry survivable. |
| Zone-based damage | **Done.** `HitZone` is Torso / Head / Arm / Legs and `Health.TakeHit` takes the zone. | Zones exist but every hit is equal. Per-zone multipliers arrive with 100 HP. |
| Damage falloff over range | Nothing. Hit count is flat. | **Missing.** Arrives with 100 HP. |

## 3. Abilities — the largest gap

UnityPB has **no ability system at all**. This is the single biggest difference,
and it is the thing that makes the game the game.

Shadowrun had **seven magic and five tech**. You bought them, then assigned up to
**three** to buttons. Anything bought but unassigned could still be used more
slowly through a radial menu, which is a neat way to make a purchase useful
without spending a slot on it.

### Magic

| Ability | What it did | Gap in UnityPB |
| --- | --- | --- |
| **Resurrect** | Revives a dead teammate. Needs a body. If the resurrector dies, those they revived start bleeding out. Dying after revival is permanent. *Holds essence while active.* | No downed state, no bleed-out, no bodies. Elimination is immediate and final. |
| **Tree of Life** | A tree that heals **anyone** near it, friend or foe, for a limited total, then dematerialises. Also gives cover, and can be shot. | No healing of any kind. `CLAUDE.md` rules out passive regen, so abilities and pickups are the only route. |
| **Strangle** | Crystals that trap nearby hostiles and drain **health and essence**. Cast at the feet. Breakable by gunfire. *Holds essence.* | No resource to drain, no area denial. |
| **Summon** | A minion that fights to the death, holds an area, and will break off to attack any other minion — including a friendly one. *Holds essence.* | No AI you can own. The bot brain is a plausible base. |
| **Smoke** | While active you take **no weapon or fall damage** and cannot be found by Enhanced Vision or locked by Smartlink. Gust still hurts you. Ends when essence runs out, then a recovery window with no weapons, magic or tech. | No vision denial, no invulnerability window. `BotVision` would have to respect it. |
| **Gust** | Knocks a hostile back — lethal near a drop. Damages anyone in Smoke. Deflects grenades, extends your own Glider, drops an enemy's. | Nothing. |
| **Teleport** | 8 m in your direction of travel, through walls; up or down if cast jumping or crouched. | **Built.** No investment, as the manual lists none. |

### Tech

Techs cost no essence to use, but **lock** some of your pool while assigned.

| Ability | What it did | Gap in UnityPB |
| --- | --- | --- |
| **Smartlink** | Laser sight: better accuracy, zoom on any weapon, and IFF that marks friendlies and **blocks you firing on them**. The laser is visible to enemies. | Nothing. Note the self-balancing cost: the thing that helps you aim also gives your position away. |
| **Enhanced Vision** | A pulse revealing all combatants through walls within **60 m**, colour-coded, ranged. You are told when you have been scanned, and by whom. Smoke hides you from it. | Nothing. Needs a render pass or overlay. |
| **Wired Reflexes** | Passively: faster movement, higher jump, faster reload. Holding a katana without swinging **deflects most incoming fire from the front**. Activating it boosts further but **injures and can kill you**. | **Partly built**, 2026-12-06. Speed and jump, carried and surged, and it is what proves the assigned-lock path: 25 essence held just for carrying it. The self-injury is in as of the 100 HP rewrite — 15 health on activation, not a drain, per the wiki's "damage somewhat less than a single pistol shot" and IGN's "sacrifice some health for a short burst"; no floor, so at low health it kills you, which is the manual's "potentially even killing the user". The burst runs 5 s and ends itself, which is what `AbilityData.Duration` was added for; that 5 is the one number nobody sourced. Missing: faster reload (no magazine model) and the katana deflect (no katana, no directional damage reduction). |
| **Glider** | Soar short distances; no fall damage. | Nothing. |
| **AntiMagic Generator** | A sticky grenade that absorbs all magic in an area, destroys Trees, minions and Strangle crystals, and drains essence. Four per purchase. **Locks no essence.** | Nothing to suppress. |

### The essence mechanic is worth copying in shape

This is the most useful thing in this document, and it is **not** what
`CLAUDE.md` currently plans.

The manual is explicit. On tech: *"although techs do not require Essence as magic
does, they may lock out some of your Essence: while they are assigned, a portion
of your Essence is held and can't be used for magic abilities."* On magic: *"Some
magic abilities also require an investment: while they are active, a portion of
your Essence is held and can't be used for other abilities."*

So there were three states, shown separately on the HUD: **held** (available),
**locked** (reserved by what you are carrying), **depleted** (spent, regenerating).

Two consequences worth having:

1. **Loadout choice costs something permanent.** Carrying a heavy ability means
   permanently less room for everything else. That is a real trade-off rather
   than a cooldown to wait out, and it makes the buy phase interesting on its
   own, before anyone fires a shot.
2. **Races differ structurally, not numerically.** Humans paid *no* essence
   penalty for tech, which pushed them toward gadgets without any number being
   strictly better. The AntiMagic Generator locking nothing made it the default
   pick-up for anyone.

**Decided 2026-12-06: the essence model, and no cooldowns at all.** Chris
chose it over `CLAUDE.md`'s draft of "one Energy pool + per-ability
cooldowns" on the grounds that back-to-back casting is what pays for the
frail high-essence type being made of paper, and a cooldown hands every
type the same rhythm. The manual backs it: no cooldown appears anywhere in
the book. `Essence` carries the three bands and `AbilityData` carries the
three costs — spent per use, reserved while active, reserved while
assigned. `CLAUDE.md` has been updated; this paragraph is the reasoning.

### Mechanics worth stealing that are not abilities

- **Bodies persist, and clearing them prevents resurrection.** This single rule
  gives Resurrect a counter, gives players a reason to push into contested
  space, and pays a bounty for doing it. It would sit naturally on top of the
  elimination system already here.
- **Hard counters between abilities.** Gust beats Smoke. AntiMagic beats
  everything magical. Dwarves beat Strangle and Summon by eating them. Nothing
  is strong in all directions.
- **Abilities that cost you something.** Wired Reflexes can kill the user.
  Smartlink shows the enemy a laser. Smoke ends in a window where you cannot
  fight. Compare this with a cooldown, which costs only patience.
- **Combos across systems.** Katana plus Wired Reflexes deflects fire — a melee
  weapon and a tech together make a defensive stance neither has alone.
- **Equipment that constrains rather than scales.** The sniper rifle cannot fire
  unscoped; try and you melee instead. The minigun spins up.

## 4. Economy and loadout

Shadowrun bought at the start of each deployment from one menu split into
Weapons, Magic and Tech, with the pistol free and two grenades included in every
purchase. Money came from **kills, clearing bodies, taking the objective, and
resurrecting or healing teammates**; friendly fire was fined. Players could gift
money to teammates in $250 increments.

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Earn money, including for support play | Nothing. No currency. | **Missing.** Note that healing and reviving paid — the economy was how support roles got rewarded without needing a separate scoring system. |
| Spend it between rounds | Nothing. | **Missing**, and undecided. `CLAUDE.md` says do not build a buy system without asking. |
| Gift money to a teammate | Nothing. | **Missing.** Cheap, and it does a lot for team play. |
| Be fined for friendly fire | No friendly fire at all. | Worth deciding deliberately. |

## 5. Teamplay and match

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Play with other humans | Nothing. PR 2 (Photon Fusion 2) is unmerged and has never compiled. | **Missing**, and the biggest single piece of work. |
| Round-based elimination (Attrition) | **Done.** `RoundManager`, rosters read fresh each round, backstop check. | Solid. |
| Match score across rounds | **Done**, newly. `MatchManager` counts, `MatchRules` decides. | Was throwing until recently. |
| Extraction: both teams fight over one Artifact and carry it to their own zone | Nothing. | **Missing.** `CLAUDE.md` says elimination first, so this is later by choice. |
| Raid: attackers must steal the Artifact, defenders cannot carry it and only have to wipe the attackers | Nothing. | **Missing**, and the most interesting of the three — asymmetric objectives from one map and one Artifact. |
| Carrying the Artifact reveals all enemies in Attrition | Nothing. | A neat way to make a pickup matter in a mode that has no objective. |
| Call for backup / report contact / call for a revive, from the d-pad | Nothing. | **Missing.** Mattered because teammates were often bots. |
| Be revived mid-round | No downed state. | **Missing.** Draft in `CLAUDE.md`: bleed-out ~20 s, 3 s hold to revive. |

## 6. The four types

Nothing in the codebase varies by type today. `Combatant`, `Health` and `Team`
are identical for every body, and both prefabs come from the same
`MakeBodyPrefab`.

What that needs: a `MetatypeData` ScriptableObject, one asset per type, read at
spawn. It should drive max HP, move speed multipliers per stance, energy pool
size and regen, hitbox scale, and a signature trait. Following the existing
pattern, `Combatant` would hold the reference and `Health`, `PlayerMovement` and
`PlayerStance` would read it.

**What Shadowrun actually did**, from the manual, because it is better than what
I proposed in the first draft of this document:

- **Human** — no essence penalty for tech, more money. Competent in any role.
- **Elf** — fastest; cannot take much damage; **spends essence to regenerate
  health when not under fire**; physically slight; **carrying heavy weapons
  cancels the speed advantage**. Built for hit-and-run, then retreat and heal.
- **Dwarf** — **absorbs essence from its surroundings**, including from Strangle
  crystals, summoned minions, and nearby players of either side. Most essence of
  any race but **regenerates it very slowly**, so it must feed. Survives a single
  headshot.
- **Troll** — superior health and an **active skin-hardening ability that costs
  essence and slows them further**, with the least essence of any race. Poor
  mobility, but **carries the heaviest weapons without a mobility penalty**.

Three things there are worth taking:

1. **Traits that cut both ways in the same sentence.** The elf's speed is
   cancelled by heavy weapons. The troll's armour costs the resource it has least
   of. These are not stat lines, they are decisions made mid-fight.
2. **A trait that interacts with other players' abilities**, not just with the
   holder's. The dwarf eats the enemy's summons.
3. **Designer-intended pairings.** The manual's training chapters pair trolls
   with the minigun and Smartlink, dwarves with AntiMagic and Summon, elves with
   katana, Smoke and Wired Reflexes. Worth having an answer to "what is this type
   *for*" before shipping four of them.

### Proposed for UnityPB

Deliberately four different *shapes* of player, not four stat lines. Original
mechanics, but taking the lesson above about two-edged traits.

**Human — the baseline that out-economies you.**
Reference values throughout. Signature: earns a larger share of the round
payout, so trading evenly comes out ahead over a match. The only type whose
advantage compounds across rounds rather than resolving inside a firefight.
Needs the economy to exist before it means anything, which makes it the right
one to build and tune first, as the control case.

**Dwarf — small, steady, feeds on energy.**
Below-reference HP but a noticeably smaller silhouette, especially the head
zone; genuinely hard to hit crouched or prone. Slower than Human. Signature:
**siphon** — drains energy from nearby players, friendly ones included, and from
enemy ability constructs. Two-edged, as above: standing with your team costs
them. Largest pool, slowest natural regen, so it must keep feeding.

**Elf — fast, fragile, highest ceiling.**
Lowest HP. Fastest in every stance, and fastest in and out of cover, which
matters specifically because of the cover system this project has. Signature:
**converts energy to health when out of combat for a few seconds** — but heavy
weapons cancel the speed advantage entirely, so the Elf must give up firepower
to be an Elf at all. Tune last: in a game with strong cover, a fast fragile type
is either oppressive or useless with little between.

**Troll — slow, armoured, lethal up close.**
Highest HP. Signature: **harden** — an active, energy-draining stance that cuts
incoming damage and slows them further while held. Smallest pool, so it cannot
be held long. Biggest hitbox, harder to hide behind cover sized for the others.
Carries heavy weapons without the mobility penalty others pay. Needs melee and
weapon weights to exist before it plays as intended.

> **Divergence worth settling.** `CLAUDE.md`'s draft gives Lodestone, now Dwarf,
> "magic-drain with fast regen". The drain half matches the manual exactly. The
> regen half is inverted: Shadowrun's dwarf had the *largest* pool and the
> *slowest* regeneration, which is what forced it to drain. Fast regen plus
> draining is simply strong; slow regen plus draining is a reason to play
> differently. Recommend taking Shadowrun's arrangement here.

### What has to be true for this to work

- **100 HP first.** Hit-count health cannot express any of the above. Already a
  settled decision in `CLAUDE.md` and it blocks almost everything here.
- **Weapon weight has to be a concept**, or the Elf and Troll traits do not exist.
- **Bots must read the type too**, or bot matches will not surface balance
  problems. `BotDecision` needs to know whether it is frail or armoured.
- **Hitbox scale per type** interacts with the stance hitbox sets, which are
  built per prefab today. Scaling them per type is a real change to
  `MakeBodyPrefab`, not a data tweak.
- **Energy is shared with abilities**, so the two have to be designed together or
  the types will have nothing to differ about.
- **What a tech locks should depend on the type.** A tech-stats table Chris
  found on 2026-12-06 gives essence blocked per race: Wired Reflexes 2 (Troll)
  / 3 (Dwarf) / 4 (Elf); Enhanced Vision 3; Glider 2; Smartlink 2; AntiMagic
  Generator 0, being a consumable. The more magical the body, the more
  cyberware costs it — the tabletop rule, and exactly the sort of trade-off
  the four types exist for. Our pool is ten pips of ten, so those read as
  20/30/40, and `WiredReflexes.asset` locks a flat 25 today. So
  `AbilityData.EssenceLocked` wants to become a *base* that `MetatypeData`
  scales, rather than the final number.
  Treat the figures as reported rather than verified: that table is an AI
  summary, and its own footnote admits a price discrepancy with the in-game
  buy menu. It is a shape to build toward, not numbers to ship.
- **Tech prices, for whenever the buy system is decided**, from the same
  table: AntiMagic Generator $1,500, and Enhanced Vision, Glider, Smartlink
  and Wired Reflexes $2,000 each. Recorded here and deliberately *not* in the
  catalogue menu, which shows essence costs and says "not costed" for
  everything unbuilt — putting money on those cards would be deciding the
  buy system, which is still open.

---

## Suggested order

Each step is useful on its own and unblocks the next.

1. **100 HP with per-zone and per-weapon damage.** ~~Replaces hit-count
   `Health`.~~ **Done**, 2026-12-06. `Health` is 100 points; `WeaponData`
   carries damage and a linear range falloff; a shared `DamageSettings` asset
   carries the per-zone multipliers — head 2x, torso 1x, legs 0.85, arms 0.75 —
   shared rather than per-weapon, because a headshot multiplier is a rule about
   the game and not about the gun, and a player should only have to learn it
   once. `HealthBar` puts it on the HUD, bottom-centre.
   `ApplyDamage(amount, cause)` is the channel for damage with no shot behind
   it, which is what fall damage, hazards and the Wired Reflexes self-injury
   all need, and `Heal` is there for the healing abilities. Still no passive
   regen, by decision. What this step was blocking is now unblocked: the four
   types, melee, the downed state, and six of the ten remaining abilities.
2. **Jump.** ~~Small, immediately felt, and tests whether the arena still
   reads well when players can leave the ground.~~ **Done**, 2026-12-05.
3. **Essence pool and `AbilityData`.** **Done**, 2026-12-06, with Teleport as
   the first ability. Locking versus cooldowns was decided first, as this
   list asked: essence with reserves, no cooldowns. Written tick-based from
   the start — `AbilityLoadout.Simulate` takes its input and delta as
   arguments and touches no Unity time, so `FixedUpdateNetwork` is a
   substitution rather than a rewrite. A second ability, Wired Reflexes,
   now exercises the assigned-lock and the active-investment paths that
   Teleport left untouched; building it also surfaced a real gap, which
   was that an investment was never checked for affordability, so a
   sustained ability could start on an empty pool.
4. **`MetatypeData` and the four types,** tuned against bots.
5. **Weapon loadouts, weights and melee.** Gives Troll and Elf their signatures
   and the buy system something to sell.
6. **Downed, bleed-out, revive — and bodies that can be cleared.**
7. **Netcode (PR 2).** Arguably belongs earlier: every system above is cheaper to
   write once than to port. The counter-argument is that the game is not fun yet
   and netcode on an unfun game is expensive to iterate on. Worth deciding
   deliberately rather than by drift.
8. **Buy system.** Last, and only after asking. It needs everything above to have
   anything to sell, and `CLAUDE.md` flags the balance risk. The **menu** was
   built on 2026-12-06 without it, at Chris's request, as a readable list of
   this whole document: four pages, every entry marked Built / Part built /
   Not built yet, and nothing for sale. So the screen a buy system would live
   in already exists, and what is still missing is only the decisions —
   currency, buy window, earning, carry-over.

## Sources

**Primary.** *Shadowrun* Xbox 360 instruction manual, FASA Studio / Microsoft
Game Studios, 2007 (part no. X13-57606-01). Everything above about abilities,
races, weapons, controls, modes and the economy is from it — principally
Controls (p. 4), HUD (p. 6), Training (p. 8), Friendlies (p. 10), Buying and
Using Gear (p. 14), Weapons (pp. 16–18), Tech Abilities (p. 20), Magic Abilities
(p. 22), Deployment (p. 24) and Field Recon (p. 28).

**Not in the manual**, so not stated here: ability prices, essence pip totals,
per-kill payouts, damage values, team sizes and health numbers. Secondary sources
give figures for some of these and disagree with each other; if those numbers
matter later they need a better source than a forum.

**Secondary, supplied 2026-12-06 and used for the Wired Reflexes surge.** Two
direct quotations, which agree with each other and settle what the manual
left ambiguous:

- A wiki: "When mapped, jump height, running speed, and reload speed are all
  enhanced. When facing an opponent with a Katana and not attacking, bullets
  can be blocked periodically. Activating Wired Reflexes enhances all these
  effects, but **deals damage somewhat less than a single pistol shot would
  inflict**."
- IGN: "Wired Reflexes give you a performance boost that can prove very
  helpful with all races. It also allows you to **sacrifice some health for a
  short burst of speed**. If you're a katana user, Wired Reflexes also allow
  you to block some (but not all) frontal gunfire."

Between them: the surge costs health **once, on activation**, and the burst is
**short**. The manual alone reads as an ongoing drain, and the first
implementation took it that way; these two corrected it.

Also supplied, and **weaker evidence**: an AI-generated tech-stats table of
prices and essence blocked per race. Its figures are recorded under "What has
to be true for this to work" above, flagged as reported rather than verified —
it is a summary rather than a source, and its own footnote admits a price
discrepancy with the in-game buy menu. Nothing in the build rests on it.

**Corrections to the first draft of this document**, now that the manual has been
read:

- Smoke, Strangle and Smartlink were flagged as unverified recall. All three are
  real and are described above.
- I wrote that the Elf had the fastest *essence* regeneration. Wrong: the Elf
  spends essence to regenerate *health*, out of combat. Shadowrun's fastest
  essence regeneration belonged to nobody in particular, and the Dwarf's was
  explicitly the slowest.
- I described the Troll as having flat passive damage reduction. Wrong: it was an
  **active ability** that consumed essence and slowed them further — a much
  better mechanic, and now reflected above.
- Teleport is 8 m exactly, not "8–10".
