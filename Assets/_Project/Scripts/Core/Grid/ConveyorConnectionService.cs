using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 기존 연결을 유지하면서 빈 연결 자리만 채운다. 모든 연결은 두 칸에 함께 기록한다.
    /// 배열은 세션 생성 시 한 번 확보하며 배치·삭제·미리보기에서 새 컬렉션을 만들지 않는다.
    /// </summary>
    public sealed partial class ConveyorConnectionService
    {
        private readonly int _width;
        private readonly int _height;
        private readonly Func<GridPos, bool> _isOccupied;
        private readonly GridMap _gameMap;
        private readonly bool _allowMerge;
        private readonly GameEvents _events;
        private readonly ConveyorConnections[] _connections;
        private readonly ConveyorFlow[] _flows;
        private readonly ConveyorFlow?[] _crossings;
        private readonly ulong[] _placementOrders;
        private readonly bool[] _isChanged;
        private readonly int[] _changedIndices;
        public const int MaxPlacementCandidates = 45;
        private ulong _nextOrder;
        private int _changedCount;

        internal ConveyorConnectionService(GridPlacementMap map, GameEvents events, bool allowMerge = false)
            : this(map.Width, map.Height, position => map.TryGet(position, out _), events, allowMerge) { }

        internal ConveyorConnectionService(GridMap map, GameEvents events)
            : this(map.Width, map.Height, position => !map.IsFree(position), events, true)
        {
            _gameMap = map;
        }

        private ConveyorConnectionService(int width, int height, Func<GridPos, bool> isOccupied, GameEvents events, bool allowMerge)
        {
            _width = width;
            _height = height;
            _isOccupied = isOccupied;
            _allowMerge = allowMerge;
            _events = events ?? throw new ArgumentNullException(nameof(events));
            int capacity = checked(width * height);
            _connections = new ConveyorConnections[capacity];
            _flows = new ConveyorFlow[capacity];
            _crossings = new ConveyorFlow?[capacity];
            _placementOrders = new ulong[capacity];
            _isChanged = new bool[capacity];
            _changedIndices = new int[capacity];
        }

        public ConveyorConnections GetConnections(GridPos position)
            => IsInside(position) ? _connections[GetIndex(position)] : ConveyorConnections.None;

        /// <summary>해당 칸에 배치된 컨베이어의 입구·출구를 읽는다.</summary>
        public bool TryGetFlow(GridPos position, out ConveyorFlow flow)
        {
            flow = default;
            if (!IsInside(position) || _placementOrders[GetIndex(position)] == 0) return false;
            flow = _flows[GetIndex(position)];
            return true;
        }

        public ConveyorFlow? GetCrossingFlow(GridPos position)
            => IsInside(position) ? _crossings[GetIndex(position)] : null;

        internal void SetDragTile(GridPos position, ConveyorFlow? flow, ConveyorConnections links, ConveyorFlow? crossing)
        {
            int index = GetIndex(position);
            if (!flow.HasValue) _placementOrders[index] = 0;
            else if (_placementOrders[index] == 0) _placementOrders[index] = ++_nextOrder;
            _flows[index] = flow.GetValueOrDefault();
            _connections[index] = links;
            _crossings[index] = crossing;
            MarkChanged(index);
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
            flow = InitialFlow(position, facing);
            if (!IsInside(position)) return;
            if (_isOccupied(position))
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
            Register(placement.Position, ConveyorFlow.Straight(placement.Facing), ConveyorConnections.None);
            // 같은 드래그에서 직전에 새로 배치한 칸의 출구를 먼저 잇는다.
            if (previousInStroke.HasValue && IsInside(previousInStroke.Value))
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

        internal void Register(GridPos position, ConveyorFlow flow, ConveyorConnections connections)
        {
            int index = GetIndex(position);
            _placementOrders[index] = ++_nextOrder;
            _connections[index] = connections;
            _flows[index] = flow;
            MarkChanged(index);
        }

        internal void HandleRemoved(GridPos position)
        {
            int index = GetIndex(position);
            if (_placementOrders[index] == 0) return;
            ConveyorConnections previous = _connections[index];
            _connections[index] = ConveyorConnections.None;
            _placementOrders[index] = 0;
            _flows[index] = default;
            _crossings[index] = null;
            MarkChanged(index);
            for (int side = 0; side < 4; side++)
            {
                var direction = (Direction)side;
                if ((previous & direction.ToConnection()) == 0) continue;
                GridPos neighbor = position + direction.ToOffset();
                int neighborIndex = GetIndex(neighbor);
                _connections[neighborIndex] &= ~direction.Opposite().ToConnection();
                if (_crossings[neighborIndex].HasValue)
                    ReduceCrossing(neighbor, direction.Opposite());
                else NormalizeEndpoint(neighborIndex);
                MarkChanged(neighborIndex);
            }
            // 끊어진 자리에는 새 연결을 자동 추가하지 않는다. 다음 명시적 배치나 경로로만 연결한다.
        }

        public int GetPlacementCandidates(GridPos position, Direction facing, ConveyorPlacementCandidate[] buffer)
        {
            if (buffer == null || buffer.Length < MaxPlacementCandidates) throw new ArgumentException("후보 버퍼 크기가 부족합니다.", nameof(buffer));
            if (!IsInside(position) || _isOccupied(position)) return 0;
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
                    var flow = role == 0 ? InitialFlow(position, direction) : ConveyorFlow.Straight(direction.Opposite());
                    var candidate = new ConveyorPlacementCandidate(position, direction.ToConnection(), flow);
                    if (IsCandidateValid(candidate)) buffer[count++] = candidate;
                }
            if (_allowMerge)
                for (int output = 0; output < 4; output++)
                    for (int first = 0; first < 4; first++)
                        for (int second = first + 1; second < 4; second++)
                        {
                            if (first == output || second == output) continue;
                            var flow = new ConveyorFlow((Direction)first, (Direction)output, (Direction)second);
                            var inputs = flow.InputSide.ToConnection() | flow.SecondaryInputSide.Value.ToConnection();
                            var candidate = new ConveyorPlacementCandidate(position, inputs | flow.OutputSide.ToConnection(), flow);
                            if (IsCandidateValid(candidate)) buffer[count++] = candidate;
                            candidate = new ConveyorPlacementCandidate(position, inputs, flow);
                            if (IsCandidateValid(candidate)) buffer[count++] = candidate;
                        }
            buffer[count++] = new ConveyorPlacementCandidate(position, ConveyorConnections.None, InitialFlow(position, facing));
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
            if (!IsInside(candidate.Position) || _isOccupied(candidate.Position)) return false;
            ConveyorConnections mask = candidate.Connections;
            ConveyorFlow flow = candidate.Flow;
            ConveyorConnections connectedPorts = IncludeInboundPort(candidate.Position, mask, flow);
            if (flow.InputSide == flow.OutputSide || flow.InputSide < Direction.Up || flow.InputSide > Direction.Left
                || flow.OutputSide < Direction.Up || flow.OutputSide > Direction.Left || ((byte)mask & ~15) != 0
                || mask.Count() > (_allowMerge ? 3 : ConveyorConnectionRules.MaxConnections)) return false;
            if (flow.SecondaryInputSide.HasValue && (!_allowMerge
                || (connectedPorts & flow.InputSide.ToConnection()) == 0
                || (connectedPorts & flow.SecondaryInputSide.Value.ToConnection()) == 0)) return false;
            if (connectedPorts.Count() < 2 && flow.InputSide != flow.OutputSide.Opposite()
                && !HasSourceOutlet(candidate.Position, flow.InputSide)) return false;
            for (int side = 0; side < 4; side++)
            {
                var direction = (Direction)side;
                if ((mask & direction.ToConnection()) == 0) continue;
                GridPos neighbor = candidate.Position + direction.ToOffset();
                if (!IsInside(neighbor)) return false;
                int neighborIndex = GetIndex(neighbor);
                ConveyorPortState port = flow.GetPort(direction);
                ConveyorPortState neighborPort = _flows[neighborIndex].GetPort(direction.Opposite());
                if (port == ConveyorPortState.None || _placementOrders[neighborIndex] == 0
                    || (_connections[neighborIndex] == ConveyorConnections.None && neighborPort == port)
                    || !TryAddPort(neighbor, _connections[neighborIndex], _flows[neighborIndex], direction.Opposite(), Opposite(port), out _)) return false;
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
                var neighbor = placement.Position + direction.ToOffset();
                int neighborIndex = GetIndex(neighbor);
                TryAddPort(neighbor, _connections[neighborIndex], _flows[neighborIndex], direction.Opposite(),
                    Opposite(candidate.Flow.GetPort(direction)), out ConveyorFlow neighborFlow);
                Connect(index, neighborIndex, direction, candidate.Flow, neighborFlow);
            }
        }

        public bool CanStartPath(GridPos position)
        {
            if (IsHashJunction(position)) return true;
            if (TryGetInboundOutlet(position, out var outlet)) return IsInside(position + outlet.ToOffset());
            if (!TryGetFlow(position, out ConveyorFlow flow)) return false;
            return (GetConnections(position) & flow.OutputSide.ToConnection()) == 0;
        }

        public bool TryPredictPath(GridPos position, Direction facing, GridPos? previous, out ConveyorPlacementCandidate candidate)
        {
            candidate = new ConveyorPlacementCandidate(position, ConveyorConnections.None, InitialFlow(position, facing));
            if (!IsInside(position) || _isOccupied(position)) return false;
            if (!previous.HasValue) return true;
            if (!IsInside(previous.Value) || !TryGetDirection(position, previous.Value, out Direction side)) return false;
            if (IsFacilitySource(previous.Value))
            {
                var outlet = side.Opposite();
                if (!HasSourceOutlet(position, side)) return false;
                var flowFromInbound = new ConveyorFlow(side, facing == side ? outlet : facing);
                candidate = new ConveyorPlacementCandidate(position, ConveyorConnections.None, flowFromInbound);
                return true;
            }
            int neighborIndex = GetIndex(previous.Value);
            if (_placementOrders[neighborIndex] == 0
                || !TryPlanLink(ConveyorConnections.None, candidate.Flow, side, neighborIndex, ConveyorPortState.In,
                    out ConveyorFlow flow, out _)) return false;
            candidate = new ConveyorPlacementCandidate(position, side.ToConnection(), flow);
            return true;
        }

        internal bool TryConnectPath(GridPos from, GridPos to, bool allowReorientingTarget = false)
            => TryConnectPath(from, to, allowReorientingTarget, true, out _, out _);

        internal bool TryPreviewPathConnection(GridPos from, GridPos to, bool allowReorientingTarget,
            out ConveyorPlacementCandidate source, out ConveyorPlacementCandidate target)
            => TryConnectPath(from, to, allowReorientingTarget, false, out source, out target);

        private bool TryConnectPath(GridPos from, GridPos to, bool allowReorientingTarget, bool commit,
            out ConveyorPlacementCandidate source, out ConveyorPlacementCandidate target)
        {
            source = default;
            target = default;
            if (IsFacilitySource(from))
                return commit && TryGetDirection(to, from, out var inlet) && HasSourceOutlet(to, inlet)
                    && TryGetFlow(to, out var receivingFlow) && receivingFlow.GetPort(inlet) == ConveyorPortState.In;

            if (!TryGetFlow(from, out ConveyorFlow fromFlow) || !TryGetFlow(to, out ConveyorFlow toFlow)
                || !TryGetDirection(from, to, out Direction side)) return false;
            int index = GetIndex(from);
            int neighborIndex = GetIndex(to);
            if ((_connections[index] & side.ToConnection()) != 0)
                return commit && fromFlow.GetPort(side) == ConveyorPortState.Out;
            if (!allowReorientingTarget && _connections[neighborIndex] == ConveyorConnections.None
                && toFlow.GetPort(side.Opposite()) == ConveyorPortState.Out) return false;
            if (!TryPlanLink(_connections[index], fromFlow, side, neighborIndex, ConveyorPortState.Out,
                out ConveyorFlow flow, out ConveyorFlow neighborFlow))
            {
                if (!allowReorientingTarget
                    || !TryAddPort(from, _connections[index], fromFlow, side, ConveyorPortState.Out, out flow)
                    || !TryReverseStraightRun(to, side, commit)) return false;
                neighborFlow = ConveyorFlow.Straight(side);
            }
            source = new ConveyorPlacementCandidate(from, _connections[index] | side.ToConnection(), flow);
            target = new ConveyorPlacementCandidate(to, _connections[neighborIndex] | side.Opposite().ToConnection(), neighborFlow);
            if (commit) Connect(index, neighborIndex, side, flow, neighborFlow);
            return true;
        }

        private bool TryReverseStraightRun(GridPos first, Direction newOutput, bool commit)
        {
            Direction oldOutput = newOutput.Opposite();
            ConveyorConnections forward = newOutput.ToConnection();
            ConveyorConnections backward = oldOutput.ToConnection();
            GridPos current = first;
            while (true)
            {
                if (!TryGetFlow(current, out ConveyorFlow flow) || flow.OutputSide != oldOutput
                    || flow.InputSide != newOutput || flow.SecondaryInputSide.HasValue) return false;
                var expected = current == first ? forward : forward | backward;
                ConveyorConnections mask = GetConnections(current);
                if (current != first && mask == backward) break;
                if (mask != expected) return false;
                current += newOutput.ToOffset();
            }

            if (!commit) return true;
            for (GridPos cell = first; ; cell += newOutput.ToOffset())
            {
                int index = GetIndex(cell);
                _flows[index] = ConveyorFlow.Straight(newOutput);
                MarkChanged(index);
                if (cell == current) break;
            }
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
                if (!IsInside(neighbor)) continue;
                int candidateIndex = GetIndex(neighbor);
                ulong order = _placementOrders[candidateIndex];
                if (order == 0 || order >= oldestOrder
                    || (!_allowMerge && _connections[candidateIndex].Count() >= ConveyorConnectionRules.MaxConnections)) continue;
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
            _flows[index] = InitialFlow(position, facing);
            MarkChanged(index);
        }

        private bool TryPlanLink(ConveyorConnections mask, ConveyorFlow flow, Direction side,
            int neighborIndex, ConveyorPortState requiredPort, out ConveyorFlow currentFlow, out ConveyorFlow neighborFlow)
        {
            currentFlow = flow;
            neighborFlow = _flows[neighborIndex];
            ConveyorConnections neighborMask = _connections[neighborIndex];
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
            var neighbor = ToPosition(neighborIndex);
            return TryAddPort(neighbor + side.Opposite().ToOffset(), mask, flow, side, port, out currentFlow)
                && TryAddPort(neighbor, neighborMask, neighborFlow, side.Opposite(), Opposite(port), out neighborFlow);
        }

        private bool TryAddPort(GridPos position, ConveyorConnections mask, ConveyorFlow flow, Direction side,
            ConveyorPortState port, out ConveyorFlow result)
        {
            result = flow;
            // 입고구는 벨트 링크 배열에 들어가지 않지만, 이미 연결된 입력이므로 재사용할 수 없다.
            mask = IncludeInboundPort(position, mask, flow);
            if (mask == ConveyorConnections.None)
            {
                result = port == ConveyorPortState.In ? ConveyorFlow.Straight(side.Opposite()) : ConveyorFlow.Straight(side);
                return true;
            }
            if ((mask & side.ToConnection()) != 0) return false;
            bool outputConnected = (mask & flow.OutputSide.ToConnection()) != 0;
            bool inputConnected = (mask & flow.InputSide.ToConnection()) != 0;
            if (port == ConveyorPortState.Out && !outputConnected)
            {
                result = new ConveyorFlow(flow.InputSide, side, flow.SecondaryInputSide);
                return true;
            }
            if (port != ConveyorPortState.In) return false;
            if (!inputConnected)
            {
                result = new ConveyorFlow(side, flow.OutputSide);
                return true;
            }
            if (!_allowMerge || flow.SecondaryInputSide.HasValue || side == flow.OutputSide) return false;
            result = new ConveyorFlow(flow.InputSide, flow.OutputSide, side);
            return true;
        }

        private static ConveyorPortState FreePort(ConveyorConnections mask, ConveyorFlow flow)
            => (mask & flow.InputSide.ToConnection()) != 0 ? ConveyorPortState.Out : ConveyorPortState.In;

        // 설비 포트는 모델에만 반영한다. 벨트 간 링크와 물류 이동 규칙은 바꾸지 않는다.
        public ConveyorConnections GetVisualConnections(BeltFacility belt)
        {
            var flow = belt.Flow;
            if (!belt.UsesPorts) return flow.InputSide.ToConnection() | flow.OutputSide.ToConnection();
            return GetVisualConnections(belt.Position, belt.Connections, flow);
        }

        public ConveyorConnections GetVisualConnections(GridPos position, ConveyorConnections links, ConveyorFlow flow)
        {
            var ports = IncludeInboundPort(position, links, flow);
            var output = flow.OutputSide;
            var receiver = _gameMap?.Get(position + output.ToOffset());
            // 창고는 점유한 어느 칸에서든 받을 수 있다. 일시적인 만재 상태는 연결에 영향이 없다.
            if (receiver is StorageFacility || receiver is JunctionFacility
                || receiver is HashSorterFacility hash && hash.Facing == output && hash.Entrance == position + output.ToOffset()
                || receiver is SplitterFacility splitter && splitter.Facing == output
                || receiver is RoutingSorterFacility sorter && sorter.GetRoute(output.Opposite()) == 0)
                ports |= output.ToConnection();

            if (HasTransportOutlet(position, flow.InputSide)) ports |= flow.InputSide.ToConnection();
            if (flow.SecondaryInputSide is Direction second && HasTransportOutlet(position, second))
                ports |= second.ToConnection();
            return ports;
        }

        private bool HasTransportOutlet(GridPos position, Direction input)
        {
            var cell = position + input.ToOffset();
            var exitSide = input.Opposite();
            if (_gameMap?.Get(cell) is not TransportFacility sender || sender is BeltFacility
                || sender.EdgeCell(exitSide) != cell) return false;
            if (sender is JunctionFacility) return true;
            if (sender is RoutingSorterFacility sorter) return sorter.GetRoute(exitSide) != 0;
            if (sender is SplitterFacility splitter)
                foreach (var exit in splitter.Exits)
                    if (exit.ToWorld(splitter.Facing) == exitSide) return true;
            return false;
        }

        public ConveyorConnections IncludeInboundPort(GridPos position, ConveyorConnections connections, ConveyorFlow flow)
        {
            if (HasSourceOutlet(position, flow.InputSide)) connections |= flow.InputSide.ToConnection();
            if (flow.SecondaryInputSide is Direction secondary && HasSourceOutlet(position, secondary))
                connections |= secondary.ToConnection();
            return connections;
        }

        public bool TryGetInboundOutlet(GridPos position, out Direction outlet)
        {
            if (_gameMap?.Get(position) is InboundFacility inbound && position == inbound.EdgeCell(inbound.Facing))
            {
                outlet = inbound.Facing;
                return true;
            }
            outlet = default;
            return false;
        }

        // 미리보기와 설치 확정이 같은 규칙을 쓴다. 기존 벨트의 방향과 교차 경로는 바꾸지 않는다.
        public ConveyorPlacementCandidate PreviewBelt(GridPos position, Direction facing)
        {
            var flow = InitialFlow(position, facing);
            return new ConveyorPlacementCandidate(position, CompatibleLinks(position, flow), flow);
        }

        private ConveyorConnections CompatibleLinks(GridPos position, ConveyorFlow flow)
        {
            var links = ConveyorConnections.None;
            foreach (var side in DirectionExtensions.All)
            {
                var port = flow.GetPort(side);
                if (port == ConveyorPortState.None) continue;
                var next = position + side.ToOffset();
                if (TryGetFlow(next, out var other) && !GetCrossingFlow(next).HasValue &&
                    other.GetPort(side.Opposite()) == Opposite(port))
                    links |= side.ToConnection();
            }
            return links;
        }

        internal void LinkMatchingPorts(GridPos position)
        {
            if (!TryGetFlow(position, out var flow) || GetCrossingFlow(position).HasValue) return;
            var current = GetConnections(position);
            var open = CompatibleLinks(position, flow) & ~current;
            // 첫 칸을 놓은 뒤 도구 방향과 다르게 드래그했으면 뒤쪽 직선의 출구도 살핀다.
            // 입고구 연결과 이미 맞는 입력이 우선이고, 기존 레일은 회전시키지 않는다.
            if (current == flow.OutputSide.ToConnection() && open == ConveyorConnections.None &&
                !flow.SecondaryInputSide.HasValue && !HasSourceOutlet(position, flow.InputSide))
            {
                var straight = ConveyorFlow.Straight(flow.OutputSide);
                open = CompatibleLinks(position, straight) & ~current;
                if (open != ConveyorConnections.None) flow = straight;
            }
            foreach (var side in DirectionExtensions.All)
            {
                if ((open & side.ToConnection()) == 0) continue;
                int neighbor = GetIndex(position + side.ToOffset());
                Connect(GetIndex(position), neighbor, side, flow, _flows[neighbor]);
            }
        }

        private ConveyorFlow InitialFlow(GridPos position, Direction facing)
        {
            if (_gameMap != null)
                for (int i = 0; i < 4; i++)
                {
                    var side = (Direction)i;
                    if (HasSourceOutlet(position, side) || HasSorterOutlet(position, side, facing))
                        return new ConveyorFlow(side, facing == side ? side.Opposite() : facing);
                }
            return ConveyorFlow.Straight(facing);
        }

        // 분류기 출구 쪽에 붙여 놓은 벨트는 분류기에서 받는다(입고구 출구와 같은 대우).
        //  - 분류 교차로: 방향 설정은 보통 벨트를 다 그린 뒤에 하므로, 분류기 쪽으로 들어가는 방향만 아니면 출구로 본다.
        //  - 분배기: 출구가 고정이라 실제 출구일 때만.
        // 교차로(junction)는 받는 쪽도 될 수 있어 빼고, 플레이어가 그린 방향을 따른다.
        private bool HasSorterOutlet(GridPos position, Direction side, Direction facing)
        {
            var neighbor = _gameMap?.Get(position + side.ToOffset());
            if (neighbor is RoutingSorterFacility) return facing != side;
            return neighbor is SplitterFacility && HasTransportOutlet(position, side);
        }

        private bool IsHashJunction(GridPos cell)
            => _gameMap?.Get(cell) is HashSorterFacility hash && hash.Junction == cell;

        internal bool IsFacilitySource(GridPos cell)
            => TryGetInboundOutlet(cell, out _) || IsHashJunction(cell);

        private bool HasSourceOutlet(GridPos position, Direction side)
        {
            var cell = position + side.ToOffset();
            if (_gameMap?.Get(cell) is HashSorterFacility hash)
                return hash.HasOutlet(cell, side.Opposite());
            return TryGetInboundOutlet(cell, out var outlet) && outlet == side.Opposite();
        }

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
            if (_allowMerge)
            {
                if (flow.SecondaryInputSide is Direction secondary)
                {
                    var connectedPorts = IncludeInboundPort(ToPosition(index), mask, flow);
                    bool primaryConnected = (connectedPorts & flow.InputSide.ToConnection()) != 0;
                    bool secondaryConnected = (connectedPorts & secondary.ToConnection()) != 0;
                    if (!primaryConnected || !secondaryConnected)
                        _flows[index] = new ConveyorFlow(primaryConnected ? flow.InputSide : secondary, flow.OutputSide);
                }
                return;
            }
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

        private bool IsInside(GridPos position)
            => position.X >= 0 && position.X < _width && position.Y >= 0 && position.Y < _height;

        private int GetIndex(GridPos position) => position.Y * _width + position.X;
        private GridPos ToPosition(int index) => new GridPos(index % _width, index / _width);
    }
}
