using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    [DisallowMultipleComponent]
    public sealed class WarehouseEnvironmentView : MonoBehaviour
    {
        [SerializeField] private GameObject floorTile, dockFloor, safetyFloor;
        [SerializeField] private GameObject wall, windowWall, lowWall, railing, shutter, pillar;
        [SerializeField] private TopDownCameraController cameraController;
        [SerializeField] private GameObject originalFloor;

        private readonly Dictionary<(GridPos, int), GameObject> _pieces = new();
        private readonly HashSet<(GridPos, int)> _stale = new();
        private GridView _view;
        private GameSession _session;
        private Transform _root;
        private bool _dirty;
        private Vector3 _forward;
        private const int Floor = 4, Corner = 5;

        internal void Bind(GridView view)
        {
            _view = view;
            _session = view.Context.Session;
            _root = new GameObject("Warehouse Environment").transform;
            _root.SetParent(transform, false);
            originalFloor.SetActive(false);
            _session.Expansion.Changed += Refresh;
            _session.Events.FacilityPlaced += OnFacility;
            _session.Events.FacilityRemoved += OnRemoved;
            _session.Events.FacilityChanged += OnFacility;
            _session.Events.DayStarted += OnDayStarted;
            _dirty = true;
        }

        internal void Unbind()
        {
            if (_session == null) return;

            _session.Expansion.Changed -= Refresh;
            _session.Events.FacilityPlaced -= OnFacility;
            _session.Events.FacilityRemoved -= OnRemoved;
            _session.Events.FacilityChanged -= OnFacility;
            _session.Events.DayStarted -= OnDayStarted;

            ClearPreview();

            _session = null;
            _dockCells.Clear();
            _closedDockCells.Clear();
            _pieces.Clear();

            if (_root)
            {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }

            if (originalFloor) originalFloor.SetActive(true);
        }

        private void OnRemoved(Facility f, float refund) => OnFacility(f);
        // 출고구가 열리는 날(OpenDay)이 되면 셔터를 올린다.
        private void OnDayStarted(int day) => _dirty = true;
        private void OnFacility(Facility f)
        {
            if (f is InboundFacility || f is OutboundFacility) _dirty = true;
        }

        private void LateUpdate()
        {
            if (_session == null) return;
            var forward = cameraController.MapForward;
            if (_dirty || forward != _forward) Refresh();
        }

        private bool Owned(GridPos p) => _session.Grid.IsOwned(p) ||
            (_preview.HasValue && p.X >= _from.X && p.X < _to.X && p.Y >= _from.Y && p.Y < _to.Y);
        private readonly Dictionary<GridPos, Direction> _dockCells = new();
        // 닫힌 출고구(아직 OpenDay 전) 칸. 셔터를 내린 채로 둔다.
        private readonly HashSet<GridPos> _closedDockCells = new();
        private readonly List<Facility> _previewDocks = new();

        private void UpdateDocks()
        {
            _dockCells.Clear();
            _closedDockCells.Clear();

            foreach (var dock in _session.Grid.Facilities)
            {
                if (dock is not InboundFacility &&
                    dock is not OutboundFacility) continue;

                var pos = _preview.HasValue
                    ? _session.Expansion.DockDestination(dock, _preview.Value)
                    : dock.Position;

                var side = dock is InboundFacility
                    ? Direction.Left
                    : Direction.Right;

                var size = dock.Size;

                bool closed = dock is OutboundFacility o && !o.IsOpen;
                for (int y = 0; y < size.Y; y++)
                for (int x = 0; x < size.X; x++)
                {
                    _dockCells[pos + new GridPos(x, y)] = side;
                    if (closed) _closedDockCells.Add(pos + new GridPos(x, y));
                }

                if (pos == dock.Position) continue;

                var view = _view.GetView(dock);
                if (!view) continue;

                _previewDocks.Add(dock);
                view.transform.position = _view.AreaCenter(pos, dock.Size);
            }
        }

        private bool Near(Direction side) => Vector3.Dot(_forward, GridView.ToVector(side)) < -0.001f;

        // Reconcile only on layout changes. Unchanged FBX instances keep their transforms and materials.
        private void Refresh()
        {
            ClearPreview();
            _dirty = false;
            Reconcile();
        }

        private void Reconcile()
        {
            _forward = cameraController.MapForward;
            UpdateDocks();
            _stale.UnionWith(_pieces.Keys);
            var min = new GridPos(0, 0);
            var max = new GridPos(_session.Grid.Width, _session.Grid.Height);
            for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++)
            {
                var p = new GridPos(x, y);
                PlaceCorner(p);
                if (!Owned(p)) continue;
                bool boundary = false;
                foreach (var side in DirectionExtensions.All)
                {
                    if (Owned(p + side.ToOffset())) continue;
                    boundary = true;
                    PlaceEdge(p, side);
                }
                var tile = _dockCells.ContainsKey(p) ? dockFloor : boundary ? safetyFloor : floorTile;
                Put(p, Floor, tile, _view.ToWorld(p), 0);
            }
            foreach (var key in _stale)
            {
                var old = _pieces[key];
                old.SetActive(false);
                if (_preview.HasValue)
                {
                    _hidden.Add(old);
                    if (key.Item2 != Floor)
                    {
                        var faded = Instantiate(old, _root);
                        faded.SetActive(true);
                        Tint(faded, 0.10f);
                    }
                    continue;
                }
                Destroy(old);
                _pieces.Remove(key);
            }
            _stale.Clear();
        }

        private void PlaceEdge(GridPos p, Direction side)
        {
            var normal = GridView.ToVector(side);
            var center = _view.EdgePoint(p, side) + normal * (0.082f * _view.CellSize);
            bool alongX = side == Direction.Up || side == Direction.Down;
            int index = alongX ? p.X : p.Y;
            GameObject asset;
            if (_dockCells.TryGetValue(p, out var dockSide) && dockSide == side)
            {
                // Leave the foreground bay open. Center one shutter on the far bay.
                if (Near(side)) return;
                var door = Put(p, (int)side, shutter, center, 180f + 90f * (int)side);
                SetShutter(door, open: !_closedDockCells.Contains(p));
                return;
            }
            else if (Near(side)) asset = index % 4 == 1 ? railing : lowWall;
            else asset = index % 4 == 1 || index % 4 == 2 ? windowWall : wall;
            Put(p, (int)side, asset, center, 180f + 90f * (int)side);
        }

        // 셔터 모델은 가로판(Shutter, Shutter.001 … Shutter.012)이 아래부터 쌓여 있다.
        // 열린 입출고구는 위쪽 판만 남겨 말려 올라간 모습, 닫힌 출고구는 전부 내린 모습.
        private const int RolledSlats = 2;
        private static void SetShutter(GameObject door, bool open)
        {
            if (!door) return;
            int total = 0;
            foreach (Transform child in door.transform)
                if (child.name.StartsWith("Shutter")) total++;
            foreach (Transform child in door.transform)
            {
                if (!child.name.StartsWith("Shutter")) continue;
                int dot = child.name.IndexOf('.');
                int index = dot < 0 ? 0 : int.Parse(child.name.Substring(dot + 1));
                bool show = !open || index >= total - RolledSlats;
                if (child.gameObject.activeSelf != show) child.gameObject.SetActive(show);
            }
        }

        private void PlaceCorner(GridPos p)
        {
            bool ne = Owned(p), nw = Owned(p + new GridPos(-1, 0));
            bool se = Owned(p + new GridPos(0, -1)), sw = Owned(p + new GridPos(-1, -1));
            int count = (ne ? 1 : 0) + (nw ? 1 : 0) + (se ? 1 : 0) + (sw ? 1 : 0);
            if (count != 1 && count != 3) return;
            // Place the post outside the playable surface, including at re-entrant corners.
            int dx = (ne ? 1 : 0) + (se ? 1 : 0) > (nw ? 1 : 0) + (sw ? 1 : 0) ? -1 : 1;
            int dz = (ne ? 1 : 0) + (nw ? 1 : 0) > (se ? 1 : 0) + (sw ? 1 : 0) ? -1 : 1;
            var point = _view.ToWorld(p) + new Vector3(dx * 0.18f - 0.5f, 0, dz * 0.18f - 0.5f) * _view.CellSize;
            bool near = Near(dx > 0 ? Direction.Right : Direction.Left) || Near(dz > 0 ? Direction.Up : Direction.Down);
            Put(p, Corner, pillar, point, 0, near ? 0.46f : 1f);
        }

        private GameObject Put(GridPos cell, int slot, GameObject asset, Vector3 point, float angle, float height = 1f)
        {
            // The source shutter spans two tiles. Each station has a one-tile frontage.
            var scale = new Vector3(asset == shutter ? 0.5f : 1f, height, 1f) * _view.CellSize;
            var key = (cell, slot);
            _stale.Remove(key);
            if (_preview.HasValue)
            {
                if (_pieces.TryGetValue(key, out var current))
                {
                    if (current.name == asset.name) return current;
                    current.SetActive(false);
                    _hidden.Add(current);
                }
                var preview = Instantiate(asset, _root);
                preview.transform.SetPositionAndRotation(point, Quaternion.Euler(0, angle, 0));
                preview.transform.localScale = scale;
                Tint(preview, slot == Floor ? 0.40f : 0.60f);
                return preview;
            }
            if (_pieces.TryGetValue(key, out var obj) && obj.name != asset.name)
            {
                obj.SetActive(false);
                Destroy(obj);
                obj = null;
            }
            if (!obj)
            {
                obj = Instantiate(asset, _root);
                obj.name = asset.name;
                _pieces[key] = obj;
            }
            obj.transform.SetPositionAndRotation(point, Quaternion.Euler(0, angle, 0));
            obj.transform.localScale = scale;
            return obj;
        }

        private GridPos? _preview;
        internal GridPos? Hovered => _preview;
        private GridPos _from, _to;
        private Material _ghost;
        private readonly List<GameObject> _hidden = new();
        private readonly List<GameObject> _temporary = new();

        internal void Preview(GridPos? region, Material material)
        {
            if (_preview == region) return;
            ClearPreview();
            if (!region.HasValue || !_session.Expansion.CanUnlock(region.Value)) return;
            _preview = region;
            _ghost = material;
            _from = _session.Expansion.Origin(region.Value);
            _to = _from + _session.Expansion.Size(region.Value);
            Reconcile();
        }

        private void ClearPreview()
        {
            foreach (var dock in _previewDocks)
            {
                var view = _view.GetView(dock);
                if (view) view.transform.position = _view.AreaCenter(dock.Position, dock.Size);
            }
            _previewDocks.Clear();
            foreach (var obj in _temporary)
            {
                obj.SetActive(false);
                Destroy(obj);
            }
            foreach (var obj in _hidden) obj.SetActive(true);
            _temporary.Clear();
            _hidden.Clear();
            _preview = null;
        }

        private void Tint(GameObject obj, float alpha)
        {
            _temporary.Add(obj);
            foreach (var renderer in obj.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = _ghost;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                RendererTint.SetColor(renderer, new Color(0.22f, 1f, 0.68f, alpha));
            }
        }
    }
}
