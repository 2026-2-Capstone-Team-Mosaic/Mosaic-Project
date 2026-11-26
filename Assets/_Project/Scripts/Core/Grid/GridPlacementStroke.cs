using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 첫 버튼의 동작을 고정하고 커서 선분이 통과하는 칸을 처리한다.
    /// 화면·입력 장치에 의존하지 않으며, 방문 세대 배열을 재사용해 한 드래그에서 칸당 한 번만 시도한다.
    /// </summary>
    public sealed class GridPlacementStroke
    {
        private const double CornerTolerance = 1e-10;
        private readonly GridPlacementService _service;
        private readonly int[] _visitedGenerations;
        private readonly int _width;
        private readonly int _height;
        private int _generation;
        private bool _hasPreviousPoint;
        private double _previousX;
        private double _previousY;
        private GridPos? _previousConveyor;
        private bool _hasSinglePlacementAttempt;

        public GridPlacementStroke(GridPlacementService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _width = service.Map.Width;
            _height = service.Map.Height;
            _visitedGenerations = new int[service.Map.Capacity];
        }

        public GridStrokeAction Action { get; private set; }
        public bool IsActive => Action != GridStrokeAction.None;
        public int AttemptedCount { get; private set; }
        public PlacementCheck LastResult { get; private set; }
        public string TileId { get; private set; }
        public Direction PlacementFacing { get; private set; }
        public bool CanDragPlace => TileId == GridTileIds.Conveyor;
        public GridPos? LastPathPosition => _previousConveyor;

        public bool BeginStroke(GridStrokeAction action, double x, double y, Direction facing)
            => BeginStroke(action, x, y, facing, _service.DefaultTileId);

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
            _hasSinglePlacementAttempt = false;
            AttemptedCount = 0;
            LastResult = PlacementCheck.OutOfBounds;
            _hasPreviousPoint = false;
            ContinueStroke(x, y, facing);
            return true;
        }

        /// <summary>격자 단위의 실수 좌표. 두 입력 사이 선분을 맵 경계에 잘라 대량의 외부 좌표도 안전하게 처리한다.</summary>
        public int ContinueStroke(double x, double y, Direction facing)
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

            if (isSinglePlacement)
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
            WalkSegment(startX, startY, endX, endY, facing);
            return AttemptedCount - before;
        }

        /// <summary>뷰포트 이탈 등 좌표 연속성이 끊긴 경우. 재진입 위치까지 임의의 선을 연결하지 않는다.</summary>
        public void BreakSegment()
        {
            _hasPreviousPoint = false;
            _previousConveyor = null;
        }

        public void EndStroke()
        {
            Action = GridStrokeAction.None;
            BreakSegment();
        }

        private void WalkSegment(double startX, double startY, double endX, double endY, Direction facing)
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

            ApplyCell(x, y, facing);
            while (x != endCellX || y != endCellY)
            {
                int fromX = x;
                int fromY = y;
                bool isConveyorPlacement = Action == GridStrokeAction.Place && TileId == GridTileIds.Conveyor;
                // 컨베이어는 모서리 통과 시에도 상하좌우로 이어지는 경로를 만든다.
                if (Math.Abs(nextX - nextY) <= CornerTolerance)
                {
                    x += stepX;
                    if (isConveyorPlacement && x >= 0 && x < _width)
                    {
                        ApplyCell(x, y, stepX > 0 ? Direction.Right : Direction.Left);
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
                ApplyCell(x, y, placementFacing);
            }
        }

        private void ApplyCell(int x, int y, Direction facing)
        {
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
            LastResult = Action == GridStrokeAction.Place
                ? _service.TryPlace(position, facing, TileId, _previousConveyor)
                : _service.TryRemove(position);
            if (Action == GridStrokeAction.Place && TileId == GridTileIds.Conveyor)
                _previousConveyor = LastResult == PlacementCheck.Ok ? position : (GridPos?)null;
        }

        private void ApplyConveyorCell(GridPos position, int index, Direction facing)
        {
            bool wasVisited = _visitedGenerations[index] == _generation;
            if (_previousConveyor.HasValue && _previousConveyor.Value == position) return;
            if (_service.Map.TryGet(position, out GridPlacement existing))
            {
                if (!wasVisited) { _visitedGenerations[index] = _generation; AttemptedCount++; }
                if (existing.TileId != GridTileIds.Conveyor)
                {
                    LastResult = PlacementCheck.Occupied;
                    _previousConveyor = null;
                    return;
                }
                if (_previousConveyor.HasValue)
                {
                    LastResult = _service.TryConnectPath(_previousConveyor.Value, position);
                    _previousConveyor = LastResult == PlacementCheck.Ok ? position : (GridPos?)null;
                }
                else if (!wasVisited && _service.Conveyors.CanStartPath(position))
                {
                    LastResult = PlacementCheck.Ok;
                    _previousConveyor = position;
                }
                else if (!wasVisited) LastResult = PlacementCheck.InvalidConnection;
                return;
            }
            if (wasVisited) { _previousConveyor = null; return; }
            _visitedGenerations[index] = _generation;
            AttemptedCount++;
            PlacementFacing = facing;
            LastResult = _service.TryPlacePath(position, facing, _previousConveyor);
            _previousConveyor = LastResult == PlacementCheck.Ok ? position : (GridPos?)null;
        }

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
