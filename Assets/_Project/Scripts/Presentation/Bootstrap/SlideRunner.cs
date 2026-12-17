#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Linq;
using System.Runtime.InteropServices;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    // The same MainScene can still be opened as an ordinary game without the deck.
    public sealed partial class SlideRunner : MonoBehaviour
    {
        [DllImport("__Internal")] internal static extern int MosaicSlideMode();
        [DllImport("__Internal")] private static extern string MosaicSlideCommand();
        [DllImport("__Internal")] private static extern void MosaicSlideState(string json);

        private GameDatabase _database;
        private GridView _grid;
        private SlideScenario _line;
        private int _revision = -1;
        private bool _playing;
        private float _accumulator;

        internal void Initialize(GameDatabase database, GridView grid)
        {
            _database = database;
            _grid = grid;
            WebGLInput.captureAllKeyboardInput = false;
        }

        private void Start()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.renderMode != RenderMode.WorldSpace) canvas.enabled = false;
            foreach (var controller in FindObjectsByType<TopDownCameraController>(FindObjectsSortMode.None))
                controller.enabled = false;
            // Only the facility views render. Robot and path warnings belong to order play.
            _grid.enabled = false;
        }

        private void Configure(string command)
        {
            var parts = command.Split('|');
            if (parts.Length != 5 || !int.TryParse(parts[0], out int version)
                || !int.TryParse(parts[1], out int slide) || !int.TryParse(parts[3], out int divisor)) return;
            _playing = parts[2] == "1" && slide >= 2 && slide <= 6;
            if (slide == 12) _playing = parts[2] == "1";
            else if (slide < 2 || slide > 6) return;
            if (version != _revision)
            {
                _revision = version;
                _accumulator = 0;
                var previous = _terminal?.Session ?? _line?.Session;
                if (previous != null)
                {
                    // Belt items are pooled outside the facility hierarchy. Return them
                    // before dropping the old grid, even during a mid-transit slide change.
                    foreach (var facility in previous.Grid.Facilities)
                    {
                        var view = _grid.GetView(facility);
                        if (view == null) continue;
                        view.enabled = false;
                        view.OnUnbind();
                    }
                    _grid.Unbind();
                    StopTerminal();
                    _line = null;
                }
                var session = new GameSession(new GameSessionSetup
                {
                    IsPlayground = true,
                    Catalog = _database.Facilities.Where(f => f != null).Select(f => f.Spec).ToList(),
                    Days = new ScriptedDayProvider(Array.Empty<DaySettings>()),
                    Map = slide == 12
                        ? new MapLayout { Width = TerminalScenario.Width, Height = TerminalScenario.Height }
                        : new MapLayout { Width = 24, Height = 21 }
                });
                _grid.Bind(new ViewContext(session, _database, _grid, null, new SelectionModel()));
                if (slide == 12)
                {
                    StartTerminal(session);
                    return;
                }
                _line = new SlideScenario(session, slide, parts[4]);
                var camera = Camera.main;
                camera.orthographic = true;
                camera.transform.rotation = Quaternion.Euler(slide == 4 ? 57 : 49, slide == 3 ? 7 : 19, 0);
                var focus = _grid.ToWorld(new GridPos(slide == 6 ? 10 : 11, 10), .46f * _grid.CellSize);
                camera.transform.position = focus - camera.transform.forward * 20 * _grid.CellSize;
                camera.orthographicSize = (slide == 3 ? 4.2f : slide == 4 ? 3.9f : 3.2f) * _grid.CellSize;
            }
            if (_line != null) _line.Divisor = Mathf.Clamp(divisor, 1, 3);
        }

        private void Update()
        {
            string command = MosaicSlideCommand();
            if (!string.IsNullOrEmpty(command)) Configure(command);
            if (!_playing && string.IsNullOrEmpty(command)) return;
            if (_terminal != null)
            {
                if (_playing) _accumulator += Mathf.Min(.1f, Time.unscaledDeltaTime);
                while (_accumulator >= TerminalScenario.Tick)
                {
                    _terminal.Step();
                    _accumulator -= TerminalScenario.Tick;
                }
                PublishTerminal();
                return;
            }
            if (_line == null) return;
            const float dt = 1f / 60;
            if (_playing) _accumulator += Mathf.Min(.1f, Time.unscaledDeltaTime);
            while (_accumulator >= dt) { _line.Step(dt); _accumulator -= dt; }
            MosaicSlideState(JsonUtility.ToJson(Snapshot()));
        }

        [Serializable] private struct Box
        {
            public int id, k, layer, slot;
            public float deadline, x, y, alpha;
            public bool active;
        }

        [Serializable] private sealed class Frame
        {
            public int revision, divisor, k = -1, output = -1, total;
            public float now, progress = -1;
            public Box[] first, second;
            public bool complete;
            public string motion;
        }

        private Box[] Read(int row)
        {
            var store = _line.Stores[row];
            var order = store.GetDisplayOrder();
            var boxes = new Box[store.Count];
            var playback = _line.Shelf?.Playback;
            for (int i = 0; i < boxes.Length; i++)
            {
                var item = order[i];
                boxes[i] = new Box { id = item.Id, k = item.Number, deadline = item.Deadline };
                if (playback == null) continue;
                var pose = ArrayMotion.Pose(i, playback.Arrival(i), playback.Current, playback.Progress);
                boxes[i].x = pose.X;
                boxes[i].y = pose.Y;
                boxes[i].alpha = pose.Alpha;
                boxes[i].active = pose.Active;
                boxes[i].layer = pose.Layer;
            }
            return boxes;
        }

        private Frame Snapshot()
        {
            var frame = new Frame { revision = _revision, now = _line.Now };
            if (_line.Stores.Count > 0) frame.first = Read(0);
            if (_line.Stores.Count > 1) frame.second = Read(1);
            var playback = _line.Shelf?.Playback;
            if (playback != null)
            {
                frame.complete = playback.Complete;
                frame.motion = playback.Current?.Kind.ToString() ?? "";
            }
            var hash = _line.Hash;
            if (hash != null)
            {
                frame.divisor = hash.Divisor;
                frame.total = hash.Total;
                if (hash.Transits.Count > 0)
                {
                    var transit = hash.Transits[0];
                    frame.k = transit.Item.Number;
                    frame.output = hash.OutputIndex(frame.k);
                    frame.progress = transit.Progress;
                }
                else if (hash.Recent.Count > 0)
                {
                    frame.k = hash.Recent[0].Number;
                    frame.output = hash.Recent[0].Output;
                }
            }
            return frame;
        }
    }
}
#endif
