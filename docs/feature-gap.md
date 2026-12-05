# Feature gap: Shadowrun (2007) vs UnityPB

What a player could do in the 2007 Shadowrun FPS that they cannot do in UnityPB
today, and what each of the four types should do differently.

**How to read this.** The "UnityPB today" column is from the code as it stands,
not from intent. Where a system half exists, it says so. Nothing here is
committed to; it is a menu, ordered at the end.

**Originality.** This compares against Shadowrun to find gaps, which is ordinary
design research. Shadowrun's own ability names — Teleport, Tree of Life,
Resurrection, Glider, Gust, Summon, Wired Reflexes, Anti-Magic Generator — are
named below only to say what the gap *is*. The names proposed for UnityPB's own
features are deliberately different. Mechanics here are not Shadowrun's numbers;
they are built around the systems this project already has (stances, cover, hit
zones, the round loop).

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
| Jump | Nothing. No jump in any script. | **Missing.** Needs a `CharacterController` vertical velocity and a grounded check. Cheap, and it changes every sightline in the arena. |
| Sprint | Nothing. One move speed per stance. | **Missing.** `StanceSettings` already carries per-stance speed, so this is a third profile plus a stamina or energy cost. |
| Crouch | **Done.** Stand / crouch / prone, with per-stance hitbox sets. | Prone is further than Shadowrun went. |
| Teleport a short distance | Nothing. | **Missing.** Wants a line-of-sight check and a landing validity test; fiddly with `CharacterController`. |
| Glide / slow descent | Nothing. | **Missing.** Depends on jump and on falling existing at all. |
| Climb / mantle ledges | Nothing. | **Missing.** The arena is flat bunkers, so there is nothing to mantle onto yet. |
| Run to cover, peek from it | **Done**, and better. NavMesh run-to-cover, cover state machine, tap-a-marker to move. | Shadowrun had no cover system. This is the project's own strongest system — worth protecting when netcode lands. |

## 2. Weapons and shooting

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Carry and swap several weapons | One `Marker` with one `WeaponData`. | **Missing.** Needs a loadout slot model and a weapon-swap input. Blocks the buy system. |
| Pistol / SMG / shotgun / rifle / sniper / minigun | One projectile marker. | **Missing.** `WeaponData` is the right seam — mostly data, not code. |
| Melee (katana) | Nothing. | **Missing.** Needs a swing arc and a separate damage path from projectiles. |
| Grenades | Nothing. | **Missing.** Needs an arcing throwable and area damage; `PaintballPool` is a usable pattern for pooling them. |
| Reload | Nothing. Marker fires while held. | **Missing.** Add magazine size and reload time to `WeaponData`. |
| Aim down sights / smartlink | Nothing. | **Missing.** Wants a camera FOV change and a spread multiplier. |
| Zone-based damage (headshots) | **Done.** `HitZone` is Torso / Head / Arm / Legs and `Health.TakeHit` takes the zone. | Zones exist but all deal the same hit. Per-zone multipliers arrive with 100 HP. |
| Damage falloff over range | Nothing. Hit count is flat. | **Missing.** Arrives with 100 HP. |

## 3. Abilities — the largest gap

UnityPB has **no ability system at all**. This is the single biggest difference,
and it is the thing that makes the game the game.

| Can do in Shadowrun | Gap in UnityPB |
| --- | --- |
| Heal an area (Tree of Life) | No healing of any kind. `CLAUDE.md` rules out passive regen, so abilities and pickups are the only route. |
| Revive a downed teammate (Resurrection) | No downed state. Elimination is immediate and final for the round. |
| Summon a minion | No AI you can own. The bot brain exists and is a plausible base. |
| Smoke / vision denial | No vision-blocking at all. `BotVision` does line-of-sight checks, so bots would need to respect it too. |
| See through walls (Enhanced Vision) | Nothing. Needs a render pass or an overlay. |
| Blow away projectiles and smoke (Gust) | Nothing. |
| Drain an enemy's magic (Strangle) | No resource to drain. |
| Suppress magic in an area (Anti-Magic Generator) | Nothing to suppress. |
| Faster reactions (Wired Reflexes) | Nothing. |
| Bind abilities to buttons and use them mid-fight | No ability input, no cooldowns, no HUD for them. |

