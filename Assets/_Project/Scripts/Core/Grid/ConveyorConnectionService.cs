using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 기존 연결을 유지하면서 빈 연결 자리만 채운다. 모든 연결은 두 칸에 함께 기록한다.
    /// 배열은 세션 생성 시 한 번 확보하며 배치·삭제·미리보기에서 새 컬렉션을 만들지 않는다.
    /// </summary>
    public sealed class ConveyorConnectionService
    {
        private readonly GridPlacementMap _map;
        private readonly GameEvents _events;
        private readonly ConveyorConnections[] _connections;
        private readonly ConveyorFlow[] _flows;
        private readonly ulong[] _placementOrders;
        private readonly bool[] _isChanged;
        private readonly int[] _changedIndices;
        public const int MaxPlacementCandidates = 21;
        private ulong _nextOrder;
        private int _changedCount;

        internal ConveyorConnectionService(GridPlacementMap map, GameEvents events)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _connections = new ConveyorConnections[map.Capacity];
            _flows = new ConveyorFlow[map.Capacity];
            _placementOrders = new ulong[map.Capacity];
            _isChanged = new bool[map.Capacity];
            _changedIndices = new int[map.Capacity];
        }

        public ConveyorConnections GetConnections(GridPos position)
            => _map.IsInside(position) ? _connections[GetIndex(position)] : ConveyorConnections.None;

        /// <summary>해당 칸에 배치된 컨베이어의 입구·출구를 읽는다.</summary>
        public bool TryGetFlow(GridPos position, out ConveyorFlow flow)
        {
            flow = default;
            if (!_map.IsInside(position) || _placementOrders[GetIndex(position)] == 0) return false;
            flow = _flows[GetIndex(position)];
            return true;
        }

        public ConveyorConnections PredictConnections(GridPos position)
        {
            PredictPlacement(position, Direction.Up, out ConveyorConnections connections, out _);
            return connections;
        }

        /// <summary>미리보기 계산 중에는 이웃을 포함한 실제 데이터를 변경하지 않는다.</summary>
        public void PredictPlacement(GridPos position, Direction facing, out ConveyorConnections connections, out ConveyorFlow flow)
        {
            connections = ConveyorConnections.None;
            flow = ConveyorFlow.Straight(facing);
            if (!_map.IsInside(position)) return;
            if (_map.TryGet(position, out _))
            {
                if (TryGetFlow(position, out ConveyorFlow existing))
                {
                    connections = GetConnections(position);
                    flow = existing;
                }
                return;
            }
            while (connections.Count() < ConveyorConnectionRules.MaxConnections
                && TryFindCandidate(position, connections, flow, out Direction direction, out _, out ConveyorFlow next, out _))
            {
                connections |= direction.ToConnection();
                flow = next;
            }
        }

        internal void HandlePlaced(GridPlacement placement, GridPos? previousInStroke = null, bool shouldAutoConnect = true)
        {
            if (placement.TileId != GridTileIds.Conveyor) return;
            int index = GetIndex(placement.Position);
            _placementOrders[index] = ++_nextOrder;
            _connections[index] = ConveyorConnections.None;
            _flows[index] = ConveyorFlow.Straight(placement.Facing);
            MarkChanged(index);
            // 같은 드래그에서 직전에 새로 배치한 칸의 출구를 먼저 잇는다.
            if (previousInStroke.HasValue && _map.IsInside(previousInStroke.Value))
                for (int side = 0; side < 4; side++)
                {
                    var direction = (Direction)side;
                    if (placement.Position + direction.ToOffset() != previousInStroke.Value) continue;
                    int previousIndex = GetIndex(previousInStroke.Value);
                    if (_placementOrders[previousIndex] != 0
                        && TryPlanLink(_connections[index], _flows[index], direction, previousIndex,
                            ConveyorPortState.In, out ConveyorFlow currentFlow, out ConveyorFlow previousFlow))
                        Connect(index, previousIndex, direction, currentFlow, previousFlow);
                    break;
                }
            if (shouldAutoConnect) FillConnections(placement.Position);
        }

        internal void HandleRemoved(GridPos position)
        {
            int index = GetIndex(position);
            if (_placementOrders[index] == 0) return;
            ConveyorConnections previous = _connections[index];
            _connections[index] = ConveyorConnections.None;
            _placementOrders[index] = 0;
            _flows[index] = default;
            MarkChanged(index);
            for (int side = 0; side < 4; side++)
            {
                var direction = (Direction)side;
                if ((previous & direction.ToConnection()) == 0) continue;
                GridPos neighbor = position + direction.ToOffset();
                int neighborIndex = GetIndex(neighbor);
                _connections[neighborIndex] &= ~direction.Opposite().ToConnection();
                NormalizeEndpoint(neighborIndex);
                MarkChanged(neighborIndex);
            }
            // 끊어진 자리에는 새 연결을 자동 추가하지 않는다. 다음 명시적 배치나 경로로만 연결한다.
        }

        public int GetPlacementCandidates(GridPos position, Direction facing, ConveyorPlacementCandidate[] buffer)
        {
            if (buffer == null || buffer.Length < MaxPlacementCandidates) throw new ArgumentException("후보 버퍼 크기가 부족합니다.", nameof(buffer));
            if (!_map.IsInside(position) || _map.TryGet(position, out _)) return 0;
            int count = 0;
            // 양방향 커브, 직선, 한쪽 연결과 무연결을 모두 구분한다.
            for (int input = 0; input < 4; input++)
                for (int output = 0; output < 4; output++)
                {
                    if (input == output) continue;
                    var flow = new ConveyorFlow((Direction)input, (Direction)output);
                    var mask = ((Direction)input).ToConnection() | ((Direction)output).ToConnection();
                    var candidate = new ConveyorPlacementCandidate(position, mask, flow);
                    if (IsCandidateValid(candidate)) buffer[count++] = candidate;
                }
            for (int side = 0; side < 4; side++)
                for (int role = 0; role < 2; role++)
                {
                    var direction = (Direction)side;
                    var flow = ConveyorFlow.Straight(role == 0 ? direction : direction.Opposite());
                    var candidate = new ConveyorPlacementCandidate(position, direction.ToConnection(), flow);
                    if (IsCandidateValid(candidate)) buffer[count++] = candidate;
                }
            buffer[count++] = new ConveyorPlacementCandidate(position, ConveyorConnections.None, ConveyorFlow.Straight(facing));
            PredictPlacement(position, facing, out ConveyorConnections preferredMask, out ConveyorFlow preferredFlow);
            var preferred = new ConveyorPlacementCandidate(position, preferredMask, preferredFlow);
            for (int index = 1; index < count; index++)
                if (buffer[index].Matches(preferred))
                {
                    ConveyorPlacementCandidate first = buffer[0];
                    buffer[0] = buffer[index];
                    buffer[index] = first;
                    break;
                }
            return count;
        }

        public bool IsCandidateValid(ConveyorPlacementCandidate candidate)
        {
            if (!_map.IsInside(candidate.Position) || _map.TryGet(candidate.Position, out _)) return false;
            ConveyorConnections mask = candidate.Connections;
            ConveyorFlow flow = candidate.Flow;
            if (flow.InputSide == flow.OutputSide || flow.InputSide < Direction.Up || flow.InputSide > Direction.Left
                || flow.OutputSide < Direction.Up || flow.OutputSide > Direction.Left || ((byte)mask & ~15) != 0
                || mask.Count() > ConveyorConnectionRules.MaxConnections) return false;
            if (mask.Count() < 2 && flow.InputSide != flow.OutputSide.Opposite()) return false;
            for (int side = 0; side < 4; side++)
            {
                var direction = (Direction)side;
                if ((mask & direction.ToConnection()) == 0) continue;
                GridPos neighbor = candidate.Position + direction.ToOffset();
                if (!_map.IsInside(neighbor)) return false;
                int neighborIndex = GetIndex(neighbor);
                ConveyorPortState port = flow.GetPort(direction);
                ConveyorPortState neighborPort = _flows[neighborIndex].GetPort(direction.Opposite());
                if (port == ConveyorPortState.None || _placementOrders[neighborIndex] == 0
                    || _connections[neighborIndex].Count() >= ConveyorConnectionRules.MaxConnections
                    || (_connections[neighborIndex] == ConveyorConnections.None && neighborPort == port)
                    || !TryAddPort(_connections[neighborIndex], _flows[neighborIndex], direction.Opposite(), Opposite(port), out _)) return false;
            }
            return true;
        }

        internal void HandlePlacedCandidate(GridPlacement placement, ConveyorPlacementCandidate candidate)
        {
            HandlePlaced(placement, null, false);
            int index = GetIndex(placement.Position);
            _flows[index] = candidate.Flow;
            for (int side = 0; side < 4; side++)
            {
                var direction = (Direction)side;
                if ((candidate.Connections & direction.ToConnection()) == 0) continue;
                int neighborIndex = GetIndex(placement.Position + direction.ToOffset());
                TryAddPort(_connections[neighborIndex], _flows[neighborIndex], direction.Opposite(),
                    Opposite(candidate.Flow.GetPort(direction)), out ConveyorFlow neighborFlow);
                Connect(index, neighborIndex, direction, candidate.Flow, neighborFlow);
            }
        }

        public bool CanStartPath(GridPos position)
        {
            if (!TryGetFlow(position, out ConveyorFlow flow)) return false;
            return (GetConnections(position) & flow.OutputSide.ToConnection()) == 0;
        }

        public bool TryPredictPath(GridPos position, Direction facing, GridPos? previous, out ConveyorPlacementCandidate candidate)
        {
            candidate = new ConveyorPlacementCandidate(position, ConveyorConnections.None, ConveyorFlow.Straight(facing));
            if (!_map.IsInside(position) || _map.TryGet(position, out _)) return false;
            if (!previous.HasValue) return true;
            if (!_map.IsInside(previous.Value) || !TryGetDirection(position, previous.Value, out Direction side)) return false;
            int neighborIndex = GetIndex(previous.Value);
            if (_placementOrders[neighborIndex] == 0
                || !TryPlanLink(ConveyorConnections.None, candidate.Flow, side, neighborIndex, ConveyorPortState.In,
                    out ConveyorFlow flow, out _)) return false;
            candidate = new ConveyorPlacementCandidate(position, side.ToConnection(), flow);
            return true;
        }

        internal bool TryConnectPath(GridPos from, GridPos to)
        {
            if (!TryGetFlow(from, out ConveyorFlow fromFlow) || !TryGetFlow(to, out ConveyorFlow toFlow)
                || !TryGetDirection(from, to, out Direction side)) return false;
            int index = GetIndex(from);
            int neighborIndex = GetIndex(to);
            if ((_connections[index] & side.ToConnection()) != 0)
                return fromFlow.GetPort(side) == ConveyorPortState.Out;
            if (_connections[neighborIndex] == ConveyorConnections.None
                && toFlow.GetPort(side.Opposite()) == ConveyorPortState.Out) return false;
            if (!TryPlanLink(_connections[index], fromFlow, side, neighborIndex, ConveyorPortState.Out,
                out ConveyorFlow flow, out ConveyorFlow neighborFlow)) return false;
            Connect(index, neighborIndex, side, flow, neighborFlow);
            return true;
        }

        private static bool TryGetDirection(GridPos from, GridPos to, out Direction direction)
        {
            for (int side = 0; side < 4; side++)
                if (from + ((Direction)side).ToOffset() == to) { direction = (Direction)side; return true; }
            direction = default;
            return false;
        }

        internal void PublishChanges()
        {
            int count = _changedCount;
            _changedCount = 0;
            for (int changed = 0; changed < count; changed++)
            {
                int index = _changedIndices[changed];
                _isChanged[index] = false;
                _events.RaiseConveyorConnectionsChanged(ToPosition(index));
            }
        }

        private void FillConnections(GridPos position)
        {
            int index = GetIndex(position);
            while (_connections[index].Count() < ConveyorConnectionRules.MaxConnections
                && TryFindCandidate(position, _connections[index], _flows[index], out Direction direction,
                    out int neighborIndex, out ConveyorFlow currentFlow, out ConveyorFlow neighborFlow))
            {
                Connect(index, neighborIndex, direction, currentFlow, neighborFlow);
            }
        }

        private bool TryFindCandidate(GridPos position, ConveyorConnections existing, ConveyorFlow flow,
            out Direction direction, out int neighborIndex, out ConveyorFlow currentFlow, out ConveyorFlow neighborFlow)
        {
            direction = Direction.Up;
            neighborIndex = -1;
            currentFlow = flow;
            neighborFlow = default;
            ulong oldestOrder = ulong.MaxValue;
            for (int side = 0; side < 4; side++)
            {
                var candidateDirection = (Direction)side;
                if ((existing & candidateDirection.ToConnection()) != 0) continue;
                GridPos neighbor = position + candidateDirection.ToOffset();
                if (!_map.IsInside(neighbor)) continue;
                int candidateIndex = GetIndex(neighbor);
                ulong order = _placementOrders[candidateIndex];
                if (order == 0 || order >= oldestOrder
                    || _connections[candidateIndex].Count() >= ConveyorConnectionRules.MaxConnections) continue;
                if (!TryPlanLink(existing, flow, candidateDirection, candidateIndex,
                    ConveyorPortState.None, out ConveyorFlow plannedCurrent, out ConveyorFlow plannedNeighbor)) continue;
                oldestOrder = order;
                direction = candidateDirection;
                neighborIndex = candidateIndex;
                currentFlow = plannedCurrent;
                neighborFlow = plannedNeighbor;
            }
            return neighborIndex >= 0;
        }

        internal void HandleRotated(GridPos position, Direction facing)
        {
            int index = GetIndex(position);
            if (_placementOrders[index] == 0 || _connections[index] != ConveyorConnections.None) return;
            _flows[index] = ConveyorFlow.Straight(facing);
            MarkChanged(index);
        }

        private bool TryPlanLink(ConveyorConnections mask, ConveyorFlow flow, Direction side,
            int neighborIndex, ConveyorPortState requiredPort, out ConveyorFlow currentFlow, out ConveyorFlow neighborFlow)
        {
            currentFlow = flow;
            neighborFlow = _flows[neighborIndex];
            ConveyorConnections neighborMask = _connections[neighborIndex];
            if (mask.Count() >= ConveyorConnectionRules.MaxConnections || neighborMask.Count() >= ConveyorConnectionRules.MaxConnections)
                return false;
            ConveyorPortState port = requiredPort;
            if (port == ConveyorPortState.None)
            {
                if (mask != ConveyorConnections.None) port = FreePort(mask, flow);
                else if (neighborMask != ConveyorConnections.None) port = Opposite(FreePort(neighborMask, neighborFlow));
                else
                {
                    // 고립된 기존 벨트도 해당 쪽의 입구·출구를 이미 지정했다면 먼저 유지한다.
                    port = Opposite(neighborFlow.GetPort(side.Opposite()));
                    if (port == ConveyorPortState.None) port = flow.GetPort(side);
                    if (port == ConveyorPortState.None) port = ConveyorPortState.In;
                }
            }
            return TryAddPort(mask, flow, side, port, out currentFlow)
                && TryAddPort(neighborMask, neighborFlow, side.Opposite(), Opposite(port), out neighborFlow);
        }

        private static bool TryAddPort(ConveyorConnections mask, ConveyorFlow flow, Direction side,
            ConveyorPortState port, out ConveyorFlow result)
        {
            result = flow;
            if (mask == ConveyorConnections.None)
            {
                result = port == ConveyorPortState.In ? ConveyorFlow.Straight(side.Opposite()) : ConveyorFlow.Straight(side);
                return true;
            }
            if (FreePort(mask, flow) != port) return false;
            result = port == ConveyorPortState.In ? new ConveyorFlow(side, flow.OutputSide) : new ConveyorFlow(flow.InputSide, side);
            return true;
        }

        private static ConveyorPortState FreePort(ConveyorConnections mask, ConveyorFlow flow)
            => (mask & flow.InputSide.ToConnection()) != 0 ? ConveyorPortState.Out : ConveyorPortState.In;

        private static ConveyorPortState Opposite(ConveyorPortState port)
            => port == ConveyorPortState.In ? ConveyorPortState.Out : port == ConveyorPortState.Out ? ConveyorPortState.In : ConveyorPortState.None;

        private void Connect(int index, int neighborIndex, Direction direction, ConveyorFlow flow, ConveyorFlow neighborFlow)
        {
            _connections[index] |= direction.ToConnection();
            _connections[neighborIndex] |= direction.Opposite().ToConnection();
            _flows[index] = flow;
            _flows[neighborIndex] = neighborFlow;
            MarkChanged(index);
            MarkChanged(neighborIndex);
        }

        private void NormalizeEndpoint(int index)
        {
            ConveyorConnections mask = _connections[index];
            ConveyorFlow flow = _flows[index];
            if (mask == ConveyorConnections.None) _flows[index] = ConveyorFlow.Straight(flow.OutputSide);
            else if (mask.Count() == 1)
                _flows[index] = (mask & flow.InputSide.ToConnection()) != 0
                    ? ConveyorFlow.Straight(flow.InputSide.Opposite()) : ConveyorFlow.Straight(flow.OutputSide);
        }

        private void MarkChanged(int index)
        {
            if (_isChanged[index]) return;
            _isChanged[index] = true;
            _changedIndices[_changedCount++] = index;
        }

        private int GetIndex(GridPos position) => position.Y * _map.Width + position.X;
        private GridPos ToPosition(int index) => new GridPos(index % _map.Width, index / _map.Width);
    }
}
