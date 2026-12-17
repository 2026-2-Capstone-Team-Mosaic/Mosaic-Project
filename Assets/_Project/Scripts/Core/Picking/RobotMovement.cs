using System.Collections.Generic;

namespace Mosaic.Core
{
    internal sealed class RobotMovement
    {
        private readonly IPathfinder _path;
        private readonly BFSPathfinder _detour;
        private readonly GridMap _grid;
        private readonly RobotSettings _settings;
        private readonly Stack<GridPos> _steps = new Stack<GridPos>();
        private readonly HashSet<GridPos> _occupied = new HashSet<GridPos>();
        private Facility _target;
        private float _elapsed;
        private float _waited;
        private bool _resume;

        // 마주친 로봇이 둘 다 같은 쪽으로 비켜 돌면 서로 거울처럼 움직이며 끝없이 맴돈다.
        // 우선순위가 낮은 쪽이 잠깐 기다려 대칭을 깬다. 너무 오래 막히면 예전처럼 우회한다.
        private const int MaxWaitSteps = 3;

        public RobotMovement(IPathfinder path, RobotSettings settings, GridMap grid)
        {
            _path = path;
            _settings = settings;
            _grid = grid;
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
            _waited = 0;
            _resume = false;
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
                // 우선순위가 높은 로봇이 들어가려는 칸은 비켜 둔다. 비켜선 로봇이 곧바로 되돌아와 막는 것을 막는다.
                if (other.StepProgress > 0 || other.State == RobotState.Yielding
                    || (other.Next != Position && HasPriority(other, self, robots)))
                    _occupied.Add(other.Next);
                if (other.Position == Next) blocker = other;
            }
            if (!_occupied.Contains(Next))
            {
                _waited = 0;
                return true;
            }

            bool giveWay = blocker != null && blocker.State != RobotState.Idle && blocker.State != RobotState.Yielding
                && HasPriority(blocker, self, robots);

            // 임시 우회 탐색은 배차용 접근 가능 목록에 영향을 주지 않는다.
            _detour.Search(Position, _occupied);
            bool canDetour = _detour.CanReach(_target);
            if (giveWay && canDetour && _waited < MaxWaitSteps * StepSeconds) return false;
            if (canDetour) return Commit(_detour);
            // 막다른 통로에서 마주 보면 우회로가 없다. 우선순위가 낮은 쪽이 옆 칸으로 비켜섰다가 다시 길을 찾는다.
            if (giveWay && StepAside(blocker)) return true;
            _occupied.Add(Position);
            blocker?.TryYield(_occupied);
            return false;
        }

        private bool StepAside(TransportRobot blocker)
        {
            foreach (var side in DirectionExtensions.All)
            {
                var cell = Position + side.ToOffset();
                if (cell == blocker.Next || !_grid.IsFree(cell) || _occupied.Contains(cell)) continue;
                _steps.Clear();
                _steps.Push(cell);
                _waited = 0;
                _resume = true;
                return true;
            }
            return false;
        }

        // 비켜선 칸에 도착하면 원래 목표로 길을 다시 찾는다.
        private bool Resume()
        {
            if (!_resume || _steps.Count > 0) return true;
            _path.Search(Position);
            if (!Commit(_path)) return false;
            _resume = false;
            return true;
        }

        // 짐을 든 로봇이 먼저, 같으면 목록 앞쪽 로봇이 먼저.
        private static bool HasPriority(TransportRobot a, TransportRobot b, IReadOnlyList<TransportRobot> robots)
        {
            bool aCarries = a.Cargo != null, bCarries = b.Cargo != null;
            if (aCarries != bCarries) return aCarries;
            for (int i = 0; i < robots.Count; i++)
            {
                if (robots[i] == a) return true;
                if (robots[i] == b) return false;
            }
            return false;
        }

        public bool Arrive(float dt, TransportRobot self, IReadOnlyList<TransportRobot> robots)
        {
            if (!Resume()) return false;
            while (_steps.Count > 0 && dt > 0)
            {
                if (_elapsed == 0 && !CanAdvance(self, robots))
                {
                    _waited += dt;
                    return false;
                }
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
                if (!Resume()) return false;
            }
            return _steps.Count == 0;
        }
    }
}
