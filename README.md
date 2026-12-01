# Project LSD — Floor 100

A small top-down sensory stealth prototype for Game Off 2026. All player-facing text is English.
Source code and original assets are provided under a proprietary license. Personal play and private source inspection are permitted; reuse in other projects is not. See LICENSE.

## Open and play

1. In Unity Hub, add this folder as an existing project.
2. Open with **Unity 6000.4.7f1** (the installed version with WebGL support).
3. Open `Assets/Scenes/Floor100.unity` and press Play.
4. Click **START**. Find the green service stairs in the north-east room.

Controls: **WASD** move, **mouse** aim, **left click** toggle the flashlight in LIGHT mode or throw in SOUND, **Shift or right click** cycle senses, **1/2/3** select a sense directly, **Esc** pause.

## Input configuration

The project uses **Unity Input System 1.20.1** exclusively. Active Input Handling is **Input System Package (New)**.

Edit `Assets/Input/ProjectLSD.inputactions` in Unity's Input Actions editor:

- **Gameplay**: Move (normalized WASD composite), Point, Throw, CycleSense, LightSense, SoundSense, ScentSense, Flashlight.
- **System**: Pause, kept active while paused so Escape can resume.
- **UI**: Point, Click, ScrollWheel, Navigate (arrow keys), Submit (Enter/Space), Cancel.

Player and Session reference this asset in the Inspector. The scene's EventSystem uses **InputSystemUIInputModule**, with its action references serialized in the scene. Start and Resume clicks are prevented from also throwing a bolt. No runtime input bindings are constructed in code.

If Unity was already open during migration, restart the Editor to activate the new input backend. Controls are currently keyboard and mouse only.

## What is in the prototype

- One hand-authored floor, one creature, one throwable type.
- Light reveals color and the stairs marker. Walls block the flashlight. Changing senses switches it off; returning to LIGHT requires another click.
- Impacts and footsteps reveal temporary monochrome patches in sound mode.
- Scent mode shows fading creature trails and the player's light-blue diamond trail. It is not a precise live radar.
- The creature is silent. It patrols, investigates player/bolt sounds, notices direct flashlight exposure, and smells the player within a configurable radius, including through walls. It cannot be killed. Only bolt echoes reveal its body in sound mode; player footsteps reveal the environment only.
- Reusable bolts, finite rechargeable light, win/loss screens, pause and restart.
- Resizable floor holes: lethal to the player, swallow bolts, and block creature navigation.
- Standard uGUI Canvas / Text / Image / Button. No runtime IMGUI.

This is a **mechanics prototype**, not a finished jam submission. The art is geometric placeholder work. Bolts use a limited, recoverable supply; sound propagation uses radial reveals with simple hearing attenuation, and enemy navigation uses a small grid. There are no other pickup or inventory systems. The Editor can generate separate test floors; no runtime procedural generation is used.

## Editing

The complete hierarchy is serialized in the scene. There is no runtime scene builder and no editor menu that rebuilds or overwrites your level.

- **FLOOR 100**: move or resize walls, equipment, stairs and patrol points directly in Scene view.
- **ACTORS / Player**: movement, flashlight, collision radius, throwing speed and cooldown.
- **ACTORS / Creature**: patrol, investigation and chase speed, **Smell Radius** (default 4 world units; 0 disables detection), scent lifetime, navigation bounds. The selected creature displays its smell radius as a green gizmo. Smell Lifetime controls its trail, not its player detection range.
- **SYSTEMS / Sensory field**: echo fade, audio and references.
- **SYSTEMS / Session**: exit radius and UI references.
- **UI**: editable Home, HUD and Result/Pause panels. Toggle panels in the Inspector to preview them outside Play mode. Runtime starts with Home visible.
- **BOLT POOL / SCENT POOL**: pre-authored reusable objects. No GameObjects are instantiated during play. Their renderers are disabled when unused.

