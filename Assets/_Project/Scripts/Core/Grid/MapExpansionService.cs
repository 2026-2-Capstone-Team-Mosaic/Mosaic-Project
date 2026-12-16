using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    // Region coordinates start at the lower left of the maximum map.
    public sealed class MapExpansionService
    {
        private readonly GridMap _grid;
        private readonly PlacementService _placement;
        private readonly int[] _rows;
        private readonly EconomyService _economy;
        private readonly bool _playground;
        private readonly FacilitySpec _belt;
        private readonly int[] _columns;
        private readonly GridPos _initialSize;
        private readonly List<GridPos> _unlocked = new List<GridPos>();

        public GridPos Start { get; }
        public GridPos RegionCount { get; }
        public GridPos Min { get; private set; }
        public GridPos MaxExclusive { get; private set; }
        public event Action Changed;

        internal MapExpansionService(MapLayout map, GridMap grid, PlacementService placement, bool playground, FacilitySpec belt, EconomyService economy)
        {
            _grid = grid;
            _playground = playground;
            _belt = belt;
            _placement = placement;
            Start = map.StartOffset;
            _initialSize = new GridPos(map.Width, map.Height);
            _economy = economy;
            if (map.ExpansionRings == 0)
            {
                MaxExclusive = _initialSize;
                return;
            }
            _columns = Boundaries(map.Width, map.RegionWidth, map.ExpansionRings, splitCenter: true);
            _rows = Boundaries(map.Height, map.RegionHeight, map.ExpansionRings, splitCenter: false);
            RegionCount = new GridPos(_columns.Length - 1, _rows.Length - 1);
            ResetArea();
        }

        // Split the long walls in two and keep each dock wall together.
        private static int[] Boundaries(int length, int depth, int rings, bool splitCenter)
        {
            int middle = splitCenter && length / depth >= 2 ? 2 : 1;
            int count = rings * 2 + middle;
            var edges = new int[count + 1];
            for (int i = 0; i <= rings; i++)
            {
                edges[i] = i * depth;
                edges[count - i] = length + (2 * rings - i) * depth;
            }
            if (middle == 2) edges[rings + 1] = rings * depth + length / 2;
            return edges;
        }

        private void ResetArea()
        {
            _unlocked.Clear();
            Min = Start;
            MaxExclusive = Start + _initialSize;
            _grid.ResetOwnership(Start, MaxExclusive);
        }

        public GridPos Origin(GridPos region) =>
            new GridPos(_columns[region.X], _rows[region.Y]);

        public GridPos Size(GridPos region) =>
            new GridPos(_columns[region.X + 1] - _columns[region.X], _rows[region.Y + 1] - _rows[region.Y]);

        public int Cost(GridPos region)
        {
            var size = Size(region);
            return size.X * size.Y;
        }

        private bool Valid(GridPos r) => r.X >= 0 && r.Y >= 0 && r.X < RegionCount.X && r.Y < RegionCount.Y;

        // A dock follows its own row, even when other rows have expanded further.
        // Preview and commit use this same destination calculation.
        public GridPos DockDestination(Facility dock, GridPos region)
        {
            var from = Origin(region);
            var to = from + Size(region);
            int y = dock.Position.Y;
            if (y < from.Y || y >= to.Y) return dock.Position;
            bool left = dock is InboundFacility;
            int edge = left ? dock.Position.X : dock.Position.X + dock.Size.X - 1;
            if (left ? edge != to.X : edge + 1 != from.X) return dock.Position;
            int step = left ? -1 : 1;
            int x = left ? from.X : to.X - 1;
            while (_grid.IsOwned(new GridPos(x + step, y))) x += step;
            return new GridPos(left ? x : x - dock.Size.X + 1, y);
        }

        private bool DocksFit(GridPos region)
        {
            foreach (var dock in _grid.Facilities)
            {
                if (dock is not InboundFacility && dock is not OutboundFacility) continue;
                var target = DockDestination(dock, region);
                if (target == dock.Position) continue;
                int first = Math.Min(dock.Position.X, target.X);
                int end = Math.Max(dock.Position.X, target.X) + dock.Size.X;
                for (int x = first; x < end; x++)
                {
                    var p = new GridPos(x, target.Y);
                    var owner = _grid.Get(p);
                    if (_grid.IsBlocked(p) || (owner != null && owner != dock)) return false;
                }
            }
            return true;
        }

        public bool CanUnlock(GridPos region)
        {
            if (!_playground || !_placement.IsBuildAllowed || !Valid(region) ||
                _grid.IsOwned(Origin(region))) return false;
            foreach (var side in DirectionExtensions.All)
            {
                var neighbor = region + side.ToOffset();
                if (Valid(neighbor) && _grid.IsOwned(Origin(neighbor))) return DocksFit(region);
            }
            return false;
        }

        public IEnumerable<GridPos> Available()
        {
            for (int y = 0; y < RegionCount.Y; y++)
            for (int x = 0; x < RegionCount.X; x++)
            {
                var region = new GridPos(x, y);
                if (CanUnlock(region)) yield return region;
            }
        }

        public bool TryUnlock(GridPos region)
        {
            if (_placement.Editing || !CanUnlock(region) || !_economy.TrySpend(Cost(region), "\uCC3D\uACE0 \uD655\uC7A5")) return false;
            Grant(region);
            // Extending an existing input line can append belts to the facility list.
            int count = _grid.Facilities.Count;
            for (int i = 0; i < count; i++)
            {
                var dock = _grid.Facilities[i];
                if (dock is not InboundFacility && dock is not OutboundFacility) continue;
                var target = DockDestination(dock, region);
                if (target == dock.Position) continue;
                var old = dock.Position;
                int firstAdded = _grid.Facilities.Count;
                _placement.MoveDock(dock, target, _belt);
                _placement.IncludeExpansion(dock, old, firstAdded);
            }
            Changed?.Invoke();
            return true;
        }

        private void Grant(GridPos region)
        {
            var from = Origin(region);
            var to = from + Size(region);
            _grid.GrantArea(from, to);
            _unlocked.Add(region);
            Min = new GridPos(Math.Min(Min.X, from.X), Math.Min(Min.Y, from.Y));
            MaxExclusive = new GridPos(Math.Max(MaxExclusive.X, to.X), Math.Max(MaxExclusive.Y, to.Y));
        }

        internal GridPos[] Capture() => _unlocked.ToArray();

        internal void Restore(GridPos[] regions)
        {
            if (_unlocked.Count == 0 && regions.Length == 0) return;
            ResetArea();
            foreach (var region in regions) Grant(region);
            Changed?.Invoke();
        }
    }
}
