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

        public bool BeginStroke(GridStrokeAction action, double x, double y, Direction facing)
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
            if (!IsFinite(x) || !IsFinite(y))
            {
                BreakSegment();
                LastResult = PlacementCheck.OutOfBounds;
                return 0;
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
        public void BreakSegment() => _hasPreviousPoint = false;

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
                // 모서리만 스치는 옆 칸은 추가하지 않고 대각선 칸으로 넘어간다.
                if (Math.Abs(nextX - nextY) <= CornerTolerance)
                {
                    x += stepX;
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
                ApplyCell(x, y, facing);
            }
        }

        private void ApplyCell(int x, int y, Direction facing)
        {
            int index = y * _width + x;
            if (_visitedGenerations[index] == _generation) return;
            _visitedGenerations[index] = _generation;
            AttemptedCount++;
            var position = new GridPos(x, y);
            LastResult = Action == GridStrokeAction.Place
                ? _service.TryPlace(position, facing)
                : _service.TryRemove(position);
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
