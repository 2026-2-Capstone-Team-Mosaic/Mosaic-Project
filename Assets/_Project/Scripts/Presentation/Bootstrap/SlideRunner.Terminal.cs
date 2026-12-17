#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    public sealed partial class SlideRunner
    {
        // The camera director runs in the deck. Only camera and selection values
        // cross in this direction. No script in the deck can move items or robots.
        [DllImport("__Internal")] private static extern float MosaicTourValue(int field);
        private TerminalScenario _terminal;
        private Camera _camera;
        private TourFrame _tour;
        private string _originalStyle;

        [Serializable] private sealed class Palette
        {
            public ItemVisualStyle.TypeColor[] typeColors;
        }

        private void StartTerminal(GameSession session)
        {
            _grid.enabled = true;
            _camera = Camera.main;
            _camera.orthographic = true;
            if (_grid.ItemStyle != null)
            {
                _originalStyle = JsonUtility.ToJson(_grid.ItemStyle);
                Color[] colors = {
                    new Color32(68, 128, 255, 255), new Color32(255, 148, 30, 255),
                    new Color32(26, 204, 116, 255), new Color32(174, 91, 245, 255),
                    new Color32(245, 62, 65, 255), new Color32(255, 212, 33, 255),
                    new Color32(34, 221, 239, 255)
                };
                var palette = new Palette { typeColors = new ItemVisualStyle.TypeColor[colors.Length] };
                for (int i = 0; i < colors.Length; i++)
                    palette.typeColors[i] = new ItemVisualStyle.TypeColor { Type = (ItemType)i, Color = colors[i] };
                // Runtime only. Restore the scene palette on leaving this presentation map.
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(palette), _grid.ItemStyle);
            }
            _terminal = new TerminalScenario(session);
            _tour = new TourFrame {
                revision = _revision, pins = new Pin[_terminal.Stores.Count],
                robots = new Carrier[session.Simulation.Robots.Count]
            };
        }

        private void StopTerminal()
        {
            if (_originalStyle != null && _grid.ItemStyle != null)
                JsonUtility.FromJsonOverwrite(_originalStyle, _grid.ItemStyle);
            _originalStyle = null;
            _terminal = null;
            _tour = null;
            _grid.enabled = false;
        }

        [Serializable] private struct Pin
        {
            public float x, y, u, v;
            public int count;
            public string kind;
        }

        [Serializable] private struct Carrier
        {
            public int number, target, remaining, cargo, item;
            public float x, y;
            public string state, dock;
        }

        [Serializable] private sealed class TourFrame
        {
            public int revision, shipped, focus, capacity;
            public float now, elapsed;
            public Pin[] pins;
            public Carrier[] robots;
            public Box[] boxes;
        }

        private void PublishTerminal()
        {
            var map = _terminal;
            var frame = _tour;
            var fleet = map.Session.Simulation.Robots;
            var x = Mathf.Clamp(MosaicTourValue(0), 0, TerminalScenario.Width);
            var y = Mathf.Clamp(MosaicTourValue(1), 0, TerminalScenario.Height);
            var size = Mathf.Clamp(MosaicTourValue(2), 3, 25);
            _camera.transform.rotation = Quaternion.Euler(Mathf.Clamp(MosaicTourValue(3), 36, 80),
                Mathf.Clamp(MosaicTourValue(4), -32, 32), 0);
            _camera.orthographicSize = size * _grid.CellSize;
            var center = _grid.ToWorld(new GridPos(0, 0)) + new Vector3(x, .4f, y) * _grid.CellSize;
            _camera.transform.position = center - _camera.transform.forward * 65 * _grid.CellSize;
            frame.now = map.Session.Simulation.Now;
            frame.elapsed = map.Elapsed;
            frame.shipped = map.Shipped;
            int selected = (int)MosaicTourValue(5);
            frame.focus = selected >= 0 && selected < map.Stores.Count ? selected : -1;
            for (int i = 0; i < map.Stores.Count; i++)
            {
                var store = map.Stores[i];
                var point = _camera.WorldToViewportPoint(_grid.AreaCenter(store.Position, store.Size, .6f * _grid.CellSize));
                frame.pins[i] = new Pin {
                    x = store.Position.X + .5f * (store.Size.X - 1), y = store.Position.Y,
                    u = point.x, v = 1 - point.y, kind = store.Container.TypeKey, count = store.Container.Count
                };
            }
            int follow = (int)MosaicTourValue(6);
            var tracked = follow > 0 && follow <= fleet.Count ? fleet[follow - 1] : null;
            if (_grid.Context.Selection.Robot != tracked) _grid.Context.Selection.SelectRobot(tracked);
            for (int i = 0; i < fleet.Count; i++)
            {
                var robot = fleet[i];
                frame.robots[i] = new Carrier {
                    number = robot.Number, state = robot.State.ToString(), remaining = robot.Remaining,
                    target = robot.Target is StorageFacility storage ? map.Stores.IndexOf(storage) : -1,
                    cargo = robot.Cargo?.Number ?? -1, item = robot.Cargo?.Id ?? -1,
                    dock = robot.Outbound?.OutboundId ?? "",
                    x = Mathf.Lerp(robot.Position.X, robot.Next.X, robot.StepProgress),
                    y = Mathf.Lerp(robot.Position.Y, robot.Next.Y, robot.StepProgress)
                };
            }
            frame.boxes = Array.Empty<Box>();
            if (frame.focus >= 0)
            {
                var container = map.Stores[frame.focus].Container;
                frame.capacity = container.Capacity;
                var slots = container.GetDisplayOrder();
                frame.boxes = new Box[container.Count];
                int n = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] == null) continue;
                    var item = slots[i];
                    var box = new Box { id = item.Id, k = item.Number, deadline = item.Deadline, slot = i };
                    if (container is BasicContainer shelf)
                    {
                        var p = shelf.Playback;
                        var pose = ArrayMotion.Pose(i, p.Arrival(i), p.Current, p.Progress);
                        box.x = pose.X; box.y = pose.Y; box.alpha = pose.Alpha; box.layer = pose.Layer;
                    }
                    frame.boxes[n++] = box;
                }
            }
            MosaicSlideState(JsonUtility.ToJson(frame));
        }
    }
}
#endif
