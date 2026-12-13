# Level 1: the power station

A floor-plan guide, not a build. Nothing here is generated yet; this is the
document a `PowerStationBuilder.cs` would be written from, in the same way
`TestArenaBuilder` was written from a sketch.

Chris asked for the power station as the first level, with the existing
paintball field joined on outside it (2026-12-13).

## Originality

A power station is a generic setting: turbine halls, condenser bays,
switchyards and flue stacks are ordinary industrial furniture that any
number of games and every real power station share. **The layout below is
original** and is not a reconstruction of anybody else's map. `CLAUDE.md`
rules out carrying over "names, characters, races, art, maps or text" from
the source, and a floor plan is a map. If any room here turns out to echo
one, that is a thing to change, not to keep.

Room names are plain descriptions — Turbine Hall, Control Room, Pipe
Gallery — for the same reason the catalogue menu's placeholder names were
argued about: a name that describes what a place *is* travels better than an
evocative one, and cannot be the wrong person's.

## The constraint that decides the size

**The weapon cannot shoot across a big map, so do not build one.** The
marker is 60 m/s under full gravity, and that is a weapon-tuning decision
nobody has revisited:

| range | drop, aiming level | damage (20 base) |
| --- | --- | --- |
| 10 m | 0.14 m | 20 |
| 20 m | 0.55 m | 20 |
| 25 m | 0.87 m | 20, and this is where falloff starts |
| 30 m | 1.23 m | ~19 |
| 40 m | 2.18 m | ~16 |
| 60 m | 4.9 m | 10, the floor |

Past about 35 m you are lobbing shells at a target you cannot see the arc
land on, and past 60 m you are doing half damage with four metres of drop.
So:

- **The engagement envelope is 8–35 m.** Every intended firing position
  should see its intended target inside that band.
- **No open line longer than 40 m.** Where the site is longer than that —
  and it is, end to end — something has to stand in the way. That is what
  the turbine blocks, the stacks and the apron cover are *for*. They are not
  decoration with a collider.
- **Nothing shorter than about 8 m wants to be a sightline either**, because
  under 8 m the arc is flat and it is a shotgun fight whatever you are
  carrying.

If the arc is ever made flatter, this document gets bigger. Until then,
anybody widening a space should check it against the table above rather than
against how it looks in the Scene view.

## Assumptions, which are Chris's to overrule

- **4 v 4.** There are four character types, so four a side is the obvious
  reading, and it is what the space below is cut for. 5 v 5 would want the
  turbine hall one bay wider.
- **Round-based elimination**, per the design decisions. No objective, no
  capture point. The Control Room is *shaped* like somewhere an objective
  would go, and holds nothing.
- **Three walkable levels at 4 m**, matching the existing test building, so
  **Teleport's 8 m still spans exactly two floors**. That number is load
  bearing: it is why the test building's floors are 4 m apart and it should
  not drift here.
- **Mobile is a target**, so the geometry is boxes, ramps and cylinders, and
  the interior is lit by a handful of point lights rather than anything
  baked. Same as the test building.

## Site plan

Two halves, joined by an apron. The field keeps the coordinates it already
has, so the existing `TestArenaBuilder` geometry can be lifted across
unchanged rather than re-derived.

```
              z +25
   +-----------------+   +----------------------------+
   |                 |   |                            |
   |                 | A |        POWER STATION       |
   |   PAINTBALL     | P |                            |
   |     FIELD       | R |   x 26..70   z -24..24     |
   |                 | O |      44 x 48 m             |
   | x -15..15       | N |                            |
   | z -25..25       |   |                            |
   |   30 x 50 m     |   |                            |
   |                 |   |                            |
   +-----------------+   +----------------------------+
              z -25        x 15..26, 11 m wide
   x -15           x 15                          x 70
```

| | extent (x) | extent (z) | note |
| --- | --- | --- | --- |
| Field | −15 .. 15 | −25 .. 25 | Exactly today's `TestArena` ground. |
| Apron | 15 .. 26 | −20 .. 20 | The join. Narrower in z than either half. |
| Station | 26 .. 70 | −24 .. 24 | Three levels, y 0 / 4 / 8. |

End to end that is 85 m, which is **twice the weapon's useful range** — and
that is the point of the apron being the only way through. The station's
west wall is solid but for two doors and the window band, so nobody stands
in the field and shoots into the turbine hall.

### The apron

11 m wide, 40 m of frontage, and the busiest 11 m on the map: it is the only
ground route between the two halves, so it decides whether the level plays
as one space or two.

- **Three transformer blocks**, 4 × 4 × 3 m, at (20, −12), (20, 0),
  (20, 12). They break the 40 m of frontage into three crossings of about
  10 m each, which is inside the envelope.
- **Two doors** into the station, at z −8 and z +8 in the west wall, 3 m
  wide. Deliberately not at z 0: a door on the centre line lines up with the
  field's centre line and makes one 60 m lane.
- **No cover in the last 3 m before either wall.** Crossing should cost
  something.
- The station's roof has **no parapet on the apron side**, matching the test
  building, so a drop off that edge lands on apron and not on nothing.

## Ground floor, y 0

```
 z +24  +==========================================+
        | STAIR |                     |            |
        | RAMPS |                     |  CONTROL   |
 z +16  +-------+   T U R B I N E     |   ROOM     |
        |                             |  (+1 m)    |
        |    [T1]      [T2]     [T3]  |            |
 z 0    D                             +------------+
        |      H  A  L  L             |            |
        |                             | CONDENSER  |
 z -16  +-----------------------------+    BAY     |
        |        PIPE GALLERY         |            |
 z -24  +==========================================+
        x 26        x 41        x 56         x 70
        D = door (also at z +8, not drawn)
```

