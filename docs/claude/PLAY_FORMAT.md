# Play test format (.play)

A play test brings a saved island into a world and plays it as a player would: walks, climbs, reads, opens, uses,
fights and checks the quest. A plan's test plays a world plan's story the same way. The player is
`DevTests.PlayRoutine` in `DevTestsPlay.cs` (dev builds only).

## Running one

- `CIPlay <name>` reads `Mods\DynamicIslands\recipes\<name>.play`: the same folder as recipes
  (`DevTests.RecipeFolder`), not a tests folder. Sources are in the repo at `content\tests\`; nothing copies them.
- Host only, in a world (`LoadSceneManager.IsGameSceneLoaded`, `Raft_Network.IsHost`).
- Modes (12-20, `CIPlay <name> reloads` / `CIPlay <name> early`, `DevTests.PlayModeLines`): `reloads` adds a
  `reload` after the step marks at a third and two thirds of the quest and a `reload island` half way. `early` does,
  after the first `expect step n` of each step, the next step's work first (its lines but checks, pictures, waits and
  story lines - `PlayNotEarly`), quietly (`quietCheck`: what can't be done yet doesn't fail), puts the player back
  and checks the quest is at step n or beyond; `expect step n` then reads "n or beyond". The PASS line names the play
  without the mode.
- Modes `skips` / `skips2` (12-23): every other step (odd / even) is skipped with `skipstep n` (as F10 SkipStep)
  and its work lines (`PlaySkipWork`: use, read, open, expect, ...) left out; walks, rides, climbs and waits stay.
  A line starting `keep ` (`keep use domebar`: the way on, a bell that makes the night the path needs, another
  quest's note) is kept in a skipped step; `work ` (`work climb 6 -30.5 h=4.2`: a move that is the step's own work, up
  a ladder the step puts up) is left out with it; `ifearly ` (only in mode early, never part of the early work); `ifskip ` (`ifskip use levd`: what only a player who skipped
  the step must do, such as calling back a lift the skip sent down empty) runs only in a skipped step. The word is
  dropped in every mode.
- Mode `guest` (12-24): the second player plays the whole quest; run on player 2 after `CIPlayGuest bring <island>` on the
  host. `hour` steps log `HOSTDO CITime <h>` for the runner to send to the host. `CIPlayGuest state <island>` prints one
  `GUEST` line per player to compare; `CIPlayGuest end` takes the island away (`DevTestsPlayGuest.cs`).
  Steps that use the host's animal lists (`kill`, `catch`, `tame`) go by the animals player 2's game shows; `give` makes
  room in a full bag; `climbup` waits for a camera flight to end.
- A flying island (`island` line, elevation over 3 m) is checked from below on arrival (`DevTests.FlyingOpenFromBelow`:
  the underside meets the ground at every coast point; rays from below into the rock pass the underside). `CIFlyTest`
  and `CIDeepWorld` (the flying generated `cideep`) run the same check.
- Use a test world whose name starts with `CI ` (make one with `CINewWorld <name>` from the main menu). `plan` refuses any
  other world. In a `CI ` world, `island` also empties the player's inventory.
- The file is expanded like a recipe (`ExpandRecipe`): `#` comments, `set`, `$name`, `{expr}`, `for`/`next`,
  `macro`/`call`, `include` (see `RECIPE_FORMAT.md`).
