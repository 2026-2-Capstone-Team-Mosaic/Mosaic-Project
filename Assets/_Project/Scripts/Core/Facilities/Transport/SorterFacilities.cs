using System.Collections.Generic;

namespace Mosaic.Core
{
    // 분류기·분배기 셋 다 공통으로: 뒤(바라보는 방향의 반대편)에서만 받는다.
    // 출구는 RelativeSide(상대 방향)로 저장한다 → 설비를 회전해도 "왼쪽 출구"는 계속 설비의 왼쪽.

    /// <summary>
    /// 종류 분류기: 종류 A는 한쪽(기본 왼쪽), B는 다른 쪽(기본 오른쪽)으로.
    /// 자료구조 관점: 가장 단순한 "조건 분기(if A else B)".
    /// </summary>
    public sealed class TypeSorterFacility : TransportFacility, IConfigurableFacility
    {
        public TypeSorterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>A가 나갈 쪽(설비 기준). 아직 바꾸는 UI는 없다(기본값 고정). 바꾸면 재도전 때 복원은 됨.</summary>
        public RelativeSide ExitForA { get; set; } = RelativeSide.Left;
        /// <summary>B가 나갈 쪽.</summary>
        public RelativeSide ExitForB { get; set; } = RelativeSide.Right;

        protected override bool CanAcceptFrom(Direction fromSide) => fromSide == Facing.Opposite();

        protected override Direction ChooseExit(Item item, Direction enteredFrom)
            => (item.Type == ItemType.A ? ExitForA : ExitForB).ToWorld(Facing);

        // 재도전 복원용 저장. enum은 숫자로 바꿔서 넣는다(사전이 float만 받아서).
        public void WriteSettings(Dictionary<string, float> into)
        {
            into["exitA"] = (float)ExitForA;
            into["exitB"] = (float)ExitForB;
        }

        public void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            if (from.TryGetValue("exitA", out var a)) ExitForA = (RelativeSide)(int)a;
            if (from.TryGetValue("exitB", out var b)) ExitForB = (RelativeSide)(int)b;
        }
    }

    /// <summary>
    /// 조건 분류기: 물건의 유통기한 길이(Lifetime) &lt; 기준값이면 한쪽, 아니면 다른 쪽.
    /// 두 개 이어 붙이면 if / else if / else가 된다.
    /// </summary>
    /// <remarks>
    /// 주의: 비교 대상은 "남은 수명"이 아니라 "유통기한 종류(Lifetime)"다.
    /// 남은 수명 기준으로 바꾸려면 item.RemainingLife(Ctx.Now)로 비교하면 된다(기획 확인 필요).
    /// "이상" 쪽 기본을 직진(Forward)으로 둔 건 설계정리 5장 4번(설치 번거로움) 반영.
    /// </remarks>
    public sealed class ConditionSorterFacility : TransportFacility, IConfigurableFacility
    {
        public ConditionSorterFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>기준값(초). 이보다 짧은 유통기한이면 ExitWhenBelow 쪽. InspectorView 슬라이더로 조정.</summary>
        public float Threshold { get; set; } = 60f;
        /// <summary>기준값 미만일 때 나갈 쪽.</summary>
        public RelativeSide ExitWhenBelow { get; set; } = RelativeSide.Left;
        /// <summary>기준값 이상일 때 나갈 쪽.</summary>
        public RelativeSide ExitOtherwise { get; set; } = RelativeSide.Forward;

        protected override bool CanAcceptFrom(Direction fromSide) => fromSide == Facing.Opposite();

        protected override Direction ChooseExit(Item item, Direction enteredFrom)
            => (item.Lifetime < Threshold ? ExitWhenBelow : ExitOtherwise).ToWorld(Facing);

        public void WriteSettings(Dictionary<string, float> into)
        {
            into["threshold"] = Threshold;
            into["below"] = (float)ExitWhenBelow;
            into["otherwise"] = (float)ExitOtherwise;
        }

        public void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            if (from.TryGetValue("threshold", out var t)) Threshold = t;
            if (from.TryGetValue("below", out var b)) ExitWhenBelow = (RelativeSide)(int)b;
            if (from.TryGetValue("otherwise", out var o)) ExitOtherwise = (RelativeSide)(int)o;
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