What has to exist first, in order:

1. **An energy pool.** `CLAUDE.md` settles on one pool plus per-ability
   cooldowns. Nothing exists yet; `Health` is the only resource.
2. **`AbilityData` as a ScriptableObject**, matching how `WeaponData`,
   `StanceSettings`, `CoverSettings` and `MatchRules` already work. Four slots.
3. **Ability input.** `PlayerInputReader` now has the pattern for this: an
   `InputActionReference` plus an optional `TouchHoldButton` per slot.
4. **Then individual abilities**, cheapest first.

Netcode constraint from `CLAUDE.md`: abilities must simulate in
`FixedUpdateNetwork` from tick input and `[Networked]` state. No `Update`, no
`Time.deltaTime`, no `UnityEngine.Random`, no coroutine timers. Writing them
against `Update` now means rewriting them later.

## 4. Economy and loadout

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Earn money for kills and objectives | Nothing. No currency. | **Missing.** |
| Spend it between rounds on weapons, magic and tech | Nothing. | **Missing**, and undecided — `CLAUDE.md` says do not build a buy system without asking. Depends on loadouts and abilities both existing first. |
| Change build each round in response to the enemy | Nothing. | **Missing.** This is what made Shadowrun's rounds interesting, and it is the deepest dependency chain here. |

## 5. Teamplay and match

| Can do in Shadowrun | UnityPB today | Gap |
| --- | --- | --- |
| Play with other humans | Nothing. PR 2 (Photon Fusion 2) is unmerged and has never compiled. | **Missing**, and the biggest single piece of work. |
| Round-based elimination | **Done.** `RoundManager`, rosters read fresh each round, backstop check. | Solid. |
| Match score across rounds | **Done**, newly. `MatchManager` counts and `MatchRules` decides. | Was throwing until recently. |
| Objective mode (artifact capture) | Nothing. Elimination only. | **Missing.** `CLAUDE.md` says elimination first, so this is later by choice. |
| Be revived mid-round | No downed state. | **Missing.** Draft in `CLAUDE.md`: bleed-out ~20 s, 3 s hold to revive. |
| Four factions / team identity | Red and Blue only. | Fine for now. |

## 6. The four types

Nothing in the codebase varies by type today. `Combatant`, `Health` and `Team`
are identical for every body, and both prefabs come from the same
`MakeBodyPrefab`.

What that needs: a `MetatypeData` ScriptableObject, one asset per type, read at
spawn. It should drive max HP, move speed multipliers per stance, energy pool
size and regen rate, hitbox scale, and a single signature trait. Following the
existing pattern, `Combatant` would hold the reference and `Health`,
`PlayerMovement` and `PlayerStance` would read it.

Deliberately four different *shapes* of player, not four stat lines:

### Human — the baseline that out-economies you

- Reference values for everything: HP, speed, energy, hitbox.
- **Signature: earns more.** A larger share of the round payout, so a Human who
  trades evenly comes out ahead over a match.
- Needs the economy before it means anything. Until then Human is simply the
  control case, which makes it the right one to build and tune first.
- Why it is interesting: the only type whose advantage compounds across rounds
  rather than resolving inside a firefight.

### Dwarf — small, steady, drains magic

- Below-reference HP but a **noticeably smaller silhouette**, especially the head
  zone. Crouched and prone, genuinely hard to hit.
- Slower than Human.
- Lowest energy pool, but the **fastest regeneration** — many small uses rather
  than one big one.
- **Signature: siphon.** Damaging an enemy transfers a little of their energy
  instead of destroying it. Punishes ability-heavy opponents and rewards chip
  damage.
- Leans on the hit-zone system that already exists; the smaller profile is mostly
  a hitbox-scale value.

