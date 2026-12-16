using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 첫 버튼의 동작을 고정하고 커서 선분이 통과하는 칸을 처리한다.
    /// 벨트는 이동별 변경 내역을 저장하며 철거는 방문 세대 배열로 중복 시도를 막는다.
    /// </summary>
    public sealed class GridPlacementStroke
    {
        private const double CornerTolerance = 1e-10;
        private const double CellCenterInset = 0.2;
        private readonly GridPlacementService _service;
        private readonly bool _connectExistingOnlyAtEndpoints;
        private readonly List<(GridPos Position, Direction? Entry, Dictionary<GridPos, ConveyorConnectionService.DragTile?> Undo)> _dragSteps;
        private GridPos? _lastDragVisit;
        private readonly PlacementService _placement;
        private FacilitySpec _beltSpec;
        private string _removeType;
        private readonly int[] _visitedGenerations;
        private readonly int _width;
        private readonly int _height;
        private int _generation;
        private bool _hasPreviousPoint;
        private double _previousX;
        private double _previousY;
        private GridPos? _previousConveyor;
        private bool _hasSinglePlacementAttempt;
        private GridPos? _lastDragCell;
        private GridPos? _pendingEndpoint;

        public GridPlacementStroke(GridPlacementService service, bool connectExistingOnlyAtEndpoints = false, bool useImmediateDemoRules = false)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _connectExistingOnlyAtEndpoints = connectExistingOnlyAtEndpoints;
            if (useImmediateDemoRules) _dragSteps = new();
            _width = service.Map.Width;
            _height = service.Map.Height;
            _visitedGenerations = new int[service.Map.Capacity];
        }

        public GridPlacementStroke(PlacementService placement, GridMap grid)
        {
            _dragSteps = new();
            _placement = placement;
            _width = grid.Width;
            _height = grid.Height;
            _visitedGenerations = new int[checked(_width * _height)];
        }

        public GridStrokeAction Action { get; private set; }
        public bool IsActive => Action != GridStrokeAction.None;
        public int AttemptedCount { get; private set; }
        public PlacementCheck LastResult { get; private set; }
        public PlacementCheck? LastFailure { get; private set; }
        public string TileId { get; private set; }
        public Direction PlacementFacing { get; private set; }
        public bool CanDragPlace => TileId == GridTileIds.Conveyor;
        public GridPos? LastPathPosition => _previousConveyor;
        public GridPos? BlockedCell { get; private set; }

        public bool BeginStroke(GridStrokeAction action, double x, double y, Direction facing)
            => BeginStroke(action, x, y, facing, _service?.DefaultTileId ?? GridTileIds.Conveyor);

        public bool BeginConveyorStroke(FacilitySpec spec, double x, double y, Direction facing)
        {
            if (IsActive) return false;
            _beltSpec = spec ?? throw new ArgumentNullException(nameof(spec));
            return BeginStroke(GridStrokeAction.Place, x, y, facing, GridTileIds.Conveyor);
        }

        public bool BeginStroke(GridStrokeAction action, double x, double y, Direction facing, string tileId)
        {
            if (IsActive) return false;
            if (action != GridStrokeAction.Place && action != GridStrokeAction.Remove)
                throw new ArgumentOutOfRangeException(nameof(action));
            if (_generation == int.MaxValue)
            {
                Array.Clear(_visitedGenerations, 0, _visitedGenerations.Length);
                _generation = 0;
            }
            _generation++;
            Action = action;
            TileId = tileId;
            PlacementFacing = facing;
            _previousConveyor = null;
            _lastDragCell = null;
            _pendingEndpoint = null;
            _hasSinglePlacementAttempt = false;
            AttemptedCount = 0;
            LastResult = PlacementCheck.OutOfBounds;
            LastFailure = null;
            BlockedCell = null;
            _removeType = null;
            _placement?.BeginEdit();
            BreakSegment();
            ContinueStroke(x, y, facing, isPress: true);
            return true;
        }

        /// <summary>격자 단위의 실수 좌표. 두 입력 사이 선분을 맵 경계에 잘라 대량의 외부 좌표도 안전하게 처리한다.</summary>
        public int ContinueStroke(double x, double y, Direction facing)
            => ContinueStroke(x, y, facing, isPress: false);

        private int ContinueStroke(double x, double y, Direction facing, bool isPress)
        {
            if (!IsActive) return 0;
            // 최초 클릭 시도가 끝난 비컨베이어 타일은 버튼을 놓을 때까지 추가 배치하지 않는다.
            bool isSinglePlacement = Action == GridStrokeAction.Place && !CanDragPlace;
            if (isSinglePlacement && _hasSinglePlacementAttempt) return 0;
            if (isSinglePlacement) _hasSinglePlacementAttempt = true;
            if (!IsFinite(x) || !IsFinite(y))
            {
                BreakSegment();
                LastResult = PlacementCheck.OutOfBounds;
                return 0;
            }

            if (isSinglePlacement && _service != null)
            {
                PlacementFacing = facing;
                AttemptedCount++;
                LastResult = x < 0d || y < 0d || x >= _width || y >= _height ? PlacementCheck.OutOfBounds
                    : _service.TryPlace(new GridPos((int)Math.Floor(x), (int)Math.Floor(y)), facing, TileId);
                return 1;
            }

            int before = AttemptedCount;
            double fromX = _hasPreviousPoint ? _previousX : x;
            double fromY = _hasPreviousPoint ? _previousY : y;
            _previousX = x;
            _previousY = y;
            _hasPreviousPoint = true;

            double deltaX = x - fromX;
            double deltaY = y - fromY;
            if (!IsFinite(deltaX) || !IsFinite(deltaY))
            {
                BreakSegment();
                LastResult = PlacementCheck.OutOfBounds;
                return 0;
            }
            double enter = 0d;
            double exit = 1d;
            if (!Clip(-deltaX, fromX, ref enter, ref exit) || !Clip(deltaX, _width - fromX, ref enter, ref exit)
                || !Clip(-deltaY, fromY, ref enter, ref exit) || !Clip(deltaY, _height - fromY, ref enter, ref exit))
            {
                LastResult = PlacementCheck.OutOfBounds;
                return 0;
            }

            double startX = Math.Max(0d, Math.Min(_width, fromX + deltaX * enter));
            double startY = Math.Max(0d, Math.Min(_height, fromY + deltaY * enter));
            double endX = Math.Max(0d, Math.Min(_width, fromX + deltaX * exit));
            double endY = Math.Max(0d, Math.Min(_height, fromY + deltaY * exit));
            if ((startX >= _width && endX >= _width) || (startY >= _height && endY >= _height))
            {
                LastResult = PlacementCheck.OutOfBounds;
                return 0;
            }
            WalkSegment(startX, startY, endX, endY, facing, applyAllCells: isPress);
            if (_dragSteps != null && (x < 0 || y < 0 || x >= _width || y >= _height))
                BreakSegment();
            return AttemptedCount - before;
        }

        /// <summary>뷰포트 이탈 등 좌표 연속성이 끊긴 경우. 재진입 위치까지 임의의 선을 연결하지 않는다.</summary>
        public void BreakSegment()
        {
            if (_placement != null && Action == GridStrokeAction.Place && _previousConveyor.HasValue)
            {
                // UI 또는 맵 밖을 거쳐 다른 지점에서 새 경로를 만들지 않는다.
                BlockedCell ??= _previousConveyor;
                _hasPreviousPoint = false;
                return;
            }
            _dragSteps?.Clear();
            _lastDragVisit = null;
            _hasPreviousPoint = false;
            _previousConveyor = null;
            _pendingEndpoint = null;
        }

        public PlacementCheck ConnectDragEndpoint(GridPos releasedCell)
        {
            if (TryGetDragConnection(releasedCell, out GridPos from, out GridPos to, out bool reorient))
                Record(_service.TryConnectPath(from, to, reorient));
            _pendingEndpoint = null;
            return LastResult;
        }

        public bool TryPreviewDragConnection(GridPos cell, out ConveyorPlacementCandidate source,
            out ConveyorPlacementCandidate target)
        {
            source = default;
            target = default;
            return TryGetDragConnection(cell, out GridPos from, out GridPos to, out bool reorient)
                && _service.Conveyors.TryPreviewPathConnection(from, to, reorient, out source, out target);
        }

        private bool TryGetDragConnection(GridPos releasedCell, out GridPos from, out GridPos to, out bool reorient)
        {
            from = default;
            to = default;
            reorient = false;
            if (!_connectExistingOnlyAtEndpoints || _lastDragCell != releasedCell
                || !(_previousConveyor is GridPos previous)) return false;
            from = previous;
            if (_pendingEndpoint is GridPos endpoint)
            {
                to = endpoint;
                reorient = true;
                return true;
            }
            if (previous == releasedCell
                && _service.Conveyors.TryGetFlow(releasedCell, out ConveyorFlow endFlow)
                && endFlow.OutputSide == PlacementFacing)
            {
                // Allow a one-cell snap only into the open inlet directly ahead of the drag.
                GridPos next = releasedCell + PlacementFacing.ToOffset();
                Direction inlet = PlacementFacing.Opposite();
                if (_service.Conveyors.TryGetFlow(next, out ConveyorFlow nextFlow)
                    && nextFlow.InputSide == inlet && nextFlow.OutputSide == PlacementFacing
                    && (_service.Conveyors.GetConnections(next) & inlet.ToConnection()) == 0)
                {
                    to = next;
                    return true;
                }
            }
            return false;
        }

        public void EndStroke()
        {
            if (!IsActive) return;
            if (Action == GridStrokeAction.Place) _placement?.ConnectNewBelts();
            _placement?.FinishEdit();
            ResetStroke();
        }

        public void CancelStroke()
        {
            if (!IsActive) return;
            _placement?.FinishEdit(cancel: true);
            ResetStroke();
        }

        private void ResetStroke()
        {
            Action = GridStrokeAction.None;
            BlockedCell = null;
            BreakSegment();
        }

        private void WalkSegment(double startX, double startY, double endX, double endY, Direction facing, bool applyAllCells)
        {
            int x = Math.Min(_width - 1, (int)Math.Floor(startX));
            int y = Math.Min(_height - 1, (int)Math.Floor(startY));
            int endCellX = Math.Min(_width - 1, (int)Math.Floor(endX));
            int endCellY = Math.Min(_height - 1, (int)Math.Floor(endY));
            double dx = endX - startX;
            double dy = endY - startY;
            int stepX = Math.Sign(dx);
            int stepY = Math.Sign(dy);
            double incrementX = stepX == 0 ? double.PositiveInfinity : 1d / Math.Abs(dx);
            double incrementY = stepY == 0 ? double.PositiveInfinity : 1d / Math.Abs(dy);
            double nextX = stepX == 0 ? double.PositiveInfinity : ((stepX > 0 ? x + 1d : x) - startX) / dx;
            double nextY = stepY == 0 ? double.PositiveInfinity : ((stepY > 0 ? y + 1d : y) - startY) / dy;

            VisitCell(x, y, facing);
            while (x != endCellX || y != endCellY)
            {
                if (x == endCellX) nextX = double.PositiveInfinity;
                if (y == endCellY) nextY = double.PositiveInfinity;
                int fromX = x;
                int fromY = y;
                bool isConveyorPlacement = Action == GridStrokeAction.Place && TileId == GridTileIds.Conveyor;
                // 컨베이어는 모서리 통과 시에도 상하좌우로 이어지는 경로를 만든다.
                // Resolve interpolated corner ties in reverse order when moving left.
                bool reverseCornerOrder = _dragSteps != null && applyAllCells && isConveyorPlacement && stepX < 0;
                if (reverseCornerOrder && Math.Abs(nextX - nextY) <= CornerTolerance)
                {
                    y += stepY;
                    nextY += incrementY;
                }
                else if (Math.Abs(nextX - nextY) <= CornerTolerance)
                {
                    x += stepX;
                    if ((isConveyorPlacement || _placement != null) && x >= 0 && x < _width)
                    {
                        VisitCell(x, y, stepX > 0 ? Direction.Right : Direction.Left);
                        fromX = x;
                    }
                    y += stepY;
                    nextX += incrementX;
                    nextY += incrementY;
                }
                else if (nextX < nextY)
                {
                    x += stepX;
                    nextX += incrementX;
                }
                else
                {
                    y += stepY;
                    nextY += incrementY;
                }
                if (x < 0 || y < 0 || x >= _width || y >= _height) break;
                Direction placementFacing = !isConveyorPlacement ? facing
                    : x != fromX ? (x > fromX ? Direction.Right : Direction.Left)
                    : y > fromY ? Direction.Up : Direction.Down;
                VisitCell(x, y, placementFacing);
            }

            void VisitCell(int cellX, int cellY, Direction direction)
            {
                if (_dragSteps == null || Action != GridStrokeAction.Place || !CanDragPlace || applyAllCells)
                {
                    ApplyCell(cellX, cellY, direction);
                    return;
                }

                var position = new GridPos(cellX, cellY);
                double enter = 0d;
                double exit = 1d;
                bool reachesCenter = Clip(-dx, startX - (cellX + CellCenterInset), ref enter, ref exit)
                    && Clip(dx, cellX + 1d - CellCenterInset - startX, ref enter, ref exit)
                    && Clip(-dy, startY - (cellY + CellCenterInset), ref enter, ref exit)
                    && Clip(dy, cellY + 1d - CellCenterInset - startY, ref enter, ref exit);
                if (reachesCenter) ApplyCenterVisit(position, direction);
            }
        }

        private void ApplyCell(int x, int y, Direction facing)
        {
            if (BlockedCell.HasValue || LastFailure == PlacementCheck.NotEnoughMoney) return;
            int index = y * _width + x;
            var position = new GridPos(x, y);
            if (Action == GridStrokeAction.Place && CanDragPlace)
            {
                ApplyConveyorCell(position, index, facing);
                return;
            }
            if (_visitedGenerations[index] == _generation)
            {
                if (_previousConveyor.HasValue && _previousConveyor.Value != position) _previousConveyor = null;
                return;
            }
            _visitedGenerations[index] = _generation;
            AttemptedCount++;
            PlacementFacing = facing;
            Record(Action == GridStrokeAction.Place
                ? _service.TryPlace(position, facing, TileId, _previousConveyor)
                : _placement != null ? ToStrokeResult(_placement.TryRemoveMatching(position, ref _removeType)) : _service.TryRemove(position));
        }

        private void ApplyConveyorCell(GridPos position, int index, Direction facing)
        {
            if (_dragSteps != null)
            {
                ApplyDragCell(position, facing);
                return;
            }
            if (_connectExistingOnlyAtEndpoints)
            {
                if (_lastDragCell == position) return;
                GridPos? priorCell = _lastDragCell;
                bool isStart = !_lastDragCell.HasValue;
                _lastDragCell = position;
                if (_pendingEndpoint.HasValue)
                {
                    if (priorCell is GridPos prior
                        && position == prior + facing.ToOffset()
                        && (_service.Conveyors.GetConnections(prior) & facing.ToConnection()) != 0
                        && _service.Conveyors.TryGetFlow(position, out _)) return;
                    _pendingEndpoint = null;
                    _previousConveyor = null;
                }

                if (_service.Conveyors.TryGetFlow(position, out _))
                {
                    // An occupied cell reached mid-drag can only be joined on release.
                    // Continuing past it starts a new section without changing that belt.
                    if (isStart && _service.Conveyors.CanStartPath(position))
                        _previousConveyor = position;
                    else if (_previousConveyor.HasValue)
                        _pendingEndpoint = position;
                    return;
                }
            }

            bool wasVisited = _visitedGenerations[index] == _generation;
            if (_previousConveyor.HasValue && _previousConveyor.Value == position) return;
            bool occupied = _service.Map.TryGet(position, out var existing);
            bool conveyor = occupied && existing.TileId == GridTileIds.Conveyor;
            if (occupied)
            {
                if (!wasVisited) { _visitedGenerations[index] = _generation; AttemptedCount++; }
                if (!conveyor)
                {
                    Record(PlacementCheck.Occupied);
                    _previousConveyor = null;
                    return;
                }
                if (_previousConveyor.HasValue)
                {
                    Record(_service.TryConnectPath(_previousConveyor.Value, position));
                    _previousConveyor = LastResult == PlacementCheck.Ok ? position : (GridPos?)null;
                }
                else if (!wasVisited && _service.Conveyors.CanStartPath(position))
                {
                    LastResult = PlacementCheck.Ok;
                    _previousConveyor = position;
                }
                else if (!wasVisited) Record(PlacementCheck.InvalidConnection);
                return;
            }
            if (wasVisited) { _previousConveyor = null; return; }
            _visitedGenerations[index] = _generation;
            AttemptedCount++;
            PlacementFacing = facing;
            Record(_service.TryPlacePath(position, facing, _previousConveyor));
            _previousConveyor = LastResult == PlacementCheck.Ok ? position : (GridPos?)null;
        }

        private void ApplyCenterVisit(GridPos position, Direction facing)
        {
            if (BlockedCell.HasValue)
            {
                // 장애물이나 잔액 부족 이후에는 마지막 유효 칸으로 돌아와야 재개할 수 있다.
                if (_previousConveyor != position) return;
                BlockedCell = null;
                LastFailure = null;
                _lastDragVisit = position;
                return;
            }
            if (_lastDragVisit == position) return;
            if (_previousConveyor is not GridPos anchor)
            {
                ApplyDragCell(position, facing);
                return;
            }

            // Interpolate between confirmed cells, so edge-only cursor travel cannot add detours.
            WalkSegment(anchor.X + 0.5, anchor.Y + 0.5, position.X + 0.5, position.Y + 0.5,
                facing, applyAllCells: true);
        }

        private void ApplyDragCell(GridPos position, Direction facing)
        {
            if (_lastDragVisit == position || LastFailure == PlacementCheck.NotEnoughMoney) return;
            if (_placement != null && !_placement.IsBuildAllowed)
            {
                Record(PlacementCheck.NotBuildPhase);
                return;
            }
            _lastDragVisit = position;
            int count = _dragSteps.Count;
            AttemptedCount++;
            if (count >= 2 && _dragSteps[count - 2].Position == position)
            {
                var step = _dragSteps[count - 1];
                _dragSteps.RemoveAt(count - 1);
                _previousConveyor = position;
                if (step.Undo != null)
                {
                    if (_placement != null) _placement.UndoDragStep(step.Undo);
                    else _service.ApplyDragTiles(step.Undo);
                }
                LastResult = PlacementCheck.Ok;
                return;
            }

            GridPos? previous = count == 0 ? (GridPos?)null : _dragSteps[count - 1].Position;
            Direction? entry = count == 0 ? null : _dragSteps[count - 1].Entry;
            // Only a newly created merge can become a crossing on the next step.
            if (count > 0 && entry.HasValue)
            {
                var last = _dragSteps[count - 1];
                var links = _placement?.Conveyors ?? _service.Conveyors;
                if (!links.GetCrossingFlow(last.Position).HasValue &&
                    (last.Undo == null || !last.Undo.TryGetValue(last.Position, out var original)
                        || original?.Links.GetShape() != ConveyorShape.Straight))
                    entry = null;
            }
            PlacementFacing = facing;
            Dictionary<GridPos, ConveyorConnectionService.DragTile?> undo;
            if (_placement != null && previous is GridPos from
                && _placement.Conveyors.TryGetInboundOutlet(from, out var outlet) && facing != outlet)
            {
                Record(PlacementCheck.InvalidConnection);
                BlockedCell = position;
                return;
            }
            Record(_placement != null
                ? _placement.TryDragStep(_beltSpec, position, facing, previous, entry, out undo)
                : _service.TryApplyDragStep(position, facing, previous, entry, out undo));
            if (LastResult != PlacementCheck.Ok)
            {
                if (_placement != null) BlockedCell = position;
                else
                {
                    _dragSteps.Clear();
                    _previousConveyor = null;
                }
                return;
            }

            _previousConveyor = position;
            _dragSteps.Add((position, previous.HasValue ? facing.Opposite() : (Direction?)null, undo));
        }

        private void Record(PlacementCheck result)
        {
            LastResult = result;
            if (result != PlacementCheck.Ok && result != PlacementCheck.Empty) LastFailure = result;
        }

        internal static PlacementCheck ToStrokeResult(BuildCheck result) => result switch
        {
            BuildCheck.Ok => PlacementCheck.Ok,
            BuildCheck.Empty => PlacementCheck.Empty,
            BuildCheck.NotBuildPhase => PlacementCheck.NotBuildPhase,
            BuildCheck.OutOfBounds => PlacementCheck.OutOfBounds,
            BuildCheck.Occupied => PlacementCheck.Occupied,
            BuildCheck.Blocked => PlacementCheck.Blocked,
            BuildCheck.Locked => PlacementCheck.Locked,
            BuildCheck.NotEnoughMoney => PlacementCheck.NotEnoughMoney,
            BuildCheck.NotRemovable => PlacementCheck.NotRemovable,
            _ => PlacementCheck.InvalidConnection,
        };

        private static bool Clip(double direction, double distance, ref double enter, ref double exit)
        {
            if (direction == 0d) return distance >= 0d;
            double t = distance / direction;
            if (direction < 0d)
            {
                if (t > exit) return false;
                enter = Math.Max(enter, t);
            }
            else
            {
                if (t < enter) return false;
                exit = Math.Min(exit, t);
            }
            return true;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
