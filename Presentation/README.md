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

Use the number keys or arrow keys to change slides. Space pauses, R restarts, N opens the speaker notes and F toggles fullscreen. Slide 6 demonstrates the workshop automatically. Click the empty shelf to take control. The workshop is bundled from the game's ArrayCraft modules.

## Adding a scenario

- The cover and recap are UI previews. Slides 2–6 share one WebGL player. The two tracks on slide 3 share an input schedule.
- `Assets/_Project/Scripts/Presentation/Bootstrap/SlideScenario.cs` sets the layout and injects boxes. A timed pickup moves the first eligible item onto a separate belt. There are no orders or robot pickups in this demo. Each line uses the game's actual simulation, containers and playback.
- `SlideRunner.cs` publishes storage order, deadlines, hash transit and array poses. The regular menu still starts if the page does not register the slide bridge.
- `live.js` sends a command containing the revision, slide number, play flag, divisor and recipe. It ignores obsolete snapshots. Keep the page IDs in sync with `engine.js` and the Unity scenario.
- `talk.html` contains slide copy. `panels.js` renders the Korean inspectors from Unity state. `lesson.js` controls the workshop demonstration. `model.json` contains sample operations for the preview and recap only.
