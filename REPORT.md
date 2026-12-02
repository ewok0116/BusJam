# Bus Jam – Case Study Report

A Unity 2022.3 recreation of Rollic's **Bus Jam**, built for the Rollic software engineering case.
This report covers what the game is, how the code is organised and which patterns it uses, how the design
changed during development (and why), the boosters, the special passengers, the level editor and how the
assets were made.

**Gameplay video:** [Google Drive](https://drive.google.com/drive/folders/1__kwb5oKA4FpOYeBKe-YGe6v5Ou8Pd2x?hl=tr)

<p align="center">
  <img src="Docs/images/01_start_screen.png" width="230" alt="Start screen">
  <img src="Docs/images/02_gameplay_start.png" width="230" alt="Gameplay">
  <img src="Docs/images/13_seated_waiting.png" width="230" alt="Passengers seated in the bus and waiting">
</p>

---

## 1. The game

The game is based on **Bus Jam by Rollic**, a casual puzzle where a crowd of coloured stickmen has to be
loaded onto buses of the same colour. We kept the original's rules and feel, and rebuilt the code, scenes,
UI and assets for this project.

**Core loop**
- The board is a grid of passengers. The top row is the exit.
- A passenger can be tapped only if it has a free path to the exit. Tappable passengers have a thick black
  outline, as in the original. Blocked ones are drawn darker with a thin outline.
- If the passenger's colour matches the bus at the stop, it walks to the bus and sits down. Otherwise it waits
  in one of the **5 waiting slots**.
- A bus has 3 seats. A full bus drives off, the next one pulls in and immediately takes any matching passengers
  from the waiting slots. This can chain into several departures in a row.
- **Win:** every bus is filled. **Lose:** the timer runs out, or all 5 waiting slots are full.

**Screens.** All screens live in one `Game` scene as UI panels: start screen → gameplay HUD → win / fail
screen → start screen of the next level.
- The HUD shows the level, the timer, a settings button and the booster bar.
- The settings panel pauses the game and offers Restart, Home and Sound on/off.
- The win screen offers Next Level and Home; the fail screen offers Restart and Home.

<p align="center">
  <img src="Docs/images/07_settings.png" width="230" alt="Settings">
  <img src="Docs/images/08_level_complete.png" width="230" alt="Level complete">
  <img src="Docs/images/09_time_up.png" width="230" alt="Time's up">
</p>

### The timer starts with the first move
After "Tap to continue", the timer does **not** start right away. It starts with the player's **first move**.
We took this from other Rollic games: the player gets a moment to read the board without losing time, so the
time limit measures solving, not reading. In code, `PlayingState` only starts the `LevelTimer` once the first
passenger has actually been sent (`_clockStarted`).

---

## 2. Architecture

```
Presentation (Unity)    Views (BoardView, PassengerView, BusView), UI screens, InputHandler,
                        decorations, AudioManager, SceneLayout anchors, CameraFitter, object pools
        ▲  rule events (Observer) + presentation events + AnimationQueue
Game logic (pure C#)    GameSession, GridModel, PathFinder, WaitingArea, Bus queue, LevelTimer,
                        passenger traits, bus kinds, commands
        ▲
Data                    LevelData (JSON), GameConfig (ScriptableObject), save data
Composition root        GameBootstrapper → GameContext (everything is passed in explicitly)
```

- **`Scripts/Core` is its own assembly** (`BusJam.Core`, `noEngineReferences: true`). The rules cannot
  reference Unity, so they are deterministic, fast to test and reused as-is by the solver and the level editor.
- **`Scripts/Game`** is the Unity side: bootstrap, game states, presentation, boosters, audio, persistence and
  the level editor.
- **The logic resolves instantly; the views catch up.** When a passenger is tapped, `GameSession` updates the
  model in one step and publishes events. The views turn those events into animations, and the animations decide
  when the player sees the result.
- **No singletons and no service locator.** `GameBootstrapper` is the composition root: it creates the services
  and hands them to whoever needs them through `GameContext` or constructors. Dependencies stay visible and each
  part can be replaced.
- **Looks are data.** Colours, camera framing, timings and the look of every special passenger or bus kind live
  in `GameConfig`. Changing them needs no code.

### Design patterns
Pattern names follow *Game Programming Patterns* (R. Nystrom).

| Pattern | Where | Why |
|---|---|---|
| **State** | `StateMachine`, `GameStates` (Start / Playing / Win / Fail) | Exactly one active state; invalid combinations (e.g. taps on the win screen) cannot happen |
| **Observer** | `EventBus`, `GameEvents`, `PresentationEvents` | The rules don't know about views, UI or audio. `AudioManager` only listens; removing it just mutes the game |
| **Event Queue** | `AnimationQueue` with dependency steps | Each animation waits only for what it depends on, so several passengers can move at once while chained effects still play in order |
| **Command** | `MovePassengerCommand`, `CommandHistory` | Moves are recorded. Replaying them restores a level in progress, and the stored undo data powers the Undo booster |
| **Strategy + Registry** | `IPassengerTrait`, `IBusKind`, `IBooster` | Each special rule or booster lives in one class; game, validator, solver, editor and UI just ask it |
| **Type Object / data-driven looks** | `GameConfig` (colours, `MarkerVisual` look per trait or bus kind) | New colours and new looks are data, not subclasses |
| **Component** | `IPassengerDecoration` scripts on look prefabs, `FaceCameraYaw` | Visual behaviour is added by attaching a component, not by editing `PassengerView` |
| **Update Method** | `LevelTimer.Tick`, driven by the active state | Time-based logic stays testable |
| **Dirty Flag** | `PathFinder` | The exit BFS reruns only when the grid has changed |
| **Object Pool** | `BoardView` (`UnityEngine.Pool.ObjectPool`) | No Instantiate/Destroy churn between levels |
| **Flyweight** | `ColorPainter` + `MaterialPropertyBlock` | One material for every colour; colour and outline are set per object |
| **Prototype** | Prefabs instantiated from `GameConfig` | Designers edit the prototype in the editor, code clones it |

### Algorithms and data structures
- **Exit check and walking route:** a multi-source BFS from the free top-row cells gives an O(1) "can this
  passenger leave?" lookup and the shortest route through a parent table.
- **Bus cascade:** a loop, not recursion: full bus leaves → next arrives → boards matching waiting passengers → repeat.
- **Structures by access pattern:** a FIFO queue for buses, a fixed array for the waiting area (passengers leave
  from any slot and the others don't shift), a 2D array for the grid.
- **Level solver:** iterative DFS with memoised states. Waiting slots are stored as per-colour counts so
  equivalent states collapse into one.
- **Save / resume:** a save is the move list plus the remaining time. Loading replays the moves silently on a
  fresh session.

---

## 3. How the architecture changed during development

Several parts of the design changed once we played the game and saw where it fell short. Each item below says
what it was, what it became, and why.

**1. Generated scenes → scenes and prefabs as normal assets.**
Early on, a one-time setup tool generated the scenes, UI and prefabs from code. Once the layout, sprites and
prefab sizes were tuned by hand in the editor, running the tool again overwrote those changes. We removed it.
Scenes, prefabs and `GameConfig` are now ordinary assets edited in Unity, and they are the single source of truth.

**2. One animation queue → dependency-based animation tracks.**
At first every animation went through one sequential queue. Tapping passengers quickly felt slow, because each
one waited for the previous passenger to reach its slot. Now each passenger has its own track, and a step declares
only what it depends on: its own previous step, the bus being at the stop, or everyone seated before the bus
leaves. Several passengers walk at the same time, and cause and effect still read in the right order.

**3. Logical slots vs. visual slots.**
Because the logic is instant and the visuals are not, two passengers could aim for the same waiting slot, or a
passenger would enter from the back of the row. `BoardView` now *claims* a visual slot at tap time, always the
first free one from the front. A slot stays closed until its passenger has actually boarded. When all slots are
claimed, further taps are refused until a bus frees one (`CanTakeTap`).

**4. Passengers of the next bus.**
A passenger whose bus had not arrived yet used to stop halfway and wait. Now it walks towards a waiting slot like
any other passenger. If its bus pulls in while it is still walking, it turns towards the bus without stopping.
This uses a "follow a moving target" step instead of a fixed destination.

**5. Rule events → rule events + presentation events (audio).**
Sounds were first tied to the rule events. But rules resolve instantly, so the "bus leaves" sound played before
the bus visibly moved. We added a second event family, `PresentationEvents` (`PassengerSeated`, `BusPulledIn`,
`BusDriveOffStarted`, ...). `BoardView` publishes them in sync with the animations. `AudioManager` subscribes to
these and nothing references it, so the audio is fully decoupled.

**6. Command history → undo + boosters.**
The command history existed to replay a saved level. To build Undo, `MovePassengerCommand` now also stores what
is needed to reverse a move: passenger id, colour, trait and the waiting slot it went to. On top of that came a
separate booster layer (`IBooster`, `BoosterRegistry`, `BoosterBarView`) so new boosters don't touch the game
states or the UI code (see section 4).

**7. Text labels → 3D looks, defined as data.**
Special passengers and buses were first marked with floating text ("R"). They now use 3D models: a cap for a
reserved passenger and a flag for a reserved bus. The model, offset, rotation and scale come from a `MarkerVisual`
entry in `GameConfig`, so changing a look is a data change.

**8. Ice: from a number to a data-driven decoration.**
- *Number → model inside `PassengerView`.* The ice counter became a transparent ice block around the passenger.
  The first version put the ice fields and logic directly into `PassengerView`.
- *→ a component on the Passenger prefab.* To keep `PassengerView` closed to change, the ice moved into its own
  `IceDecoration` component behind an `IPassengerDecoration` interface, the same idea as the boosters.
- *→ a look prefab in `GameConfig`.* Two problems remained. Every passenger carried every decoration, even when
  it didn't need it. And a decoration couldn't tell *which* trait made a passenger frozen, so a future "cloak"
  trait would also have shown an ice block. Now the ice is the look prefab assigned to the ice codes (`1-9`) in
  `GameConfig`. It is spawned only on frozen passengers, and `MarkerDisplay` forwards state changes to any
  `IPassengerDecoration` on that prefab.
- *→ the body tint too.* The light-blue tint of a frozen body was the last piece of ice in `PassengerView`. It
  moved into `IceDecoration` through `IPassengerDecoration.TintBody`, so `PassengerView` no longer knows about ice
  at all.

**9. Ice damage stages.**
The ice block breaks over the last moves: whole → cracked → half broken → gone. The models are an ordered list on
the decoration, so more stages are data. The block is fitted to the passenger once and the result is cached,
instead of being measured on every move.

**10. Readability: toon shader with an outline.**
Our first colours were dark next to the original. Passengers now use a toon shader with an inverted-hull outline.
Tappable passengers get a thick black outline and the others a thin one. Outline colour and width are set per
object through a `MaterialPropertyBlock` and can be tuned on the prefab.

**11. Seated passengers and accessories that follow the body.**
Passengers used to stand on the seats. A `Sit` animation was added on the same rig, and `PassengerView` plays it
when the animator has a `Sit` state. This exposed a problem: the cap was attached to the passenger's root, so when
the body sat down the cap stayed in the air. Accessories now follow an anchor bone (the head), measured in its
rest pose so the cap sits the same way whatever pose the passenger is in. A per-look **Face Camera** option
(`FaceCameraYaw`) keeps the "R" on the cap readable while the passenger walks or sits sideways in the bus.
Its first version looked the camera up with `Camera.main`, a global lookup the rest of the code avoids. The camera
is now handed down from the composition root (`GameBootstrapper` → `BoardView` → the views), and the floating
labels ("?") get it the same way.

**12. Camera framing that leaves room for the HUD.**
The level, timer and settings badges covered the buses. Instead of only moving the UI, `GameConfig` got a
`cameraTopReserve` next to the existing `cameraBottomReserve`: the camera keeps empty space above the buses for
the HUD, the same way it keeps space below the board for the booster bar.

**13. Timer start.**
The timer first started when the level appeared. It now starts on the first move (see section 1).

---

## 4. Boosters

Below the board is a booster bar, as in the original game. For now it holds one booster: **Undo**.

<p align="center">
  <img src="Docs/images/30_undo_before.png" width="230" alt="Before the move">
  <img src="Docs/images/31_undo_after_move.png" width="230" alt="After the move: Undo is lit">
  <img src="Docs/images/32_undo_after_undo.png" width="230" alt="After Undo: the passenger is back, 2 uses left">
</p>

*Left: before the move. Middle: a blue passenger was sent to a waiting slot and the Undo button lights up.
Right: after Undo the passenger is back on its cell and the counter shows 2 uses left.*

- **Undo** takes back the last move: the passenger walks from its waiting slot back to its cell. It can be used
  3 times per level (the count badge on the button), and the button lights up when it can be used.
  It only works while that passenger is still in its waiting slot. Once it has boarded, the bus may already have
  left, so the move can't be reversed.
- **Structure:**
  - `IBooster`: `Id`, `CanUse`, `Use`. A booster only reaches the game through a small `BoosterContext`
    (session, event bus, "is the game ready for input").
  - `BoosterRegistry` maps ids to boosters.
  - `BoosterBarView` has one serialized slot per button (booster id, button, count label, uses per level).
    It greys buttons out when a booster can't be used.
- **Adding a booster:** write one class, register it, and add a button slot in the Inspector. The game states,
  `GameSession` and the rest of the UI don't change. A `BoosterUsed` event lets the save system, sounds or
  analytics react.

---

## 5. Special passengers

Bus Jam's special passengers are included. Each one is written into the level file as a character in an optional
`modifiers` layer, so older levels without that layer stay valid.

| Trait | Level code | Rule |
|---|---|---|
| **Secret** | `?` | Its colour is hidden until a neighbouring cell is cleared |
| **Reserved** | `R` | Rides only a reserved bus of its colour. A reserved bus keeps 1 of its 3 seats for it; the other 2 are for regular passengers |
| **Ice** | `1`–`9` | Can't be tapped until that many moves have been made |

### Secret

<p align="center">
  <img src="Docs/images/20_secret.png" width="230" alt="Secret passenger">
</p>

A secret passenger is drawn as a dark body with a "?" over its head, so the player can't plan around its colour.
As soon as a neighbouring cell is emptied, it shows its real colour and plays like a normal passenger.

### Reserved

<p align="center">
  <img src="Docs/images/24_reserved_caps_closeup.png" width="300" alt="Reserved passengers with caps">
  <img src="Docs/images/25_reserved_bus_flag_closeup.png" width="300" alt="Reserved bus with a flag">
</p>

A reserved passenger wears a red "R" cap, and a reserved bus carries an "R" flag. In the level file a reserved
bus is written in lower case (`r` = reserved red). The cap follows the passenger's head and always turns its "R"
toward the camera, so it stays readable while the passenger walks or sits sideways in the bus.

### Ice

<p align="center">
  <img src="Docs/images/21_ice_more_moves.png" width="180" alt="Ice block with several moves left">
  <img src="Docs/images/22_ice_later.png" width="180" alt="The same block a few moves later">
  <img src="Docs/images/23_ice_last_move.png" width="180" alt="Half-broken block on the last move">
</p>

A frozen passenger sits inside an ice block and can't be tapped. Each ice passenger has its own number in the
level file, so in the same level one block can melt after 3 moves and another after 5. The block cracks over the
last moves (whole → cracked → half broken) and then breaks away. The passenger's body is also tinted icy blue
while it is frozen.

### How a trait is built

- **Rule (Core):** a class deriving from `PassengerTrait` (Strategy), registered once in `PassengerTraits`.
  It answers three questions: can it be tapped (`IsFrozen`), is its colour hidden (`IsHidden`), and which bus
  does it ask for (`BusTag`). `GameSession`, `LevelValidator`, `LevelSolver` and the editor only ask these
  objects, so each rule lives in exactly one class.
- **Look (data):** an entry in `GameConfig → Passenger Markers` with the trait code (a single code, a range
  `1-9` or a list `A,B`) and a look prefab.
  - A plain model (the cap) is attached to the head and follows it.
  - A prefab with an `IPassengerDecoration` script (the ice) also reacts to the passenger's state and can tint
    the body.
- **Level editor:** trait brushes are built from the registry, so a new trait gets its button automatically.

Adding a new special passenger therefore means one trait class, optionally one decoration script, and one
`GameConfig` entry. `PassengerView`, `BoardView` and `GameSession` stay unchanged. Bus kinds (`IBusKind`, e.g.
the reserved bus) follow the same pattern.

---

## 6. Level editor

<p align="center">
  <img src="Docs/images/10_level_editor.png" width="250" alt="Level editor">
  <img src="Docs/images/11_level_editor_grid.png" width="250" alt="Level editor grid panel">
</p>

The level editor is a separate scene (**Bus Jam → Open Level Editor Scene**):
- Browse, create, duplicate, save and revert levels; set the grid size and the **time limit**.
- Paint cells (left click paints, right click erases), paint traits (Secret, Reserved, Ice N), and edit the bus
  order (add a regular or reserved bus, auto from grid, shuffle, click a bus to remove it).
- **Live validation:**
  - Passengers per colour must equal buses × 3.
  - Tagged passengers must fill exactly the seats their bus kind keeps.
  - No passenger may be walled in.
- **Check solvable:** the DFS solver proves the level can be won.
- **Generate:** a random level that is guaranteed valid and solvable, using the current size and time.
- **Save & Test Play:** plays the level and returns to the editor afterwards.
- **Scales with the screen:** the panels use the same formula as a Canvas Scaler set to *Scale With Screen Size*
  (adjustable reference resolution and match). On a portrait screen the panel fills the width; on a wide screen
  a grid preview appears next to it.

### Game scene vs. level editor scene

| | Game scene (`Game.unity`) | Level editor scene (`LevelEditor.unity`) |
|---|---|---|
| Who it is for | The player | The level designer |
| Look | Bright and colourful: park background, road, 3D board and buses | Deliberately dark: slate background and dark panels |
| Interface | Canvas UI: start screen, HUD, settings, win/fail screens, booster bar | Editing panels (IMGUI) and a full-screen grid panel |
| What a tap does | Sends a passenger towards the exit | Paints a cell, a wall or a trait |
| Rules | Plays the level: timer, fail conditions, boosters, save and resume | Checks the level: validation, solvability, random generation |
| Saves | The player's progress (moves made, time left) | The level files in `Resources/Levels` |

<p align="center">
  <img src="Docs/images/40_editor_test_play.png" width="230" alt="Level 7 played from the level editor">
  <img src="Docs/images/41_game_scene.png" width="230" alt="Level 7 in the game scene">
</p>

*The same level (Level 7) twice. Left: played from the level editor. Right: played in the game scene.*

**The editor is deliberately darker than the game.** Because the editor can test-play levels with the same board
and pieces as the game, the two would otherwise look identical. The editor's darker lighting and greyer board make
it obvious at a glance that you are in the level editor and not in the real game. Both scenes read the same `GameConfig` and the same level files, and the editor's "Save & Test Play"
opens the level in the real game rules, so what the designer tests is exactly what the player gets.

Levels are human-readable JSON files in `Resources/Levels`, which also keeps git diffs clean:
```json
{ "width": 5, "height": 4, "timeLimit": 60,
  "rows":      ["RGBRR", "BRGB.", "GR.R.", "....."],
  "modifiers": [".....", "?..3R", ".....", "....."],
  "buses": "BRrG" }
```

---

## 7. How the assets were made

The 3D models and the UI art were made with **Claude**, **Meshy AI** and **Unity assets**:
- **Unity Asset Store:** the free *Free Pack - Stick Man* by Polyone Studio was used for the stickman
  passenger character.
- **Meshy AI** generated the models (stickman, bus, tiles, road, obstacles, cap, flag, the three ice stages) and
  the UI art (start screen, panels, frames, buttons, backgrounds).
- **Claude** wrote the Blender scripts that turned the raw models into game-ready assets, run headless:
  - decimated from roughly 0.8–2M triangles down to 0.7k–12k;
  - normalised: pivot on the ground and centred, game scale, Unity axes;
  - the stickman was given a small rig with Idle, Walk and Sit animations;
  - the scripts are in `Tools/AssetGeneration`.
- **Unity assets** cover the rest: TextMesh Pro for text, the particle system for the exhaust smoke, and
  Unity's built-in UI and animation systems.

On the rendering side, colours are applied at runtime with a `MaterialPropertyBlock`, so one material serves
every colour. Passengers use a toon shader with an outline, and the ice uses a small transparent shader (texture
tint, fresnel edges, light highlight).

---

## 8. Tests

EditMode tests (**Window → General → Test Runner**, 31 tests) cover:
- the path finder (including the dirty flag);
- boarding, the waiting area, the bus cascade and win/lose;
- the timer and replay;
- the validator, solver and generator;
- every passenger trait and undo.

The solver's solutions are checked against the real `GameSession`.

---

## 9. How to run

Gameplay video: [Google Drive](https://drive.google.com/drive/folders/1__kwb5oKA4FpOYeBKe-YGe6v5Ou8Pd2x?hl=tr)

1. Clone the repository: `git clone https://github.com/ewok0116/BusJam.git`
2. In Unity Hub, add the inner `BusJam` folder (the one with `Assets`) and open it with **Unity 2022.3.19f1**.
   The first open rebuilds the `Library` folder and takes a few minutes.
3. Open `Assets/_Project/Scenes/Game.unity` and press Play.
4. Level editor: **Bus Jam → Open Level Editor Scene**.
5. To start over from level 1: **Bus Jam → Reset Save Data**.

The project uses the Built-in render pipeline and only Unity's own packages; there is no third-party code.
The only third-party asset is the free *Free Pack - Stick Man* visual pack from the Unity Asset Store, which the
case allows.

## 10. Limitations and next steps

- Only one booster (Undo) so far. The booster layer is ready for more, for example shuffle or an extra slot.
- Tweens are hand-written coroutines; a production project would likely use a tween library.
- The level editor UI uses IMGUI, which is fine for an internal tool.