| Room | x | z | height | what it is |
| --- | --- | --- | --- | --- |
| Turbine Hall | 26 .. 56 | −16 .. 16 | 11 m, open to the roof over the centre | The main room. |
| Turbine blocks T1–T3 | 6 × 8 m each, centred (33, 0), (41, 0), (49, 0) | | 3 m | Hard cover, walk-on-able. |
| Pipe Gallery | 26 .. 56 | −24 .. −16 | 4 m | Covered flank corridor. |
| Condenser Bay | 56 .. 70 | −24 .. 0 | 4 m | Pipework, waist cover. |
| Control Room | 56 .. 70 | 4 .. 20 | 4 m, floor at +1 m | Windows onto the hall. |
| Stair / ramp well | 26 .. 34 | 16 .. 24 | open all 8 m | Two ramps, as the test building has. |

**Ramps, not stairs**, for the reason `CLAUDE.md` already gives: a staircase
only bakes as walkable NavMesh if every rise stays under the agent's step
height after voxelisation, and a shallow ramp always bakes.

The three turbine blocks are the whole reason the hall works. Without them
it is a 30 × 32 m box with a 44 m diagonal; with them, the longest line
inside is about 20 m and there are three parallel routes down it.

**The Control Room floor is 1 m up** and its windows look down the hall. That
is the one position on the ground floor that sees most of the room, and it
is deliberately the furthest from both spawns.

## First floor, y 4

Gantries, not rooms. The hall is open from here to the roof, so this level
is a balcony around a hole.

| Part | x | z | note |
| --- | --- | --- | --- |
| West gantry | 26 .. 30 | −16 .. 16 | Full depth, 2 m rail. |
| East gantry | 52 .. 56 | −16 .. 16 | Faces it across 22 m — inside the envelope. |
| Cross gantry, north | 30 .. 52 | 12 .. 16 | Over the hall. |
| Cross gantry, south | 30 .. 52 | −16 .. −12 | Over the hall. |
| Pipe Gallery roof | 26 .. 56 | −24 .. −16 | Walkable, railed on the hall side only. |
| Condenser Bay roof | 56 .. 70 | −24 .. 0 | Walkable. |
| Control Room roof | 56 .. 70 | 4 .. 20 | Walkable, no rail on the hall side. |

The two long gantries face each other across 22 m with the turbine tops at
3 m in between — so a fight across the hall is a fight over whether to drop
onto a turbine. **The turbine tops are reachable from the gantries** by a
2.5 m step down, which is under any fall-damage threshold worth setting.

## Roof, y 8

| Part | x | z | note |
| --- | --- | --- | --- |
| Hall roof | 26 .. 56 | −24 .. 16 | Open. No parapet on the **west** (apron) edge. |
| Stack A | r 3 m, centred (36, −6) | | 6 m tall. Hard cover, not climbable. |
| Stack B | r 3 m, centred (46, 8) | | Same. |
| Switchyard deck | 56 .. 70 | 4 .. 24 | Over the Control Room, railed. |

Two stacks and nothing else, because a roof is where sightlines get long: the
hall roof is 30 × 40 m and the stacks sit off the diagonal specifically to
break it. **A roof with no cover is a roof nobody goes on**, and a roof with
cover everywhere is better than the ground floor, which is worse.

## Spawns

| | position | faces |
| --- | --- | --- |
| Red | field, (−10, 0, −20) | north-east, into the field |
| Blue | station, (66, 0, 18) | south-west, into the hall |

That is about 85 m apart on the ground route, which takes a while to cross
and is the price of one level being two spaces. **Neither spawn sees the
apron**, which is the one rule a spawn has to keep.

If that walk turns out to be the problem rather than the feature, the fix is
two more spawn pairs — one per half — chosen per round, not a smaller map.

## What a builder needs that does not exist yet

- **`NavMeshSurface` with `CollectObjects.Children`** over the whole site, as
  `TestArena` does, so one bake covers field, apron and all three station
  levels and run-to-cover works upstairs. A separate surface per half would
  need NavMesh links.
- **Interior lights.** Nothing bakes lighting and the hall sees sky only over
  its centre, so the Pipe Gallery, Condenser Bay and Control Room each want a
  point light or they are black boxes.
- **`OutOfBounds` already covers falling off**, at `floorY` −10, with no new
  numbers: there is no ground outside the site, so leaving it any way at all
  becomes falling within a second.
- **Cover segments** for the run-to-cover state machine, which in `TestArena`
  are placed explicitly with `[Required]` transforms. Every waist-high thing
  listed above wants one, and a `CoverSegment` with an unset transform is a
  build-time error rather than a compile one.
- **Fall damage does not exist**, so the 8 m drop from the roof to the apron
  currently costs nothing. That is the single biggest thing this level would
  change if it were added, because the whole vertical design assumes dropping
  is a decision.

## Open questions for Chris

1. **Is the station interior or exterior-led?** As drawn it is one big
   interior with a roof you can fight on. The alternative — a switchyard and
   cooling towers outside, with the hall as one building among several — is a
   different level and a bigger build.
2. **Does the field stay a paintball field?** It is currently a cover field
   with a three-storey building in it, and that building is where Teleport's
   two-floor span gets tested. If the station takes over that job, the field
   can lose its building and become the open half.
3. **5 v 5, or 4 v 4?** The hall is cut for four a side.
