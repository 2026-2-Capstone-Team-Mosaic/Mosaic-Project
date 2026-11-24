namespace Mosaic.Core
{
    /// <summary>
    /// 벨트: 바라보는 방향으로 보낸다. 뒤·옆에서 받는다(옆에서 붙이면 합류).
    /// 받는 방향은 부모 기본값(앞쪽만 빼고 다)을 그대로 쓴다.
    /// </summary>
    public sealed class BeltFacility : TransportFacility
    {
        public BeltFacility(FacilitySpec spec) : base(spec) { }

        // 어디서 들어왔든 항상 앞으로.
        protected override Direction ChooseExit(Item item, Direction enteredFrom) => Facing;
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
