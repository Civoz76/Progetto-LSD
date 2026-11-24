# Prototype verification — 2026-11-05

Unity version: 6000.4.7f1. Target: WebGL 2.0, built-in rendering pipeline.

## Verified

- Unity imported the authored scene and compiled scripts and shader.
- Scene checks passed: component references, material/shader references, player and creature spawn clearance.
- Release WebGL build completed successfully (approximately 5.5 MB reported by Unity).
- Browser checks: home and Start, WASD movement, flashlight rendering, sound reveals from thrown bolts, scent trails, creature capture, escape victory, pause/resume, Home and immediate Try Again.
- No error/warning-level browser console entries during the final observed smoke test.

## Limits and design findings

- The floor is a small mechanics test, not a 3–5 minute finished level. A known route was completed in about nine seconds of movement, using sound mode only and no thrown distractions.
- Consequently, the prototype does not yet establish that all three senses are strategically necessary. Level design and the flashlight's unique utility need another iteration before expanding content.
- The creature and resource economy are preliminary. Unlimited bolts and rechargeable light are tuning choices, not validated balance.
- Sound uses radial reveals; scent uses overlapping circular marks. These are readable placeholders, not final visual effects or physically accurate propagation.
- This is a browser smoke test, not a cross-browser/device compatibility or performance certification. Audio quality has not been subjectively evaluated.
- No publication, GitHub repository creation or jam submission was performed.

## Floor holes and Input System update — 2026-11-06

- The earlier route timing and build size above describe the initial version, before holes and the Input System migration.
- New Input System is the sole active input backend, including the Canvas UI module.
- Release WebGL build passed (10,412,451 bytes reported by Unity).
- Automated Unity checks passed: linked hole prefab; resized/rotated openings; swept crossings and near misses; fast bolt falling without impact echoes; bolt pool reuse; walls hit before holes; creature detours; targets inside holes; thin holes between navigation nodes; blocked passages; and a connected route to the exit.
- Browser smoke test verified Start, the black opening with its illuminated striped edge, player death on crossing, the English fall result screen, Try Again, pause and Resume. No warning/error console entries were captured.
- Bolt falling and creature avoidance were checked by automated simulation; this does not establish final game balance or audio quality.
- Edit hole transforms before Play: the creature navigation grid is built at scene startup.
- Screenshot: Builds/Holes-preview.jpg. Detailed checks: Builds/hole-checks.txt.

## Silent creature and player scent — 2026-11-06

- Removed creature movement pulses and audio. Sound-mode creature visibility now uses only bolt echoes, not proximity or player footstep echoes.
- Added inspector Smell Radius (4 world units initially, 0 disables it), selected gizmo, and smell-driven pursuit through walls using existing safe navigation.
- Added an authored creature collider on layer 10: direct bolt hits bounce and reveal without damage.
- Automated Unity checks passed for smell range, detection through a divider, disabled smell, target updates, silent movement, direct bolt collisions and separation of bolt/footstep creature reveals. All existing hole checks also passed.
- Shader compilation is checked by the WebGL build. This update was not visually replayed in the browser.
- Updated release WebGL build completed successfully; playable files and zip refreshed.

## Level generator and selector — 2026-11-07

- Added an Editor-only generator with unique scene copies, randomized six-room connections, bounded obstacle/hole placement, swept navigation connectivity, route distance and separated safe spawns.
- Added an authored Canvas level selector scene and preserved the original scene byte-for-byte (SHA256 67cc0f2be620c3d662378ff8dc79501eaab677bc334972d9fa7742160abec9c6 at implementation).
- Static checks passed for selector YAML parsing, unique file IDs, local references, parent/child hierarchy and button component references.
- Unity compilation, generated-layout execution and Play Mode flow have NOT been run, following the request not to recompile. The existing WebGL archive does not contain these changes.
- First Unity checks: generate several seeds; repeat a seed with identical settings; verify distinct output files, original unchanged, player-to-exit reachability, correct level selection, retry on the same scene and Home returning to the selector.

## Player scent, light cycle and tester feedback — 2026-11-10

- Updated ten playable scenes plus LevelSelect with 64 authored player scent marks each, linked PlayerScentTrail component, timer and version notice text.
- Static YAML checks passed for unique IDs, local references, parent-child links, mark counts, material and component references in all 11 scenes.
- Added movement-spaced blue scent marks and local freshness-based creature investigation; removed unseen-player position updates during chase memory.
- Added depletion-only battery recharge, ignition lock while charging, minimum short-flash consumption, sense-dependent player colors, numeric version PlayerPrefs notice, and paused-time-excluding level timer.
- No Unity compilation, Play Mode test or WebGL build was performed. Runtime checks still required: five short flashes exhaust a full battery; partial charge remains usable while off; empty battery cannot ignite until full; stationary player adds no marks; nearby fresh marks guide the creature without revealing distant trail points; same/older version does not notify on a new run; pauses/fall animation do not increase the result timer.
