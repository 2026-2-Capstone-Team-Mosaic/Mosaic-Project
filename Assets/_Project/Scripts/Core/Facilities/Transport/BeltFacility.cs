namespace Mosaic.Core
{
    /// <summary>
    /// 벨트: 배치에서 확정된 포트로 물건을 이동시킨다.
    /// 포트 배치 전의 맵·설비 데이터는 기존 방향과 옆 합류를 지원한다.
    /// </summary>
    public sealed class BeltFacility : TransportFacility
    {
        public BeltFacility(FacilitySpec spec) : base(spec) { }

        private ConveyorConnectionService _conveyors;
        public bool ExplicitPlacement { get; private set; }
        public ConveyorConnections Connections => _conveyors?.GetConnections(Position) ?? ConveyorConnections.None;
        public bool UsesPorts => ExplicitPlacement || Connections != ConveyorConnections.None;
        public ConveyorFlow Flow => _conveyors != null && _conveyors.TryGetFlow(Position, out var flow)
            ? flow : ConveyorFlow.Straight(Facing);

        public ConveyorFlow? CrossingFlow => _conveyors?.GetCrossingFlow(Position);
        protected override bool IndependentAxes => CrossingFlow.HasValue;

        private bool HasInput(Direction side)
            => Flow.GetPort(side) == ConveyorPortState.In || CrossingFlow?.InputSide == side;

        private bool HasOutput(Direction side)
            => Flow.OutputSide == side || CrossingFlow?.OutputSide == side;

        internal void BindConnections(ConveyorConnectionService conveyors, bool explicitPlacement)
        {
            _conveyors = conveyors;
            ExplicitPlacement = explicitPlacement;
        }

        protected override bool CanAcceptFrom(Direction fromSide)
        {
            if (Neighbor(fromSide) is BeltFacility belt)
            {
                bool linked = (Connections & fromSide.ToConnection()) != 0
                    && (belt.Connections & fromSide.Opposite().ToConnection()) != 0;
                if (linked)
                    return HasInput(fromSide) && belt.HasOutput(fromSide.Opposite());
                if (ExplicitPlacement || belt.ExplicitPlacement) return false;
            }

            // 기존 맵의 벨트는 새 끝점을 연결한 뒤에도 기존 라인의 입력을 받을 수 있다.
            return ExplicitPlacement || IndependentAxes ? HasInput(fromSide)
                : fromSide != (UsesPorts ? Flow.OutputSide : Facing);
        }

        protected override Direction ChooseExit(Item item, Direction enteredFrom) => CrossingFlow is ConveyorFlow second && enteredFrom == second.InputSide
                ? second.OutputSide : UsesPorts ? Flow.OutputSide : Facing;
    }

    /// <summary>
    /// 교차로: 들어온 반대편으로 직진. 가로 흐름과 세로 흐름이 서로 방향을 안 바꾸고 지나가게 하려는 설비.
    /// 네 방향 모두에서 받는다. 방향이 의미 없으니 회전도 의미 없다.
    /// </summary>
    public sealed class JunctionFacility : TransportFacility
    {
        public JunctionFacility(FacilitySpec spec) : base(spec) { }

        protected override bool CanAcceptFrom(Direction fromSide) => true;

        // 왼쪽에서 들어오면 오른쪽으로, 위에서 들어오면 아래로.
        protected override Direction ChooseExit(Item item, Direction enteredFrom) => enteredFrom.Opposite();

        // TODO: 지금은 가로·세로가 한 줄(Transit 목록)을 공유해서 서로 막을 수 있다.
        //       실제로 독립 통과가 필요하면 방향별로 Transit 목록을 두 개로 나눌 것.
    }
}