Wall colliders must use the **Walls** layer (8). Keep navigation bounds aligned with the floor; the creature builds its navigation data once at start. Its navigation grid has one-unit cells, so passages should be at least two units wide. Actor visuals use a fixed-size world collision radius; changing the visual scale does not change that radius.

The shader shows the full layout outside Play mode for convenient editing. During play it uses global perception values and a small CPU-generated visibility texture. Rendering uses the built-in pipeline, no post-processing or realtime 3D lights. The synthesized impact WAV is original project content.

### Floor holes

Drag **`Assets/Prefabs/FloorHole.prefab`** into the scene, or duplicate either linked hole already under **FLOOR 100**. Change **Transform Scale X / Y** to set the rectangle's overall width / height in world units. Position it with the Move tool; optional rotation around Z also works. Keep Scale Z at 1 and the prefab's Z position at 0.15 so it renders above the floor and below actors.

The striped rim is safe; the dark opening occupies 88% of the rectangle's width and height. Its BoxCollider2D scales with the root. Keep its size at `(0.88, 0.88)`, offset at zero, and layer **Holes** (9). It is intentionally not a trigger: creature steering treats it as an obstacle, while player/bolt wall casts ignore that layer and use separate swept fall checks.

- **Player:** crossing the opening with the character's centre starts a short falling animation and a dedicated loss screen. Brushing the safe rim is allowed.
- **Bolt:** crossing an opening starts a shrinking fall animation and a descending sound; it produces no floor-impact echo and returns to the existing pool. Walls encountered first still cause a bounce.
- **Creature:** both route planning and physical steering avoid holes. Narrow openings between grid centres are checked along route edges. A sound target inside a hole resolves to a safe nearby point; unreachable paths do not fall back to a straight chase.
- **Visuals:** the flashlight reveals a broken yellow rim around a dark interior. Sound mode shows a gap in the revealed floor pattern, not a bright filled rectangle. Scent mode does not reveal the rim.

Set `Fall Duration` and `Fall Sound` on the prefab's Floor Hole component. Layout edits are intended before entering Play mode: the navigation grid is built at start. Keep usable passages at least two world units wide for the one-unit navigation grid.

Automated hazard regression checks run via Unity batch mode with `-executeMethod HoleVerification.Run` in an isolated project copy. They temporarily manipulate existing authored objects and reload the scene without saving test changes.

## WebGL

Use **Project LSD → Build WebGL**. The command validates the authored scene and writes to `Builds/WebGL`.

The custom HTML shell caps pixel density at 1.5 and keeps a 16:9 canvas. Gzip with decompression fallback is enabled, so a host does not need custom compression headers. Browser focus loss pauses the game.

For a local preview, run `node Tools/serve.mjs` from the project folder and open `http://localhost:8080`. Stop the server with Ctrl+C. Do not open `index.html` using a `file://` URL.

For itch.io, zip the **contents** of `Builds/WebGL` so `index.html` is at the archive root. Upload as an HTML game and use a 1280 × 720 embed or fullscreen. Publication and jam submission have not been performed.

## Design questions to playtest

1. Does switching senses change the player's next decision, or merely become a repeated sequence?
2. Does scent provide useful timing information without eliminating uncertainty?
3. Do thrown bolts require positioning, or trivialize the creature?
4. Is failure understandable? Is the player navigating intentionally rather than bumping into invisible walls?
5. Does battery recovery cause idle waiting? Tune or replace it if it does.

Do not add more floors or object types until these questions have useful answers.

The creature uses layer **Creature** (10) and an authored CircleCollider2D for bolt impacts. Bolts bounce and create reveal echoes on contact without dealing damage. Walls and holes still take priority when encountered before the creature. Smell ignores walls, but movement always follows safe navigation; after losing detection, chase memory lasts 2.2 seconds.

### Bolt descent at the stairs

Bolts entering the authored service stairs disappear at the entrance and produce three localized impacts, 0.28 seconds apart by default. Each successive impact has lower volume, hearing range and reveal radius. They can attract the creature and reveal its nearby body in sound mode. The bolt returns to its pool after the third impact, without an extra lifetime pulse. Pause suspends the sequence. Walls, creatures and holes encountered before the entrance retain priority.

