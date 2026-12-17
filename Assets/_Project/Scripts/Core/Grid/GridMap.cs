using System.Collections.Generic;

namespace Mosaic.Core
{
    // Every occupied cell points to its owner. Tick and save enumerate each owner once.
    public sealed class GridMap
    {
        // 칸 → 설비. 빈 칸은 키가 없다.
        private readonly Dictionary<GridPos, Facility> _byPos = new Dictionary<GridPos, Facility>();

        // 설치된 순서대로의 설비 목록. Simulation.Step이 이 순서로 Tick 한다.
        private readonly List<Facility> _ordered = new List<Facility>();

        // 못 짓는 칸(벽). 맵 데이터(MapLayout.Blocked)에서 채운다.
        private readonly HashSet<GridPos> _blocked = new HashSet<GridPos>();

        private bool[] _owned;

        // Legacy maps without expansion have no ownership mask.
        public bool IsOwned(GridPos p) => IsInside(p) && (_owned == null || _owned[p.Y * Width + p.X]);

        internal void ResetOwnership(GridPos min, GridPos max)
        {
            _owned = new bool[Width * Height];
            GrantArea(min, max);
        }

        internal void GrantArea(GridPos min, GridPos max)
        {
            for (int y = min.Y; y < max.Y; y++)
            for (int x = min.X; x < max.X; x++)
                _owned[y * Width + x] = true;
            Revision++;
        }

        public GridMap(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>설치된 모든 설비(설치 순서). 읽기 전용으로 내보내서 밖에서 Add/Remove 못 하게 한다.</summary>
        public IReadOnlyList<Facility> Facilities => _ordered;

        /// <summary>맵 범위 안인가.</summary>
        public bool IsInside(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;
        /// <summary>벽인가.</summary>
        public bool IsBlocked(GridPos p) => _blocked.Contains(p);
        /// <summary>지을 수 있는 빈 칸인가(범위 안 + 벽 아님 + 비어 있음).</summary>
        public bool IsFree(GridPos p) => IsOwned(p) && !IsBlocked(p) && !_byPos.ContainsKey(p);

        /// <summary>그 칸의 설비. 없으면 null. 범위 밖이어도 그냥 null(예외 안 냄).</summary>
        public Facility Get(GridPos p) => _byPos.TryGetValue(p, out var f) ? f : null;

        internal int Revision { get; private set; }

        public void Block(GridPos p)
        {
            if (_blocked.Add(p)) Revision++;
        }
        public void Unblock(GridPos p)
        {
            if (_blocked.Remove(p)) Revision++;
        }

        /// <summary>
        /// 특정 종류 설비만 골라서 돌려준다. 예: OfType&lt;OutboundFacility&gt;().
        /// yield return = 리스트를 새로 만들지 않고 하나씩 꺼내 주는 방식(foreach에서 바로 사용).
        /// 매 스텝 부르면 느리니까, 자주 필요하면 OrderScheduler처럼 하루 시작 때 캐시해 둘 것.
        /// </summary>
        public IEnumerable<T> OfType<T>() where T : Facility
        {
            foreach (var f in _ordered)
                if (f is T t) yield return t;
        }

        // internal: Core 안(PlacementService)에서만 넣고 뺀다. View나 입력 코드가 직접 못 건드리게.
        internal BuildCheck CheckArea(GridPos anchor, GridPos size, Facility ignore = null)
        {
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                var p = anchor + new GridPos(x, y);
                if (!IsInside(p)) return BuildCheck.OutOfBounds;
                if (!IsOwned(p)) return BuildCheck.Locked;
                if (IsBlocked(p)) return BuildCheck.Blocked;
                var owner = Get(p);
                if (owner != null && owner != ignore) return BuildCheck.Occupied;
            }
            return BuildCheck.Ok;
        }

        private void SetCells(Facility facility, bool occupied)
        {
            var size = facility.Size;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                var p = facility.Position + new GridPos(x, y);
                if (occupied) _byPos.Add(p, facility);
                else _byPos.Remove(p);
            }
        }

        internal void MoveDock(Facility facility, GridPos destination)
        {
            if (CheckArea(destination, facility.Size, facility) != BuildCheck.Ok)
                throw new System.InvalidOperationException("Dock destination is unavailable.");
            SetCells(facility, false);
            facility.Relocate(destination);
            SetCells(facility, true);
            Revision++;
        }

        internal BuildCheck TryRotate(Facility facility, Direction facing)
        {
            var check = CheckArea(facility.Position, facility.Spec.SizeFor(facing), facility);
            if (check != BuildCheck.Ok) return check;
            SetCells(facility, false);
            facility.SetFacing(facing);
            SetCells(facility, true);
            Revision++;
            return BuildCheck.Ok;
        }

        internal void Add(Facility facility, int? index = null)
        {
            var check = CheckArea(facility.Position, facility.Size);
            if (check != BuildCheck.Ok)
                throw new System.InvalidOperationException($"Invalid layout: {facility} ({check})");
            SetCells(facility, true);
            _ordered.Insert(index ?? _ordered.Count, facility);
            Revision++;
        }

        internal void Remove(Facility facility)
        {
            SetCells(facility, false);
            _ordered.Remove(facility);
            Revision++;   // List.Remove는 O(n)이지만 정비 단계에서만 일어나서 괜찮다
        }
    }
}
