using System.Collections.Generic;

namespace Mosaic.Core
{
    public enum RobotState { Offline, Idle, ToOutbound, ToStorage, Loading, Returning, Unloading }

    /// <summary>
    /// 운반 로봇. 출고구 하나에 한 대씩 붙는다(Home = 담당 출고구).
    /// 담당 출고구의 주문만 받아서, 창고에서 물건을 꺼내 가져다준다. 빈 칸으로만 다닌다.
    /// 로봇끼리는 부딪히지 않는다(겹쳐 지나감).
    /// </summary>
    public sealed class TransportRobot
    {
        private readonly SimContext _ctx;
        private readonly IPathfinder _path;
        private readonly RobotMovement _movement;
        private readonly RobotDispatcher _dispatcher;
        private TransportJob _job;
        private int _revision;
        private bool _waitingForRoute;
        private float _elapsed;

        internal TransportRobot(SimContext context, OutboundFacility home)
        {
            _ctx = context;
            Home = home;
            _path = new BFSPathfinder(context.Grid);
            _movement = new RobotMovement(_path, context.Settings.Robot);
            _dispatcher = new RobotDispatcher(context, home);
        }

        /// <summary>담당 출고구. 이 출고구 옆에 대기하고, 이 출고구 주문만 처리한다.</summary>
        public OutboundFacility Home { get; }

        private float UnloadSeconds => _ctx.Settings.Robot.UnloadSeconds;

        public RobotState State { get; private set; }
        public GridPos Position => _movement.Position;
        public GridPos Next => _movement.Next;
        public float StepProgress => _movement.Progress;
        public float UnloadProgress => State != RobotState.Unloading ? 0f : UnloadSeconds > 0f ? _elapsed / UnloadSeconds : 1f;
        public OutboundFacility Outbound => _job?.Destination;
        public Item Cargo { get; private set; }
        public bool CanReach(Facility facility) => State != RobotState.Offline && _path.CanReach(facility);

        /// <summary>
        /// 담당 출고구 옆 빈 칸 중 "창고에 가장 많이 닿는 칸"에 선다. 네 방향 다 막혔으면 Offline(일 못 함).
        /// 로봇은 하루 동안 처음 선 구역(벨트·설비로 막힌 빈 칸 덩어리) 밖으로 못 나가서, 어디 서느냐가 중요하다.
        /// 보는 순서: 출고구 뒤 → 시계 방향. 닿는 창고 수가 같으면 먼저 본 칸(= 예전 규칙과 같은 칸).
        /// </summary>
        internal void Park()
        {
            ResetJob();
            GridPos? best = null;
            int bestCount = -1;
            var size = Home.Size;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            for (int i = 0; i < 4; i++)
            {
                var side = (Direction)(((int)Home.Facing.Opposite() + i) % 4);
                var cell = Home.Position + new GridPos(x, y) + side.ToOffset();
                if (!_ctx.Grid.IsFree(cell)) continue;
                int count = CountReachableStorages(cell);
                if (count <= bestCount) continue;
                best = cell;
                bestCount = count;
            }
            if (best is GridPos parking)
            {
                _movement.StopAt(parking);
                RefreshAccess();
                return;
            }
            _revision = _ctx.Grid.Revision;
            State = RobotState.Offline;
        }

        // 이 칸에서 출발하면 닿을 수 있는 창고 수.
        private int CountReachableStorages(GridPos from)
        {
            _path.Search(from);
            int count = 0;
            foreach (var facility in _ctx.Grid.Facilities)
                if (facility is StorageFacility && _path.CanReach(facility)) count++;
            return count;
        }

        /// <summary>담당 출고구가 철거돼 로봇이 없어질 때: 이벤트 구독을 푼다.</summary>
        internal void Detach() => _dispatcher.Detach();

        private void RefreshAccess()
        {
            _revision = _ctx.Grid.Revision;
            _path.Search(Position);
            _dispatcher.Refresh(_path);
        }

        internal void Stop(List<Item> leftovers)
        {
            if (Cargo != null) leftovers.Add(Cargo);
            Park();
        }

        private void ResetJob()
        {
            Outbound?.Release();
            _job = null;
            Cargo = null;
            _waitingForRoute = false;
            _movement.StopAt(Position);
            _dispatcher.Wake();
            _elapsed = 0;
            State = RobotState.Idle;
        }

        internal void Tick(float dt)
        {
            if (_revision != _ctx.Grid.Revision) Replan();
            if (Cargo != null && Cargo.IsExpired(_ctx.Now))
            {
                var expired = Cargo;
                Cargo = null;
                _ctx.Events.RaiseItemDiscarded(expired, _job.Source);
                FindReplacement();
                return;
            }
            if (_job != null && Cargo == null && _job.Order.IsTimedOut(_ctx.Now))
            {
                ResetJob();
                return;
            }
            if (_waitingForRoute) return;

            switch (State)
            {
                case RobotState.Idle:
                    _job = _dispatcher.Dispatch();
                    if (_job != null) Travel(Outbound, RobotState.ToOutbound);
                    break;
                case RobotState.ToOutbound:
                    if (!_movement.Arrive(dt)) break;
                    Outbound.Assign(_job.Order);
                    FindReplacement();
                    break;
                case RobotState.ToStorage:
                    if (_job.Pick.Item.IsExpired(_ctx.Now))
                    {
                        FindReplacement();
                        break;
                    }
                    if (!_movement.Arrive(dt)) break;
                    if (!_dispatcher.TryLoad(_job))
                    {
                        FindReplacement();
                        break;
                    }
                    Cargo = _job.Pick.Item;
                    State = RobotState.Loading;
                    _elapsed = 0;
                    break;
                case RobotState.Loading:
                    _elapsed += dt;
                    if (_elapsed >= _job.Pick.Seconds) Travel(Outbound, RobotState.Returning);
                    break;
                case RobotState.Returning:
                    if (_movement.Arrive(dt))
                    {
                        State = RobotState.Unloading;
                        _elapsed = 0;
                    }
                    break;
                case RobotState.Unloading:
                    _elapsed += dt;
                    if (_elapsed >= UnloadSeconds)
                    {
                        Outbound.Receive(_job.Pick, _job.Violation);
                        ResetJob();
                    }
                    break;
            }
        }

        private void FindReplacement()
        {
            if (_job.Order.IsTimedOut(_ctx.Now) || !CanReach(Outbound) || !_dispatcher.Retarget(_job))
            {
                ResetJob();
                return;
            }
            Travel(_job.Source, RobotState.ToStorage);
        }

        private void Travel(Facility target, RobotState state)
        {
            State = state;
            _waitingForRoute = !_movement.RouteTo(target);
            if (_waitingForRoute && Cargo == null) ResetJob();
        }

        private void Replan()
        {
            if (State == RobotState.Offline)
            {
                Park();
                return;
            }
            RefreshAccess();
            if (State == RobotState.ToStorage) FindReplacement();
            else if (State == RobotState.ToOutbound || State == RobotState.Returning) Travel(Outbound, State);
        }
    }
}
