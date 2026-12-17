using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 방향별 분류기의 공통 부모(분류 교차로·조건 분류기).
    /// 화면 기준 상하좌우 네 방향마다 "이쪽으로 보낼 물류 번호"를 정한다. 0 = 빈칸.
    /// </summary>
    /// <remarks>
    /// 규칙 (12-13 확정)
    ///  - 빈칸 방향은 입구: 빈칸인 쪽에서 들어오는 물건만 받는다. 방향이 화면 기준이라 회전이 필요 없다.
    ///  - 같은 물류를 여러 방향에 정하면 번갈아 보낸다(물류마다 따로 차례를 센다). 옆 칸이 비어 있는 방향은 건너뛴다.
    ///  - 갈 방향이 하나도 없는 물건은 받지 않는다 → 앞 벨트에서 기다린다(막힘이 보여서 설정을 고치게 됨).
    /// 자식은 "이 물건은 몇 번 물류인가(Classify)"와 물류 종류 수(RouteCount)만 정한다.
    /// 화면 이름(A, B, 기준 미만…)은 Presentation(UiText)이 붙인다.
    /// </remarks>
    public abstract class RoutingSorterFacility : TransportFacility, IConfigurableFacility
    {
        // 방향별 물류 번호. 인덱스 = (int)Direction (Up, Right, Down, Left). 0 = 빈칸(입구).
        private readonly int[] _routes = new int[4];
        // 물류별 다음 차례. 같은 물류 방향이 여럿일 때 번갈아 보내려고 센다. [0]은 안 씀.
        private int[] _turn;

        protected RoutingSorterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>빈칸을 뺀 물류 종류 수. 분류 교차로 = 2 (A, B).</summary>
        public abstract int RouteCount { get; }

        /// <summary>이 물건은 몇 번 물류인가(1 ~ RouteCount).</summary>
        public abstract int Classify(Item item);

        /// <summary>그 방향에 정한 물류 번호. 0 = 빈칸.</summary>
        public int GetRoute(Direction side) => _routes[(int)side];

        /// <summary>그 방향 물류를 정한다. 범위를 벗어나면 빈칸.</summary>
        public void SetRoute(Direction side, int route)
        {
            int value = route >= 0 && route <= RouteCount ? route : 0;
            if (_routes[(int)side] == value) return;
            _routes[(int)side] = value;
            Ctx?.Events.RaiseFacilityChanged(this);
        }

        /// <summary>그 방향을 다음 물류로 돌린다: 빈칸 → 1 → 2 → … → 빈칸. 인스펙터 방향 버튼이 부른다.</summary>
        public void CycleRoute(Direction side) => SetRoute(side, (GetRoute(side) + 1) % (RouteCount + 1));

        // 빈칸 방향에서만 받는다(방향만 보는 기본 확인. 물건까지 보는 건 CanAccept).
        protected override bool CanAcceptFrom(Direction fromSide) => GetRoute(fromSide) == 0;

        // 빈칸 방향이고, 이 물건이 나갈 방향이 하나라도 있어야 받는다.
        protected override bool CanAccept(Item item, Direction fromSide)
            => CanAcceptFrom(fromSide) && HasExit(Classify(item));

        private bool HasExit(int route)
        {
            foreach (var side in DirectionExtensions.All)
                if (GetRoute(side) == route) return true;
            return false;
        }

        // 같은 물류 방향이 여럿이면 차례대로. 옆 칸이 빈(받을 설비가 없는) 방향은 건너뛴다.
        // 전부 비어 있으면 첫 방향으로 보낸다(거기서 막혀 기다림 — 플레이어가 보고 고치게).
        protected override Direction ChooseExit(Item item, Direction enteredFrom)
        {
            int route = Classify(item);
            if (_turn == null || _turn.Length != RouteCount + 1) _turn = new int[RouteCount + 1];

            Direction? first = null;
            int matches = 0;
            foreach (var side in DirectionExtensions.All)
                if (GetRoute(side) == route) { matches++; if (first == null) first = side; }

            for (int tried = 0; tried < matches; tried++)
            {
                int pick = _turn[route] % matches;
                _turn[route]++;
                int n = 0;
                foreach (var side in DirectionExtensions.All)
                {
                    if (GetRoute(side) != route) continue;
                    if (n++ != pick) continue;
                    if (Neighbor(side) is IItemReceiver) return side;
                    break;
                }
            }
            return first ?? enteredFrom.Opposite();   // CanAccept가 막아서 first가 null일 일은 없음
        }

        // 매일 차례를 처음부터 → 같은 날 재도전 시 같은 결과.
        public override void OnDayStart()
        {
            base.OnDayStart();
            if (_turn != null) System.Array.Clear(_turn, 0, _turn.Length);
        }

        // 재도전 복원·시작 배치용 저장. 키: route.Up / route.Right / route.Down / route.Left.
        public virtual void WriteSettings(Dictionary<string, float> into)
        {
            foreach (var side in DirectionExtensions.All) into[RouteKey(side)] = GetRoute(side);
        }

        public virtual void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            foreach (var side in DirectionExtensions.All)
                if (from.TryGetValue(RouteKey(side), out var v)) SetRoute(side, (int)v);
        }

        /// <summary>설정 키 이름. 시작 배치 데이터(MapLayout.Starting)에도 이 이름을 쓴다.</summary>
        public static string RouteKey(Direction side) => "route." + side;
    }

    /// <summary>
    /// 해시 분류기(화면 이름 "분류 교차로"): 물건 번호 % N으로 출구를 고른다. 물류 r = "번호 % N == r − 1".
    /// N = 2(기본)면 도서(0) → 1, 장난감(1) → 2라서 예전 A/B 분류와 똑같다.
    /// Day 2의 A/B 분류기가 사실 % 2였다는 걸 Day 6에 밝히는 설계라서, 설비를 따로 두지 않고 이것 하나로 쓴다.
    /// </summary>
    /// <remarks>
    /// N이 물건 종류 수보다 작으면 다른 물건이 같은 출구로 간다(해시 충돌). 그게 Day 6~7의 퍼즐.
    /// </remarks>
    public sealed class TypeSorterFacility : RoutingSorterFacility
    {
        /// <summary>N = 2일 때 번호 짝수(도서 등) 물류.</summary>
        public const int RouteA = 1;
        /// <summary>N = 2일 때 번호 홀수(장난감 등) 물류.</summary>
        public const int RouteB = 2;

        /// <summary>N의 최솟값. 1이면 나눌 게 없다.</summary>
        public const int MinModulo = 2;
        /// <summary>N의 최댓값 = 방향 수 − 입구 1. 출구가 N개 필요하기 때문.</summary>
        public static readonly int MaxModulo = DirectionExtensions.All.Length - 1;

        public TypeSorterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>나누는 수 N. 바꾸려면 SetModulo.</summary>
        public int Modulo { get; private set; } = MinModulo;

        public override int RouteCount => Modulo;

        public override int Classify(Item item) => (int)item.Type % Modulo + 1;

        /// <summary>N을 바꾼다(범위 밖이면 가장 가까운 값). 줄이면 없어진 물류가 걸린 방향은 빈칸이 된다.</summary>
        public void SetModulo(int n)
        {
            int value = n < MinModulo ? MinModulo : n > MaxModulo ? MaxModulo : n;
            if (value == Modulo) return;
            Modulo = value;
            foreach (var side in DirectionExtensions.All)
                if (GetRoute(side) > value) SetRoute(side, 0);
            Ctx?.Events.RaiseFacilityChanged(this);
        }

        public override void WriteSettings(Dictionary<string, float> into)
        {
            base.WriteSettings(into);
            into[ModuloKey] = Modulo;
        }

        // N을 먼저 읽는다: 방향 설정(3번 물류 등)은 N 범위 안에서만 받아들여지기 때문.
        public override void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            if (from.TryGetValue(ModuloKey, out var n)) SetModulo((int)n);
            base.ReadSettings(from);
        }

        /// <summary>설정 키 이름. 시작 배치 데이터에도 이 이름을 쓴다.</summary>
        public const string ModuloKey = "modulo";
    }

    /// <summary>
    /// 조건 분류기: 방향마다 "기준 미만 / 기준 이상 / 빈칸"을 정한다. 물류 1 = 유통기한 &lt; 기준값, 2 = 그 외.
    /// 두 개 이어 붙이면 if / else if / else가 된다.
    /// </summary>
    /// <remarks>
    /// 주의: 비교 대상은 "남은 수명"이 아니라 "유통기한 종류(Lifetime)"다.
    /// 남은 수명 기준으로 바꾸려면 item.RemainingLife(Ctx.Now)로 비교하면 된다(기획 확인 필요).
    /// </remarks>
    public sealed class ConditionSorterFacility : RoutingSorterFacility
    {
        public const int RouteBelow = 1;
        public const int RouteAtOrAbove = 2;

        public ConditionSorterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>기준값(초). 이보다 짧은 유통기한이면 "미만" 물류. InspectorView 슬라이더로 조정.</summary>
        public float Threshold { get; set; } = 60f;

        public override int RouteCount => 2;

        public override int Classify(Item item) => item.Lifetime < Threshold ? RouteBelow : RouteAtOrAbove;

        public override void WriteSettings(Dictionary<string, float> into)
        {
            base.WriteSettings(into);
            into["threshold"] = Threshold;
        }

        public override void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            base.ReadSettings(from);
            if (from.TryGetValue("threshold", out var t)) Threshold = t;
        }
    }

    /// <summary>
    /// 분배기: 출구 목록을 번갈아 가며 보낸다(라운드 로빈). 한 줄을 창고 여러 개로 나눠 담을 때.
    /// </summary>
    /// <remarks>
    /// 출구 설정은 아직 플레이어가 못 바꿔서 IConfigurableFacility를 구현하지 않았다.
    /// 바꿀 수 있게 하면 TypeSorter처럼 Write/ReadSettings를 추가할 것.
    /// </remarks>
    public sealed class SplitterFacility : TransportFacility
    {
        // 다음에 보낼 출구 번호. 계속 늘어나고 % 로 고른다.
        private int _next;

        public SplitterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>번갈아 쓸 출구들(설비 기준). 기본 왼쪽·오른쪽.</summary>
        public List<RelativeSide> Exits { get; } = new List<RelativeSide> { RelativeSide.Left, RelativeSide.Right };

        protected override bool CanAcceptFrom(Direction fromSide) => fromSide == Facing.Opposite();

        protected override Direction ChooseExit(Item item, Direction enteredFrom)
        {
            var side = Exits[_next % Exits.Count];
            _next++;
            return side.ToWorld(Facing);
        }

        // 매일 첫 물건은 항상 첫 출구로 → 같은 날 재도전 시 같은 결과.
        public override void OnDayStart() => _next = 0;
    }
}