The entrance follows the existing stairs Transform (the local unit quad); no runtime hierarchy is created. Adjust **Stair Impact Interval** on all Bolt components to tune the rhythm. The first reveal uses **Impact Reveal Radius**. Implementation added without recompiling or a Play Mode test.


## Level generation and selection

Open **Project LSD > Level Generator** in Unity (outside Play Mode).

- **Seed** reproduces the geometry with the same generator version, settings and saved Floor100 template. **New random seed** changes it.
- **Holes** (0–8) and **Obstacles** (0–14) set exact counts; generation fails rather than silently lowering the requested count.
- **Minimum route to stairs** (12–40) measures the shortest safe grid route between the starting position and stairs centre, in world units. It is not a difficulty rating or straight-line distance.
- **Generate and inspect** saves and opens the new scene so its ordinary objects and linked hole prefabs can be edited.
- **Generate & Play** saves a new scene and starts its gameplay automatically, without requiring inspection of the layout first.
- **Play level selection** opens the authored `Assets/Scenes/LevelSelect.unity` menu. Use PREVIOUS/NEXT and PLAY. The original Floor100 is included; newly generated scenes are added automatically.

Output is `Assets/Scenes/Generated/TestFloor_<seed>.unity`. Existing files always get a new unique suffix, including repeated seeds; the original level and previous generated levels are never overwritten. No new sample level is generated until you press a generation button. Save modified scenes when Unity asks before switching; the generator reads the saved Floor100 template.

Generation uses six rooms with a random connected room graph, three-unit doorways and optional extra connections. Props and holes must retain a connected navigation graph using swept circle clearance. Spawn and stairs have clear areas; the creature starts at least seven units away (or smell radius + two if larger). Creature patrol points are selected on the same connected graph. Failure after a bounded number of attempts discards only the newly created copy. Navigation is validated for the initial generated geometry; manually moving walls/holes afterwards can invalidate it.

Select **SYSTEMS / Session > Generated Floor Info** in a generated scene to read its seed, settings and initial route length. Runtime tuning is copied from the saved template. This generator assumes the current 26 × 16 perimeter, navigation bounds and named divider/equipment groups of Floor100; it is not an arbitrary-scene generator.

The menu reads enabled entries from Assets/Resources/LevelCatalog.asset. Add playable scenes there, set display names/descriptions and reorder entries to control progression. Editing the catalog synchronizes Build Settings; disabled entries are hidden. LevelSelect remains the first build scene. Try Again reloads the same level; Home returns to the selector. All runtime UI is authored standard Canvas UI, with no runtime hierarchy construction.

This change was checked statically without launching Unity or rebuilding WebGL. Run the generator and Play Mode before relying on a generated floor for balance conclusions.


## Limited bolt supply

On **ACTORS / Player > Bolt Inventory**, set **Starting Bolts** (default 3) and **Bolt Pickup Radius** (default 0.65 world units). The starting count is capped at the number of authored objects assigned to the player's Bolts array (currently six). To support more than six, duplicate and assign additional scene bolts; no runtime objects are created.

Each successful throw consumes one bolt. After its final impact pulse, a bolt stays on the floor and reserves its pool slot until collected. Walk within pickup range in any sense mode to recover it automatically; a wall or hole between player and bolt blocks collection. Resting bolts are visible through the normal sensory rendering, not permanently glowing through walls. They emit no recurring sound.

Bolts falling into holes or down stairs are permanently lost for that attempt. Returning their visual object to the pool does not refund ammunition. The HUD shows BOLTS remaining and a recovery hint at zero. Retry or starting another level resets the supply to that scene's Starting Bolts value.

Implemented without recompiling or running Play Mode. Check depletion, floor recovery, repeated recovery prevention, wall/hole obstruction and permanent loss in Unity before balancing the supply.


## Scent, flashlight cycle, version and time (1.1.0)

