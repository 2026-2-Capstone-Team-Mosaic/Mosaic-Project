# MOSAIC presentation

The temporary branch `presentation/rail-ui` builds MainScene with a presentation bridge. Its workflow uploads `presentation-webgl` to GitHub Actions and has no deployment job. A change confined to `Presentation/` can reuse that artifact.

From the project root, use Python 3 with FontTools, Node.js 18+ and the GitHub CLI.

```sh
python3 Presentation/build.py Builds/Preview.html
gh run list --branch presentation/rail-ui --workflow presentation.yml
gh run download RUN_ID -n presentation-webgl -D Builds/PresentationPlayer
python3 Presentation/build.py Builds/MOSAIC.html --build Builds/PresentationPlayer/Build
```

Open the generated HTML in Chrome. The WebGL version embeds the Unity player and works offline. The smaller preview only runs the UI. To run the browser checks with Chrome and playwright-core installed, run `node Presentation/verify.cjs Builds/MOSAIC.html` from a scratch directory with the paths adjusted. It writes screenshots in the current directory.

Use the footer arrows, arrow keys, Page Up / Page Down or swipe to change slides. Slide 2 links to five sections. Slides 12–14 are separate steps. Slide 12 stays on an unconfigured array. Click **정렬 크래프팅** or advance to slide 13 to start the automated workshop. Click the empty shelf for hands-on crafting. The workshop waits after saving the comparisons. Slide 14 runs the saved recipe and holds the result. Opening slide 14 directly uses the selection sort example. The workshop is bundled from the game's ArrayCraft modules.

Slides 3–7 introduce the product rules and the seven-day progression. Slide 15 replays all five sorting presets in parallel. The embedded `sorts.json` contains steps from `ArraySortProgram.Run` and positions sampled from `ArrayMotion.Pose` for the same six colors in every warehouse (green, purple, yellow, blue, orange, red). Playback uses a shared clock. Animation durations illustrate operations and do not measure computational speed.

## Adding a scenario

- The cover and recap are UI previews. Slides 8–12, 14 and 21 share one WebGL player. The two tracks on slide 9 share an input schedule.
- `Assets/_Project/Scripts/Presentation/Bootstrap/SlideScenario.cs` sets the layout and injects boxes. A timed pickup moves the first eligible item onto a separate belt. Slides 8–12 and 14 use no orders or robot pickups. Each line uses the game's actual simulation, containers and playback.
- `SlideRunner.cs` publishes storage order, deadlines, hash transit and array poses. The regular menu still starts if the page does not register the slide bridge.
- `live.js` sends a command containing the revision, slide number, play flag, divisor and recipe. It ignores obsolete snapshots. Each live section has a `data-unity` attribute that maps the presentation page to the corresponding Unity scenario.
- `talk.html` contains slide copy. `panels.js` renders the Korean inspectors from Unity state. `lesson.js` controls the workshop demonstration. `model.json` contains sample operations for the preview and recap only.

## Logistics center overview

Open the HTML with `#21` for the logistics center. Slide 22 illustrates the proposed search with hypothetical scores of 92, 78 and 62 out of 100. The proposal would use SessionSnapshot and DaySettings to vary schedules on a fixed layout, GameSession and Simulation to run separate scenarios, and DayStats and IDayProvider to select the next day. The scoring method and simulation speed still require testing. Slide 23 describes the planned experiment. End jumps to the closing slide on page 24. Use the presentation player from commit `e67345a` or newer. The smaller HTML preview without a player has no logistics simulation.

`TerminalScenario.cs` runs the 64 × 36 map. The four inlets and ten docks generate traffic while twelve robots use the game dispatcher. The first 31 simulated seconds populate the map before the camera opens. The seven product types and adjusted timings apply only to this scenario.

Slide 21 keeps the entire map in view. Click a warehouse to inspect its live inventory and click again or use the close button to dismiss it. Run `node Presentation/verify-terminal.cjs Builds/MOSAIC.html` with paths adjusted for the scratch directory to check the fixed camera, shipments and manual inspection.