- `include` adds `.recipe` unless the name ends in `.play`, so write `include signal_rock.play`.
- Files: `<island>.play` (the test), `<island>_pics.play` (guide pictures), `plan_<name>.play` (a plan's story),
  `diag_*.play` (aids).

Example (from `bell_stack.play`, shortened):

```
island The Bell Stack
offset -0.7757 -2.2826
expect step 0
expect title The Torn Chant
expect hidden cellbridge
walk -12 -38.5 to -12 -37.5 h=0.6
zone landing
expect step 1
read Chant, first page
walk 0 -19 to 0 -12 to 0 -6 to 0 -4 h=9
use bell
expect message isn't whole
```

## Coordinates

- Metres, as in the island's recipe: `PlayPoint` = the island entry's `Position` + (x - offset x, 0, z - offset z).
- `offset X Z` is the land centre's distance from the recipe's origin. The recipe's `save` step logs the values.
- `h=` is metres above the island entry's `Position.y` (the sea, for an island at sea level). `y=` is metres above what
  is at the point.

## Steps

| Step | Arguments | What it does |
|---|---|---|
| `island` | `<island name> [keep]` | The island (by file name) is brought into open sea within 400 m of the raft (`ScSpot`, `ScBring`); with no room the raft is moved 600 m on, up to 4 times. A flying island comes at its Height, and every height in the play (`at`, `walk h=`, `expect height`, `picture`) then counts from its own water line. Copies of it already in the world are removed first; the crew's story items of the island are taken back. In a plan test: the copy the plan brought; the player is moved near it if it is over 300 m off or not loaded. |
| `offset` | `<x> <z>` | See Coordinates. |
| `stand` | | The player on the highest gentle spot near the island terrain's top (`StandRoutine`). |
| `at` | `<x> <z> [y=\|h=]` | The player put at the point, on what is there. |
| `beside` | `<chest title>` | The player put on the ground next to that chest, where it can be reached (needs no coordinates: use it for a chest, the land centre moves with a rebuild). Fails when there is no such spot. |
| `walk` | `<x> <z> to <x> <z> [to <x> <z> ...] [h=] [below=] [top=1] [blocked]` | (`top=1`: starts on the hill, not in the dug tunnel under it.) The player is put on the first point, then walks the rest with Raft's controller (`PlayWalk`). Each point must be reached within 0.7 m before 2 s stuck. `h=`: must end within 1.6 m of that height. `below=`: start on what is under that height. In a cave (a cave piece or a dug tunnel over the point) a walk starts on the cave floor, not the hill above. `blocked`: passes when the walk does not get there. `below=` within 3 m over a floor means that floor, also when a dug tunnel runs under it. Without `below=`, a walk whose first point is where the player already stands (within 1 m, on the ground) starts there, not on the top surface over it (a tower's lobby under its roof). |
| `swim` | `<x> <z> <h> to <x> <z> <h> [to ...]` | Under the sea (11-09): the player put at the first point (h m over the sea) with the water controller, then swims straight at the rest, up and down too (`PlaySwim`). Each within 0.7 m before 2 s without headway. For flooded caves with a drop or climb a `walk` cannot take. |
| `climb` | `<x> <z> [h=]` | The nearest collider whose name contains `climb`, within 3 m; the player 1 m above its foot. Passes when Raft's controller is climbing within 3 s. |
| `sunk` | `[share=0.35]` | 12-30: every object, shown or hidden, that a floor, a cave's floor or the ground covers to that share of its height (`SUNK` lines; what lies in a tunnel or under a table doesn't count). Never fails. |
| `objpics` | `<object> <picture name> [scale=min]` | 12-27 (a name with spaces: `_` for each): a picture (`<picture name>_1`, `_2`, …) of every object of that kind on the island, and what it stands on in the log; one with nothing within 12 cm of it hangs in the air and fails. |
| `roompics` | `<picture name>` | 12-27: a picture from inside every room (an RT_Floor with another a storey over it) that the ground comes up into; never fails |
| `furnish` | `<picture name> <theme> <x> <z> <height> [seed=n] [fill=0.24]` | Furnishes the room at that spot (raw island coordinates, as in `rooms_*.txt`) there and then: backs against whole walls, every way, door and used thing kept free and in reach. Writes the recipe lines to `recipes\furn_<picture name>.txt` and a picture from each end (`play_<picture name>_<x>_<z>_<h>a/b.jpg`). Themes: `recipes\zz_furnish_themes.play` (12-27, `DevTestsFurnish.cs`). |
| `climbup` | `<x> <z> [h=]` | 12-24: the ladder nearest the point climbed with Raft's own keys, from its foot (or the sea's surface) to standing at its top, as the quest has left the island by then (a hatch open or shut). `h=` picks one of several ladders over each other. After `climb`, which only proves that Raft takes hold. The player is left at the top. |
| `climbdown` | `<x> <z> [h=]` | 12-26: the same ladder down with Raft's own keys: from the floor at its top out over its front, turned round to it, looking down, to its foot. Passes when the player stands there unhurt. |
| `zone` | `<id>` | The trigger zone with that id (any case) is entered (`ScEnterZone`). |
| `air` | `<zone id> [here]` | A shown zone with Air: a player with 10 % breath has over 90 % a moment later. The player is put in it; with `here` they must already stand in it (a walk or swim in before it, no teleport). |
| `read` | `<title>` | Reads the note whose title contains the text, any case (or the note of a chest). |
| `open` | `<title>` | Opens the chest whose note title is the text (`ScOpenChest`). |
| `reach` | `<title>` | That chest is within 2.5 m of the player's eye with nothing solid between (`ScReach`; a slain creature's loose body does not count). The player is not moved. |
| `give` | `<Item> [n]` or `story:<id> [n]` | Puts the item into the bag; with `story:` the story item is taken up (a piece that another island gives, for an island that is played on its own). |
| `hand` | `<receiver>` | Hands what the player carries to the receiver of a `bring` step (a chest title; `give` the items first). An islander takes them at `use <name>` instead. |
| `openat` | `<x> <z>` | Opens the nearest chest; it must be within 4 m of the point. |
| `use` | `<name> [at <x> <z>] [stay]` | Fires `use` on the object (`Behaviours.Fire`). `at x z`: the shown piece of that name with a use of its own nearest to x z, 3 m at most (several pieces can share a name; `ScObjNear`). The player is put next to it (`ScUse`); with `stay`, used from where they stand (a lift carries them). A survivor cage is opened as a player's E opens it (`SurvivorCage.Use`); an islander is talked to and a collectible (`collect.set`) is claimed as E does. |
| `use ... pick` | `<islander> pick <n>` | Talks to the islander (the player put next to it) and picks answer n (1-4) of its dialogue as a click does: passes when the dialogue opened, closed with that answer and `Islanders.Talked` ran, so its `on.choice<n>` effects (`show`, `message`...) are checked in the same play (a `CITalk` after the play cannot be: the next play spawns the island again). |
| `use ... hidden` | `<islander> hidden <n>` | Talks to the islander, pages on to its answers and passes when answer n is not among them (a gift asked for once, `> Spare one? -> end +gift ?!gift`, is gone the second time); closes the dialogue without a pick. |
| `code` | `<name> <digits> [wrong]` | Opens the object's keypad code lock (`lock.code`) as a player does, types the digits and OK; passes when the keypad closed and the lock is open (`CodeLock`). With `wrong`: passes when the digits did not open it. |
| `carry` | `<name> to <x> <z> [below=]` | Picks up a piece of that `obj.name` (one not yet within 3 m of x z; its `on.use` runs the `carry` action) as the use key does, and puts it down at x z (`below=`: on what is under that height - a cabin under the decks over it). One line per piece: three bags on a scale (`zone.stack`) are three `carry` lines. |
| `wear` / `unwear` | `<Item>` | Puts an item on (or takes it off) in an equip slot, as play does: a hat for a `wears\|Hat_Pirate` check. It comes from nowhere and goes nowhere: the bag is not touched. |
| `zipride` | `<x> <z> [seconds=15] [show] [up\|stay]` | (`up`: from the far end to the near one, with the electric zipline tool worn and its walk key held. `stay`: hooked on at the far end with the plain tool, which can't go up: he must stand on the ground there afterwards.) Rides the zipline line whose near end is nearest x z (11-20): gives the zipline tool, puts the player on the near floor and hooks on as Raft's zipline does (`ZiplinePlayer.AttachToZipline`). Logs the line's length, how far its rope sags, how far the player hangs under the rope at the most, the lowest height over the ground on the way, where the player let go (`IsAttachedToZipline` false) and `ZiplinePlayer`'s ground settings; checks that the line carries the player to its far end and that the player stays over the ground. Two checks. Then the ride goes on until Raft lets go of the player (12-25), and the check fails when the player hangs on for 10 s, falls more than 3 m, or doesn't stand on the end's floor (within 10 m of the rope's end, not under it). It says who ended the ride: `feet` or `end` (ZiplineLanding) or `Raft`. `show` = a line the quest shows later, ridden without the quest. |
| `look` | `<object name> [seconds=2]` | Turns the player's view on the named object and keeps it there ("Look at" steps and `on.look`; stand in the zone first). `still` and `dark` steps need only `zone` + `wait` |
| `dig` | `[n]` or `at x z` | Digs up the island's buried treasure n (or the one nearest x z, within 4 m; 0, the first: `treasure` / `Treasure_Buried`) as a player's shovel does, three digs, and picks up its chest (`BuriedTreasure`, `TreasurePoint`); its `treasure.loot` is given then. |
| `kill` | `<label>` | Waits up to 15 s for the island's animals of that label, then defeats all of them (`ScKill`), the player moved to each, and puts the player back where it stood. |
| `term` | `<label> <n>[,<n>...]` | Uses the computer (`term.tests`) and plays its tests n (1 = first) right on its screen (`Terminal.PlayRight`); each must end passed. |
| `catch` | `<label> [n]` | Catches n (default 1) of the island's own spawner animals (`ScCarryHome`). |
| `craft` / `fish` | `<Item> [n]` | The player made it (crafted or cooked) / caught it with the rod: the item in the bag and the quest told (`QuestSteps.Made` / `Caught`). It counts only while that step is the current one, as in play. No machine or rod is used: check by hand that the island has a grill in reach or tells the player to bring one. |
| `gather` | `<Item> [n]` | Picks up the island's own pickups that give the item, nearest first, the player moved to each, with Raft's own hand pickup until n came into the bag (a `gather` step counts as in play). Passes when n came. |
| `tame` | `<spot or animal> to <x> <z> [to <x> <z> …]` | Feeds one of the island's animals by hand (the food held within 3 m) and walks to x z a few steps at a time with it following, until it is in its pen. More than one point = a way round things; the last is the pen. The `tame` quest step must be the current one. |
| `plan` | `<plan name>` or `end` | Clean story slate (`PlanCleanSlate`), then the world gets the plan (`ScSetPlan`); `end` puts the world's story back to Raft's. |
| `note` | `<Raft story island>` | Reads Raft's note that gives that island's frequency (`PlayNote`). |
| `tune` | `<rule>` | The Receiver tuned to a plan island's frequency (`TuneTo`); the island it brings is played next. |
| `arrive` | `<rule>` | Waits up to 90 s for the island a plan rule brings by itself (brought; it may not be loaded yet - `island` takes the player there); it is played next. |
| `sail` | `<km>` | Adds that many km to `WorldDirector.Sailed` (for a plan's km rules). |
| `expect` | see below | A check. |
| `wait` | `[s]` | Waits s seconds (default 1). Before an `expect` it is only the longest it may take: it ends as soon as the check is right. For a full wait (a chain of events must run out), put it after the last `expect`. |
| `hour` | `<h>` | Time of day (`AzureSkyHour`). |
| `day` | `<n>` or `+<n>` | Raft's day counter set, or moved on by n days (a plan's `later:10` islands). |
| `weather` | `[name]` | Raft's weather whose name contains the text, set at once (`PlayWeather`); with no name or no match, logs the weathers. |
| `log` | `<text>` | Writes the text to the log. |
| `run` | `<command> [args]` | One of the mod's dev commands (one that is done at once, not a test of its own) in the middle of the play, e.g. `run CIMouthParts flat` before a picture. |
| `reload` | `[island] [quest=<k>]` | Only in a test world: the world saved, left for the main menu and loaded again (`LeaveGame`, `LoadWorldRoutine`), the play's island found again by its id and waited for; with `island` only the island unloaded and loaded again (`GwReload`). Checks the quest is at the same step after it. Checks that quest k (default the main quest) stays at its step and that no quest of the island loses one (12-23). |
| `empty` | | In a `CI ` world or one `CINewWorld` made this session: the player's inventory emptied (its blueprints noted first), as a player makes room before a chest whose loot would drop for a full bag. |
| `storespot` | `[x z] [count] [size]` | Logs up to `count` (6) clear squares of `size` m (8) on the island's own ground for a Raft store, nearest to x z first, as ready `store - at X Z ground` lines: level within 0.6 m, at least 1 m above the sea, nothing of the island in the square up to 5 m high (`DevTests.StoreSpots` in `DevTestsStore.cs`). |
| `where` | `<name>` | Logs where the island's objects whose name starts with it are, in test coordinates, and their solid colliders' x and z extent. |
| `calm` | `<zone.id>` | Waits till that pulsing zone (`zone.pulse`: a wind machine, a fan) has just gone off; then `walk` past it. |
| `track` | `<seconds>` | Logs the player's own way every 0.2 s (a throw, a fall) and the highest point. |
| `ores` | `<name>` | The two ore lumps the island asks for: shown, on the ground, open water over them, hooked up; pictures `shot_lump_<name>_1/2.png`. |
| `fight` | `<weapon> <none\|leather\|studded> <seconds> [clocks=<object>,<object>] [until=<object shown>]` | One stand-in player fights every mod monster near, blow by blow, with the weapon's own damage, armour, real hits and salves (DevTestsFight.cs); PASS when none is left (or `until` is shown) and the player never fell. Logs time, hits, health lost, salves. |
| `quiet` | `<part>` | A part of `DevTestsQuiet.cs` on the kind in no list that stands there (what the parts are: the storyline's spoiler doc). |
| `surface` | `<x0> <z0> <x1> <z1> [step] [paint]` | Logs the top surface's height on a grid (`step` m, 4), one `surface z=` line per row from z1 down, x0 to x1 left to right, in the island frame (as `expect stand`). Shows where a den's dome really lies before a pit or dig goes near it. `paint`: each height also names the strongest ground texture there and its weight (`h/<texture>:<w>`) - a pale patch in a picture, paint or light. |
| `hide` / `show` | `<name>` | Turns off (or on) the island's renderers on objects of that exact name (`<name>/`: and everything under them) - which piece draws an odd look in a picture. |
| `picture` | `<file> <x> <h> <z> <lx> <lh> <lz> [aim=<label>] [light[=m]]` | A 1280x720 picture with Raft's camera to `recipes\play_<file>.jpg`. Heights above `Position.y`, or `+h` above what is below. Logs three `FRAME top/mid/low:` lines: the first solid thing (parent/name and metres) through 5 points across each row of the frame - to name a piece seen in a shot. `aim=`: turned to the middle of that label's living animals within 30 m (they move). A name with a space gets an underscore (`aim=Cave_crawler`). `light`: a spot light from the camera along the look (range m, default 25), as a flashlight in a dark tunnel. |
| `beam` | `<emitter>` | Traces a laser emitter's beam now and logs it: where it starts, its points, the mirrors, what it ends on, and the emitter's renderers (their middle is the beam's start). Diagnostics only: checks just that the emitter is there |
| `snap` | `<file> <object> [from] [dist] [up]` | A picture like `picture`, framed on the object's middle (its name may have spaces, e.g. an islander's `obj.name`): seen from compass bearing `from` (0 = from the north, default 180), `dist` m off (default twice its size, at least 4), `up` m higher (default 0.4 x dist). Logs where the object is. |

## Expectations (`PlayExpect`, plus `chain` and `spinsown` in `PlayRoutine`)

| Expect | Passes when |
|---|---|
| `expect step <n>` | The island's quest is at step n (0 = the first). `expect step`, `title` and `done` take a last word `quest=<k>` (2..9) for the island's further quest k (the recipe's `quest2`..`quest9`). |
| `expect title <text>` | The quest's title is exactly the text (case counts). |
| `expect done` | The quest is done. |
| `expect story <id> <n>` | The crew holds exactly n of that story item. |
| `fire <event> <object>` | Fires the object's event without its checks (`fire use bowlever`): pictures of a set piece without playing up to it. |
| `expect noprompt <object>` | The object has done its one job and shows no hint any more (`Behaviours.UsedUp`). In the skips modes only logged. |
| `expect blueprints` | Every one of Raft's story-island blueprints (`raft_blueprints.txt`) is learned, picked up during the play (hands are emptied at each island) or lies on a Raft story island the plan keeps - at a plan test's end (the user, 2026-10-18: a plan hands them all out). Fails with the ones not learned. Static check of a saved plan: `CIPlanBlueprints <plan name>`. |
| `expect survivor <id>` | That survivor (`survivor.id`) is on the world's rescued list (`Survivors.Has`). |
| `expect shown <name>` / `expect hidden <name>` | The object is shown / hidden. |
| `expect message <text>` | One of the last messages contains the text (any case). |
| `expect hurt [min]` / `expect unhurt` | Hazard zones (`zone.hazard`) took at least min health (default 1) / none from the player since the play's start or the last of these two (`Hazards.Taken`, measured round each hit). A hazard play checks its own damage: a health watch run as a separate CI command can end before the play starts. Like `height`/`stand` it waits out the step's whole settle time.
| `expect item <item> <n>` | The player has at least n of the item (Raft's unique item name, as in `content\objects\items.txt`). |
| `expect animals <label> <n>` | Exactly n of the island's animals of that label are alive; each land one stands on a floor (under 0.6 m over the first thing under it). Logs each one's place in recipe coordinates. |
| `expect animalsinside <label> <n>` | n of the live animals of that label stand under something solid (a cave's rock: a collider within 12 m over them); ones under open sky are logged with their place. |
| `expect animalsmoved <label> <m>` | One of them got at least m metres from its own place at the last `expect animals` of that label (the furthest it went, sampled every 0.2 s - a rat that ran off and came back counts). |
| `expect height <h>` | The player is within 1.2 m of h above `Position.y`. |
| `expect me <x> <z> <r> [h=<h>]` | The player themself is within r m of the point (feet within 0.8 m of h above the sea). `stand` only looks at what is there. |
| `expect stand <x> <z> h=<h> [below=<m>]` | What is at the point is within 0.6 m of h above `Position.y`. |
| `expect spinsown <name>` | The object turns about its own up axis. |
| `expect chain <rule\|Raft story island> [done\|unlocked\|locked]` | Its place in the story chain (default `done`), allowing up to 15 s. |
| `expect page <title>` | The note read is in the crew's book: Raft's notebook on a main story island, the journal else. |
| `expect quests <n> [sidetrips]` | The journal's quest count: the plan's story islands with `n` done, allowing up to 15 s; `sidetrips` also checks the plan's other islands are counted before they come. |

## Pass and fail in the log

- Each check logs `[CITEST] PASS: <what>` or `[CITEST] FAIL: <what>`. The test goes on after a failed check.
- An unknown step or expectation is a failed check, not a stop.
- The last line is `[CITEST] PASS: play <name> (<n> checks)`, or `[CITEST] FAIL: play <name>` if any check failed.
- These stop the test at once with `[CITEST] FAIL: play <name>...` and no last line: no file, not host in a world,
  an expand error, a step that needs an island before `island`, the island not loaded, the island didn't come, no
  open sea, `plan` outside a `CI ` world.
- At the end, islands brought by `island` are removed unless the last `island` line had `keep`; after a `plan` without
  `plan end`, the story is put back to Raft's. A test that stopped early leaves them; the next run's `island` removes
  old copies.

## Traps

- Before an island, only `island`, `log`, `wait`, `hour`, `plan`, `note`, `tune`, `arrive`, `sail`, `expect chain` and `expect quests` may run.
- `island`, `tune` and `arrive` reset the offset to 0. Put `offset` after them.
- `wait` is seconds here; in a recipe it is frames.
- `wait covers` waits until the cave hills and the rock round the caves' mouths stand (at most 120 s, then FAIL): put it before pictures of a cave's way in.
- `read` matches part of a note title. `open` and `reach` match a chest's `note.title` setting whole (any case).
- `use`, `expect shown`, `expect hidden` and `expect spinsown` match the object's `obj.name` setting
  (`BehaviourProps.Name`, read by `IslandObjectRef.Name`) whole, any case; set it in the recipe with
  `prop <alias> obj.name=<name>`. `where` matches object names.
- `expect spinsown`, `story` and `chain` take one word; `use`, `read`, `open`, `zone` and
  `expect title`/`message`/`shown`/`hidden` take the rest of the line (names with spaces work). `chain` and `spinsown` must be written in lower case.
- Animal labels may have spaces; the last word of `catch` and `expect animals` is the count. A label like
  `Warthog 1.4` also asks for that size (`AnimalsOf`).
- `kill` defeats every animal of the label. `catch` takes only animals of the island's own spawners.
- When a recipe's land changes, update `offset` in both `<island>.play` and `<island>_pics.play`.
- A plan test includes each island's test (`include <island>.play`) after its `tune`; in plan mode that test's `island`
  line plays the plan's copy, so the island tests must work there too.
