using System.Collections.Generic;

namespace Mosaic.Core
{
    internal sealed class RobotMovement
    {
        private readonly IPathfinder _path;
        private readonly BFSPathfinder _detour;
        private readonly RobotSettings _settings;
        private readonly Stack<GridPos> _steps = new Stack<GridPos>();
        private readonly HashSet<GridPos> _occupied = new HashSet<GridPos>();
        private Facility _target;
        private float _elapsed;

        public RobotMovement(IPathfinder path, RobotSettings settings, GridMap grid)
        {
            _path = path;
            _settings = settings;
            _detour = new BFSPathfinder(grid);
        }

        private float StepSeconds => System.Math.Max(0.01f, _settings.SecondsPerTile);
        public GridPos Position { get; private set; }
        public GridPos Next => _steps.Count == 0 ? Position : _steps.Peek();
        public float Progress => _steps.Count == 0 ? 0 : _elapsed / StepSeconds;

        public PathSearchTrace LastTrace { get; private set; }
        public Facility Target => _target;
        public int Remaining => _steps.Count;
        public void ClearHistory() => LastTrace = null;

        public void StopAt(GridPos position)
        {
            Position = position;
            _steps.Clear();
            _elapsed = 0;
            _target = null;
        }

        public void YieldTo(GridPos cell)
        {
            StopAt(Position);
            _steps.Push(cell);
        }

        public bool RouteTo(Facility target)
        {
            _target = target;
            _elapsed = 0;
            _path.Search(Position);
            return Commit(_path);
        }

        private bool Commit(IPathfinder finder)
        {
            bool found = finder.Plan(_target, _steps);
            LastTrace = finder.Snapshot(_target, _steps);
            return found;
        }

        // 이동 중인 칸과 도착 예정 칸을 함께 비워 두어 맞교환과 중복 진입을 막는다.
        private bool CanAdvance(TransportRobot self, IReadOnlyList<TransportRobot> robots)
        {
            if (_target == null) return true;
            _occupied.Clear();
            TransportRobot blocker = null;
            for (int i = 0; i < robots.Count; i++)
            {
                var other = robots[i];
                if (other == self || other.State == RobotState.Offline) continue;
                _occupied.Add(other.Position);
                if (other.StepProgress > 0 || other.State == RobotState.Yielding) _occupied.Add(other.Next);
                if (other.Position == Next) blocker = other;
            }
            if (!_occupied.Contains(Next)) return true;

            // 임시 우회 탐색은 배차용 접근 가능 목록에 영향을 주지 않는다.
            _detour.Search(Position, _occupied);
            if (_detour.CanReach(_target)) return Commit(_detour);
            _occupied.Add(Position);
            blocker?.TryYield(_occupied);
            return false;
        }

        public bool Arrive(float dt, TransportRobot self, IReadOnlyList<TransportRobot> robots)
        {
            while (_steps.Count > 0 && dt > 0)
            {
                if (_elapsed == 0 && !CanAdvance(self, robots)) return false;
                if (_steps.Count == 0) break;
                float remaining = StepSeconds - _elapsed;
                if (dt < remaining)
                {
                    _elapsed += dt;
                    return false;
                }
                dt -= remaining;
                Position = _steps.Pop();
                _elapsed = 0;
            }
            return _steps.Count == 0;
        }
    }
}