- **Player > Player Scent Trail**: Spacing defaults to 0.8 world units and Lifetime to 12 seconds. Movement, not elapsed stationary time, deposits marks. Each scene has 64 pre-authored renderers under **ACTORS / PLAYER SCENT POOL**. Blue diamonds distinguish the player's trail from the creature's green circular marks. Both appear only in SCENT mode and fade with age. The fixed pool overwrites the oldest mark if exhausted; unusually long lifetimes or very small spacing may require a larger authored pool.
- The creature detects only fresh marks within **Smell Radius** and progresses to newer detected marks. Direct player detection takes priority, then trail investigation, then sounds. Reaching the last mark starts a local search, controlled by **Creature > Trail Search Seconds** (default 3). It does not know the full trail outside detection range. Chase memory now retains the last detected location instead of following an unseen player through open darkness.
- **Player > Light**: battery drains only while lit, and recharge starts only at zero. During recharge ignition is locked until completely full. Switching off with residual charge preserves it and permits later ignition. Switching off within **Flash Window Seconds** (0.5) consumes at least **Flash Minimum Cost** (0.2 = 20%) in total, including normal drain; changing sense counts as switching off. Pausing does not spend charge or advance recharge.
- Player body colors are yellow in LIGHT, white in SOUND and acid green in SCENT.
- The HUD timer accumulates active gameplay across floors and failed attempts. It excludes menus, intros, pauses and the fall animation. Results show the accumulated TIME in minutes, seconds and tenths. The timer resets when a new run starts.
- **Player Settings > Version** is now **1.1.0**. Use numeric versions such as 1.1.1 or 1.2.0. **NEW VERSION** appears for a run when `Application.version` exceeds the highest version saved in `ProjectLSD.LastSeenVersion`, or that PlayerPrefs key is missing. The preference is saved immediately; equal/older versions do not notify or lower the saved value. WebGL persistence belongs to the browser/site storage; clearing it causes the notice again. The badge remains available across scene changes in that run.

All 11 scenes have the new trail and UI references serialized. No runtime hierarchy building was introduced. Static scene checks passed; these changes have not been compiled or tested in Play Mode, and the existing WebGL build has not been updated.

SCENT mode has no left-click throw action. The timer is positioned lower beneath the header and rendered after the HUD panels. The WebGL template suppresses the canvas context menu so right click can change senses. No rebuild or Play Mode test was performed.


## Level catalog

Select **Assets/Resources/LevelCatalog.asset** in the Project window. Each entry has **Scene** (drag a scene asset), **Enabled**, **Display Name** and **Description**. For example, `Floor 99` + `Dining room` displays as `Floor 99 / Dining room`. Descriptions can be empty. Reorder the list to set both menu order and NEXT LEVEL progression. This changes display text, not scene filenames or level geometry.

The same asset is assigned to LevelSelect and every playable Session. Menu titles, HUD floor label, home objective/schematic heading and result headings/messages use it. Scene paths are derived from the scene asset references in the Editor and serialized for WebGL; gameplay still loads one scene at a time. Missing, disabled, duplicate and unavailable scenes are skipped. Catalog edits synchronize the build list to enabled catalog entries plus LevelSelect; add playable scenes to the catalog rather than directly to Build Settings.

The generator appends new entries with provisional names and `Test floor` descriptions without changing existing names/order. Ten existing entries were populated (Floor 100: Service wing; Floor 99 through Floor 91: Test floor). Static asset checks only; no Unity compilation or Play Mode run for this change.

### Catching a returning bolt

After at least one bounce, a flying bolt that touches the player's collision circle is immediately recovered in any sense mode. Swept segment checks cover both bolt travel and player movement. Catching uses body radius plus bolt radius, not the larger ground-pickup radius. Wall obstruction and earlier hole/stair entry prevent a catch. The initial outgoing throw cannot be caught, and a caught bolt emits no additional impact echo. Ground pickup is unchanged. Not compiled or checked in Play Mode.
