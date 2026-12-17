using System.Collections.Generic;

namespace Mosaic.Core
{
    // 한 번의 BFS로 현재 위치에서 접근 가능한 모든 시설의 가장 가까운 작업 칸을 찾는다.
    internal interface IPathfinder
    {
        string Algorithm { get; }
        PathSearchTrace Snapshot(Facility target, Stack<GridPos> steps);
        void Search(GridPos start);
        int DistanceTo(Facility facility);
        bool CanReach(Facility facility);
        bool Plan(Facility target, Stack<GridPos> steps);
    }

    internal sealed class BFSPathfinder : IPathfinder
    {
        private readonly GridMap _grid;
        private readonly Queue<GridPos> _queue = new Queue<GridPos>();
        private readonly Dictionary<GridPos, GridPos> _parent = new Dictionary<GridPos, GridPos>();
        private readonly Dictionary<Facility, int> _docks = new Dictionary<Facility, int>();
        private static long _sequence;
        private long _searchId;
        private IReadOnlyList<SearchCell> _snapshot;
        private readonly List<SearchCell> _cells = new List<SearchCell>();
        public string Algorithm => "BFS";

        public PathSearchTrace Snapshot(Facility target, Stack<GridPos> steps)
        {
            // 같은 탐색으로 여러 경로를 계획할 때 탐색 순서는 공유하고 경로만 복사한다.
            _snapshot ??= System.Array.AsReadOnly(_cells.ToArray());
            int index = _docks.TryGetValue(target, out var dock) ? dock : -1;
            return new PathSearchTrace(Algorithm, _searchId, _grid.Revision, _snapshot, index, steps);
        }

        private int _revision = -1;
        private GridPos _origin;

        public BFSPathfinder(GridMap grid) => _grid = grid;
        public int DistanceTo(Facility facility)
        {
            var cell = _cells[_docks[facility]].Position;
            int distance = 0;
            while (_parent[cell] != cell)
            {
                cell = _parent[cell];
                distance++;
            }
            return distance;
        }

        public bool CanReach(Facility facility) => _docks.ContainsKey(facility);

        public void Search(GridPos start) => Search(start, null);

        public void Search(GridPos start, HashSet<GridPos> occupied)
        {
            if (occupied == null && _revision == _grid.Revision && start == _origin) return;
            _origin = start;
            _revision = occupied == null ? _grid.Revision : -1;
            _parent.Clear();
            _docks.Clear();
            _parent.Add(start, start);
            _queue.Enqueue(start);
            _searchId = System.Threading.Interlocked.Increment(ref _sequence);
            _snapshot = null;
            _cells.Clear();
            _cells.Add(new SearchCell(start, -1, null));
            int head = -1;
            while (_queue.Count > 0)
            {
                var cell = _queue.Dequeue();
                head++;
                foreach (var side in DirectionExtensions.All)
                {
                    var next = cell + side.ToOffset();
                    var facility = _grid.Get(next);
                    if (facility != null)
                    {
                        _docks.TryAdd(facility, head);
                        continue;
                    }
                    if (occupied != null && occupied.Contains(next)) continue;
                    if (_grid.IsFree(next) && _parent.TryAdd(next, cell))
                    {
                        _queue.Enqueue(next);
                        _cells.Add(new SearchCell(next, head, side));
                    }
                }
            }
        }

        public bool Plan(Facility target, Stack<GridPos> steps)
        {
            steps.Clear();
            if (!_docks.TryGetValue(target, out var index)) return false;
            var cell = _cells[index].Position;
            while (_parent[cell] != cell)
            {
                steps.Push(cell);
                cell = _parent[cell];
            }
            return true;
        }
    }
}
