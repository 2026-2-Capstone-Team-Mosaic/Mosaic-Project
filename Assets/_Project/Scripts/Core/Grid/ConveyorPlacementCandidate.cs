namespace Mosaic.Core
{
    /// <summary>배치 전 사용자가 고른 연결만 담는다. 확정 시 현재 이웃 상태로 다시 검증한다.</summary>
    public readonly struct ConveyorPlacementCandidate
    {
        public ConveyorPlacementCandidate(GridPos position, ConveyorConnections connections, ConveyorFlow flow)
        {
            Position = position;
            Connections = connections;
            Flow = flow;
        }

        public GridPos Position { get; }
        public ConveyorConnections Connections { get; }
        public ConveyorFlow Flow { get; }

        public bool Matches(ConveyorPlacementCandidate other)
            => Position == other.Position && Connections == other.Connections && Flow.Equals(other.Flow);
    }
}
