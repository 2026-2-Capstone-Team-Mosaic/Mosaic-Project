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
            _session.Events.FacilityPlaced += OnFacility;
            _session.Events.FacilityRemoved += OnRemoved;
            _session.Events.FacilityChanged += OnFacility;
            _dirty = true;
        }

        internal void Unbind()
        {
            if (_session == null) return;
            _session.Events.FacilityPlaced -= OnFacility;
            _session.Events.FacilityRemoved -= OnRemoved;
            _session.Events.FacilityChanged -= OnFacility;
            _session = null;
            _dockCells.Clear();
            _pieces.Clear();
            if (_root)
            {
                _root.gameObject.SetActive(false);
                Destroy(_root.gameObject);
            }
            if (originalFloor) originalFloor.SetActive(true);
        }

        private void OnRemoved(Facility f, float refund) => OnFacility(f);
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

        private readonly Dictionary<GridPos, Direction> _dockCells = new();

        private void UpdateDocks()
        {
            _dockCells.Clear();
            foreach (var dock in _session.Grid.Facilities)
            {
                if (dock is not InboundFacility && dock is not OutboundFacility) continue;
                var side = dock is InboundFacility ? Direction.Left : Direction.Right;
                var size = dock.Size;
                for (int y = 0; y < size.Y; y++)
                for (int x = 0; x < size.X; x++)
                    _dockCells[dock.Position + new GridPos(x, y)] = side;
            }
        }

        private bool Near(Direction side) => Vector3.Dot(_forward, GridView.ToVector(side)) < -0.001f;

        // Reconcile only on layout changes. Unchanged FBX instances keep their transforms and materials.
        private void Refresh()
        {
            _dirty = false;

            _forward = cameraController.MapForward;
            UpdateDocks();
            _stale.UnionWith(_pieces.Keys);
            for (int y = 0; y <= _session.Grid.Height; y++)
            for (int x = 0; x <= _session.Grid.Width; x++)
            {
                var p = new GridPos(x, y);
                PlaceCorner(p);
                if (!_session.Grid.IsInside(p)) continue;
                bool boundary = false;
                foreach (var side in DirectionExtensions.All)
                {
                    if (_session.Grid.IsInside(p + side.ToOffset())) continue;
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
                asset = shutter;
            }
            else if (Near(side)) asset = index % 4 == 1 ? railing : lowWall;
            else asset = index % 4 == 1 || index % 4 == 2 ? windowWall : wall;
            Put(p, (int)side, asset, center, 180f + 90f * (int)side);
        }

        private void PlaceCorner(GridPos p)
        {
            bool ne = _session.Grid.IsInside(p), nw = _session.Grid.IsInside(p + new GridPos(-1, 0));
            bool se = _session.Grid.IsInside(p + new GridPos(0, -1)), sw = _session.Grid.IsInside(p + new GridPos(-1, -1));
            int count = (ne ? 1 : 0) + (nw ? 1 : 0) + (se ? 1 : 0) + (sw ? 1 : 0);
            if (count != 1 && count != 3) return;
            // Place the post outside the playable surface, including at re-entrant corners.
            int dx = (ne ? 1 : 0) + (se ? 1 : 0) > (nw ? 1 : 0) + (sw ? 1 : 0) ? -1 : 1;
            int dz = (ne ? 1 : 0) + (nw ? 1 : 0) > (se ? 1 : 0) + (sw ? 1 : 0) ? -1 : 1;
            var point = _view.ToWorld(p) + new Vector3(dx * 0.18f - 0.5f, 0, dz * 0.18f - 0.5f) * _view.CellSize;
            bool near = Near(dx > 0 ? Direction.Right : Direction.Left) || Near(dz > 0 ? Direction.Up : Direction.Down);
            Put(p, Corner, pillar, point, 0, near ? 0.46f : 1f);
        }

        private void Put(GridPos cell, int slot, GameObject asset, Vector3 point, float angle, float height = 1f)
        {
            // The source shutter spans two tiles. Each station has a one-tile frontage.
            var scale = new Vector3(asset == shutter ? 0.5f : 1f, height, 1f) * _view.CellSize;
            var key = (cell, slot);
            _stale.Remove(key);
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
        }
    }
}
