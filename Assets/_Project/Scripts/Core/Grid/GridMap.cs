using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 격자 위 설비 저장소. "어느 칸에 무엇이 있나"만 안다.
    /// 돈·해금·정비단계 같은 규칙 검사는 PlacementService 몫이다(여기선 검사 없이 넣고 뺀다).
    /// </summary>
    /// <remarks>
    /// 같은 설비를 두 자료구조에 들고 있는 이유:
    ///  - _byPos (Dictionary): "이 칸에 뭐 있어?"를 O(1)로 답하려고. 벨트가 매 스텝 이웃을 찾을 때 쓴다.
    ///  - _ordered (List): Tick을 항상 같은 순서로 돌리려고. Dictionary는 순회 순서가 보장되지 않아서
    ///    그대로 돌리면 실행마다 결과가 달라질 수 있다(재현성 깨짐).
    /// 칸 하나 = 설비 하나 가정. 여러 칸짜리 설비(분류기계 등)를 넣으려면 _byPos에 칸마다 같은 설비를
    /// 넣도록 바꿔야 한다(아직 안 함).
    /// </remarks>
    public sealed class GridMap
    {
        // 칸 → 설비. 빈 칸은 키가 없다.
        private readonly Dictionary<GridPos, Facility> _byPos = new Dictionary<GridPos, Facility>();

        // 설치된 순서대로의 설비 목록. Simulation.Step이 이 순서로 Tick 한다.
        private readonly List<Facility> _ordered = new List<Facility>();

        // 못 짓는 칸(벽). 맵 데이터(MapLayout.Blocked)에서 채운다.
        private readonly HashSet<GridPos> _blocked = new HashSet<GridPos>();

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
        public bool IsFree(GridPos p) => IsInside(p) && !IsBlocked(p) && !_byPos.ContainsKey(p);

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
        internal void Add(Facility facility, int? index = null)
        {
            _byPos[facility.Position] = facility;
            _ordered.Insert(index ?? _ordered.Count, facility);
            Revision++;
        }

        internal void Remove(Facility facility)
        {
            _byPos.Remove(facility.Position);
            _ordered.Remove(facility);
            Revision++;   // List.Remove는 O(n)이지만 정비 단계에서만 일어나서 괜찮다
        }
    }
}