### Elf — fast, fragile, highest ceiling

- Lowest HP. Dies to a burst that a Troll shrugs off.
- **Fastest**, in every stance, and fastest in and out of cover — which matters
  specifically because of the cover system this project already has.
- **Largest energy pool**, slow regen. One decisive ability per engagement.
- **Signature: cheaper magic.** Magic-category abilities cost less, tech costs
  more. Pushes Elf toward the magic half of the roster.
- Risk to watch: in a game with a strong cover system, a fast fragile type can be
  oppressive or useless with little in between. Tune last.

### Troll — slow, armoured, lethal up close

- Highest HP plus **flat damage reduction**, so chip damage is wasted on a Troll
  and burst is not.
- Slowest, and **biggest hitbox** — harder to hide behind cover sized for the
  others, which is a real cost given how the arena is built.
- Small energy pool, slowest regen. Not an ability user.
- **Signature: heavy hands.** Melee and short-range weapons do substantially
  more. A Troll that reaches you should win; the whole game is denying it that.
- Needs melee to exist before it plays as intended. Until then Troll is just a
  slow tank.

### What has to be true for this to work

- **100 HP first.** Hit-count health cannot express any of the above. It is
  already a settled decision in `CLAUDE.md` and it blocks almost everything here.
- **Bots must read the type too**, or bot matches will not surface balance
  problems. `BotDecision` would need to know it is frail or armoured.
- **Hitbox scale per type** interacts with the stance hitbox sets, which are
  built per-prefab today. Scaling them per type is a real change to
  `MakeBodyPrefab`, not a data tweak.
- **Energy is shared with abilities**, so the two systems have to be designed
  together or the types will have nothing to differ about.

---

## Suggested order

Each step is useful on its own and unblocks the next.

1. **100 HP with per-zone and per-weapon damage.** Replaces hit-count `Health`.
   Unblocks types, falloff, melee, downed state. Already decided.
2. **Jump.** Small, immediately felt, and tests whether the arena still reads
   well when players can leave the ground.
3. **Energy pool and `AbilityData`,** with two cheap abilities to prove the
   shape. Write them tick-based from the start.
4. **`MetatypeData` and the four types,** tuned against bots.
5. **Weapon loadouts and melee.** Gives Troll its signature and the buy system
   something to sell.
6. **Downed and revive.**
7. **Netcode (PR 2).** Arguably belongs earlier — every system above is cheaper
   to write once than to port. The counter-argument is that the game is not fun
   yet, and netcode on an unfun game is expensive to iterate on. Worth deciding
   deliberately rather than by drift.
8. **Buy system.** Last, and only after asking. It needs everything above to
   have anything to sell, and `CLAUDE.md` flags the balance risk.

## Sources

Shadowrun's feature set above was checked against:

- [Shadowrun (2007 video game) — Wikipedia](https://www.wikipedia.org/wiki/Shadowrun_(2007_video_game))
- [Shadowrun Q&A: Magical Races, Abilities, and Technology — GameSpot](https://www.gamespot.com/articles/shadowrun-qanda-magical-races-abilities-and-technology/1100-6165066/)
- [Stepping into Shadowrun — Siliconera](https://www.siliconera.com/2007/03/22/stepping-into-shadowrun/)
- [Shadowrun review — GamesRadar](https://www.gamesradar.com/uk/shadowrun-review)
- [Shadowrun — Giant Bomb](https://www.giantbomb.com/shadowrun/61-593/)

Confirmed from those: the round-by-round buy phase; three abilities bound to
buttons; Teleport, Tree of Life, Resurrection, Glider, Gust, Summon, Enhanced
Vision and Anti-Magic Generator; Elf fastest and weakest with health
regeneration; Human the middle ground; Dwarf slower, smaller, surviving a single
headshot and able to steal magic; Troll slow and hard to kill with double katana
damage. Smoke, Strangle and Smartlink are from recall and were **not** confirmed
by those sources — treat them as unverified.
