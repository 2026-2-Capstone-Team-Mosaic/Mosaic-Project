using Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    internal sealed class PathfindingMinimapView
    {
        public static readonly Color32 Robot = new(255, 208, 44, 255);
        public static readonly Color32 Goal = new(241, 71, 80, 255);
        public static readonly Color32 Visited = new(96, 155, 245, 255);
        public static readonly Color32 Pending = new(251, 151, 54, 255);
        public static readonly Color32 Path = new(87, 242, 186, 255);
        private static readonly Color32 Line = new(22, 26, 35, 255);
        private int _tile = 12;
        private float _scale;
        private readonly RawImage _image;
        private readonly GameSession _session;
        private Texture2D _texture;
        private Color32[] _base, _pixels;
        private GridPos _min, _lastRobot;
        private int _width, _height, _revision = -1, _lastCount, _lastRemaining;
        private PathSearchTrace _lastTrace;
        private GridPos? _lastGoal;

        public PathfindingMinimapView(RawImage image, GameSession session)
        {
            _image = image;
            _session = session;
        }

        private static Color32 Floor(GridMap grid, GridPos cell)
        {
            if (!grid.IsOwned(cell)) return new Color32(33, 38, 48, 255);
            if (grid.IsFree(cell)) return new Color32(140, 151, 170, 255);
            return grid.Get(cell) switch
            {
                StorageFacility => new Color32(49, 57, 72, 255),
                BeltFacility => new Color32(68, 76, 90, 255),
                InboundFacility or OutboundFacility => new Color32(88, 81, 76, 255),
                _ => new Color32(43, 47, 56, 255)
            };
        }

        private void Rebuild(GridMap grid)
        {
            _revision = grid.Revision;
            var lo = _session.Expansion.Min;
            var hi = _session.Expansion.MaxExclusive;
            _min = new GridPos(Mathf.Max(0, lo.X - 1), Mathf.Max(0, lo.Y - 1));
            _width = Mathf.Min(grid.Width, hi.X + 1) - _min.X;
            _height = Mathf.Min(grid.Height, hi.Y + 1) - _min.Y;
            var area = ((RectTransform)_image.transform.parent).rect;
            _scale = _image.rectTransform.lossyScale.x;
            float cellPixels = Mathf.Min(area.width / _width, area.height / _height) * _scale;
            // 실제 화면 픽셀에 맞춰 한 칸의 폭을 정수로 맞춰 Point 샘플링 시 선 누락 방지.
            _tile = Mathf.Clamp(Mathf.FloorToInt(cellPixels), 4, 24);
            _image.rectTransform.sizeDelta = new Vector2(_width, _height) *
                (cellPixels < 4 || cellPixels > 24 ? cellPixels : _tile) / _scale;
            if (!_texture || _texture.width != _width * _tile || _texture.height != _height * _tile)
            {
                Dispose();
                _texture = new Texture2D(_width * _tile, _height * _tile, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
                _image.texture = _texture;
                _pixels = new Color32[_texture.width * _texture.height];
                _base = new Color32[_pixels.Length];
            }
            System.Array.Fill(_base, Line);
            for (int y = 0; y < _height; y++)
            for (int x = 0; x < _width; x++)
            {
                var cell = _min + new GridPos(x, y);
                Paint(_base, cell, Floor(grid, cell));
            }
        }

        private void Paint(Color32[] buffer, GridPos cell, Color32 color, int inset = 0)
        {
            int x = cell.X - _min.X, y = cell.Y - _min.Y;
            if (x < 0 || y < 0 || x >= _width || y >= _height) return;
            inset = Mathf.Min((_tile - 2) / 2, Mathf.RoundToInt(inset * _tile / 12f));
            int stride = _width * _tile;
            int start = (x + y * stride) * _tile;
            for (int row = inset; row < _tile - 1 - inset; row++)
                System.Array.Fill(buffer, color, start + row * stride + inset, _tile - 1 - inset * 2);
        }

        public void Draw(GridPos robot, GridPos? goal, PathSearchTrace trace, int completed, int remaining)
        {
            bool changed = _revision != _session.Grid.Revision ||
                !Mathf.Approximately(_scale, _image.rectTransform.lossyScale.x);
            if (changed) Rebuild(_session.Grid);
            if (!changed && robot == _lastRobot && goal == _lastGoal && trace == _lastTrace &&
                completed == _lastCount && remaining == _lastRemaining) return;
            _lastRobot = robot;
            _lastGoal = goal;
            _lastTrace = trace;
            _lastCount = completed;
            _lastRemaining = remaining;
            System.Array.Copy(_base, _pixels, _base.Length);
            if (trace != null)
            {
                var cells = trace.Cells;
                for (int i = 0; i < cells.Count && cells[i].ParentIndex < completed; i++)
                    Paint(_pixels, cells[i].Position, i < completed ? Visited : Pending);
                if (completed < cells.Count)
                    Paint(_pixels, cells[completed].Position, new Color32(255, 206, 138, 255));
                else
                    for (int i = 0; i < trace.Steps.Count; i++)
                        Paint(_pixels, trace.Steps[i], i < trace.Steps.Count - remaining
                            ? new Color32(47, 161, 148, 255) : Path);
                Paint(_pixels, trace.Start, Color.white, 4);
            }
            if (goal.HasValue)
            {
                Paint(_pixels, goal.Value, Goal);
                Paint(_pixels, goal.Value, Color.white, 3);
            }
            Paint(_pixels, robot, Robot, goal == robot ? 2 : 0);
            Paint(_pixels, robot, Line, 3);
            _texture.SetPixels32(_pixels);
            _texture.Apply(false, false);
        }

        public void Dispose()
        {
            if (_texture) Object.Destroy(_texture);
        }
    }
}
