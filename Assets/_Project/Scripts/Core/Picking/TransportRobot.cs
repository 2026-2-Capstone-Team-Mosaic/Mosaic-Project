using System.Collections.Generic;

namespace Mosaic.Core
{
    public enum RobotState { Offline, Idle, ToOutbound, ToStorage, Loading, Returning, Unloading }

    public sealed class TransportRobot
    {
        private const float UnloadSeconds = 0.5f;
        private readonly SimContext _ctx;
        private readonly IPathfinder _path;
        private readonly RobotMovement _movement;
        private readonly RobotDispatcher _dispatcher;
        private TransportJob _job;
        private int _revision;
        private bool _waitingForRoute;
        private float _elapsed;

        internal TransportRobot(SimContext context)
        {
            _ctx = context;
            _path = new BFSPathfinder(context.Grid);
            _movement = new RobotMovement(_path);
            _dispatcher = new RobotDispatcher(context);
        }

        public RobotState State { get; private set; }
        public GridPos Position => _movement.Position;
        public GridPos Next => _movement.Next;
        public float StepProgress => _movement.Progress;
        public float UnloadProgress => State == RobotState.Unloading ? _elapsed / UnloadSeconds : 0f;
        public OutboundFacility Outbound => _job?.Destination;
        public Item Cargo { get; private set; }
        public bool CanReach(Facility facility) => State != RobotState.Offline && _path.CanReach(facility);

        internal void Park()
        {
            ResetJob();
            foreach (var facility in _ctx.Grid.Facilities)
            {
                if (!(facility is OutboundFacility port)) continue;
                var side = port.Facing.Opposite();
                for (int i = 0; i < 4; i++)
                {
                    var cell = port.Position + side.ToOffset();
                    if (_ctx.Grid.IsFree(cell))
                    {
                        _movement.StopAt(cell);
                        RefreshAccess();
                        return;
                    }
                    side = side.RotateCW();
                }
            }
            _revision = _ctx.Grid.Revision;
            State = RobotState.Offline;
        }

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
                    _ctx.Events.RaiseItemLoaded(Cargo, _job.Source);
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
