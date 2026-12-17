using System.Collections.Generic;

namespace Mosaic.Core
{
    public enum RobotState { Offline, Idle, ToOutbound, ToStorage, Loading, Returning, Unloading, Yielding }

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

        private readonly IReadOnlyList<TransportRobot> _fleet;

        internal TransportRobot(SimContext context, RobotDispatcher dispatcher, IReadOnlyList<TransportRobot> fleet)
        {
            _ctx = context;
            _dispatcher = dispatcher;
            _fleet = fleet;
            Number = fleet.Count + 1;
            _path = new BFSPathfinder(context.Grid);
            _movement = new RobotMovement(_path, context.Settings.Robot, context.Grid);
        }

        internal int DistanceTo(Facility port)
        {
            _path.Search(Position);
            return _path.DistanceTo(port);
        }

        internal void StartJob(TransportJob job)
        {
            _job = job;
            Travel(job.Destination, RobotState.ToOutbound);
        }

        private float UnloadSeconds => _ctx.Settings.Robot.UnloadSeconds;

        public int Number { get; }
        public int? OrderId => _job?.Order.Id;
        public Facility Target => _movement.Target;
        public int Remaining => _movement.Remaining;
        public string Algorithm => _path.Algorithm;
        public PathSearchTrace LastTrace => _movement.LastTrace?.Revision == _ctx.Grid.Revision
            ? _movement.LastTrace : null;
        public RobotState State { get; private set; }
        public GridPos Position => _movement.Position;
        public GridPos Next => _movement.Next;
        public float StepProgress => _movement.Progress;
        public float UnloadProgress => State != RobotState.Unloading ? 0f : UnloadSeconds > 0f ? _elapsed / UnloadSeconds : 1f;
        public OutboundFacility Outbound => _job?.Destination;
        public Item Cargo { get; private set; }
        public bool CanReach(Facility facility) => State != RobotState.Offline && _path.CanReach(facility);

        // 출고구를 순서대로 나눠 주차하되, 배차 시에는 모든 출고구를 검토한다.
        internal void Park(int index, HashSet<GridPos> occupied)
        {
            ResetJob();
            _movement.ClearHistory();
            _revision = _ctx.Grid.Revision;
            var ports = new List<OutboundFacility>(_ctx.Grid.OfType<OutboundFacility>());
            // 닫힌 출고구 옆에는 서지 않는다. 다 닫혔으면(데이터 실수) 예전처럼 아무 데나.
            if (ports.Exists(p => p.IsOpen)) ports.RemoveAll(p => !p.IsOpen);
            for (int i = 0; i < ports.Count; i++)
            {
                var port = ports[(index + i) % ports.Count];
                var parking = FindParking(port, occupied);
                if (!parking.HasValue) continue;
                occupied.Add(parking.Value);
                _movement.StopAt(parking.Value);
                _path.Search(Position);
                return;
            }
            State = RobotState.Offline;
        }

        private GridPos? FindParking(OutboundFacility port, HashSet<GridPos> occupied)
        {
            GridPos? best = null;
            int bestCount = -1;
            var size = port.Size;
            for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            for (int i = 0; i < 4; i++)
            {
                var side = (Direction)(((int)port.Facing.Opposite() + i) % 4);
                var cell = port.Position + new GridPos(x, y) + side.ToOffset();
                if (!_ctx.Grid.IsFree(cell) || occupied.Contains(cell)) continue;
                int count = CountReachableStorages(cell);
                if (count <= bestCount) continue;
                best = cell;
                bestCount = count;
            }
            return best;
        }

        private int CountReachableStorages(GridPos from)
        {
            _path.Search(from);
            int count = 0;
            foreach (var facility in _ctx.Grid.Facilities)
                if (facility is StorageFacility && _path.CanReach(facility)) count++;
            return count;
        }

        private void ResetJob()
        {
            if (_job != null) _dispatcher.Release(_job);
            _job = null;
            Cargo = null;
            _waitingForRoute = false;
            _movement.StopAt(Position);
            _dispatcher.Wake();
            _elapsed = 0;
            State = RobotState.Idle;
        }

        internal bool TryYield(HashSet<GridPos> occupied)
        {
            if (State != RobotState.Idle) return false;
            foreach (var side in DirectionExtensions.All)
            {
                var cell = Position + side.ToOffset();
                if (!_ctx.Grid.IsFree(cell) || occupied.Contains(cell)) continue;
                State = RobotState.Yielding;
                _movement.YieldTo(cell);
                return true;
            }
            return false;
        }

        internal void Tick(float dt)
        {
            if (Cargo != null && Cargo.IsExpired(_ctx.Now))
            {
                var expired = Cargo;
                Cargo = null;
                _ctx.Events.RaiseItemDiscarded(expired, _job.Source);
                SelectStock();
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
                case RobotState.Yielding:
                    if (_movement.Arrive(dt, this, _fleet)) ResetJob();
                    break;
                case RobotState.ToOutbound:
                    if (!_movement.Arrive(dt, this, _fleet)) break;
                    SelectStock();
                    break;
                case RobotState.ToStorage:
                    if (_job.Pick.Item.IsExpired(_ctx.Now))
                    {
                        SelectStock();
                        break;
                    }
                    if (!_movement.Arrive(dt, this, _fleet)) break;
                    if (!_dispatcher.TryLoad(this, _job))
                    {
                        SelectStock();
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
                    if (_movement.Arrive(dt, this, _fleet))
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

        private void SelectStock()
        {
            if (_job.Order.IsTimedOut(_ctx.Now) || !CanReach(Outbound) || !_dispatcher.Retarget(this, _job))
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

        internal void RefreshRoute(int index, HashSet<GridPos> occupied)
        {
            if (_revision == _ctx.Grid.Revision) return;
            if (State == RobotState.Offline)
            {
                Park(index, occupied);
                return;
            }
            _revision = _ctx.Grid.Revision;
            _path.Search(Position);
            _dispatcher.Wake();
            if (State == RobotState.Yielding) ResetJob();
            else if (State == RobotState.ToStorage) SelectStock();
            else if (State == RobotState.ToOutbound || State == RobotState.Returning) Travel(Outbound, State);
        }
    }
}
