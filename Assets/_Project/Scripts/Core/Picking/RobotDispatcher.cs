using System.Collections.Generic;

namespace Mosaic.Core
{
    internal sealed class TransportJob
    {
        public readonly OutboundFacility Destination;
        public readonly Order Order;
        public StorageFacility Source;
        public PickResult Pick;
        public OrderViolation Violation;

        public TransportJob(OutboundFacility destination, Order order)
        {
            Destination = destination;
            Order = order;
        }
    }

    internal interface IDispatchPolicy
    {
        bool Prefer(Order candidate, int distance, Order current, int currentDistance);
    }

    internal sealed class FifoDispatchPolicy : IDispatchPolicy
    {
        public bool Prefer(Order candidate, int distance, Order current, int currentDistance)
        {
            if (current == null) return true;
            if (candidate.CreatedAt != current.CreatedAt) return candidate.CreatedAt < current.CreatedAt;
            if (distance != currentDistance) return distance < currentDistance;
            return candidate.Id < current.Id;
        }
    }

    // 재고를 실제로 꺼내기 전까지 다른 로봇의 예약 물건만 후보와 채점에서 제외한다.
    internal sealed class ReservationService : IOrderRule
    {
        private readonly HashSet<Item> _reserved = new HashSet<Item>();
        private IOrderRule _rule;

        public void Reserve(Item item) => _reserved.Add(item);
        public void Release(Item item) => _reserved.Remove(item);

        public IOrderRule Available(IOrderRule rule)
        {
            _rule = rule;
            return this;
        }

        public OrderKind Kind => _rule.Kind;
        public bool HasPriority => _rule.HasPriority;
        public bool RequiresExactMatch => _rule.RequiresExactMatch;
        public bool Accepts(Item item, Order order) => !_reserved.Contains(item) && _rule.Accepts(item, order);
        public int Compare(Item a, Item b) => _rule.Compare(a, b);
        public string ExplainViolation(Item picked, Item expected) => _rule.ExplainViolation(picked, expected);
    }

    internal sealed class RobotDispatcher
    {
        private readonly SimContext _ctx;
        private readonly IDispatchPolicy _policy;
        private readonly ReservationService _stock = new ReservationService();
        private readonly List<IItemContainer> _containers = new List<IItemContainer>();
        private readonly Dictionary<IItemContainer, StorageFacility> _sources = new Dictionary<IItemContainer, StorageFacility>();
        private bool _dirty = true;

        public RobotDispatcher(SimContext context, IDispatchPolicy policy)
        {
            _ctx = context;
            _policy = policy;
            context.Events.OrderCreated += order => Wake();
            context.Events.OrderFailed += (port, order) => Wake();
            context.Events.ItemStored += (item, storage) => Wake();
            context.Events.ItemDiscarded += (item, facility) => Wake();
        }

        public void Wake() => _dirty = true;

        public void Dispatch(IReadOnlyList<TransportRobot> robots)
        {
            if (!_dirty) return;
            _dirty = false;
            // 한 번 배정할 때마다 예약을 반영하고 남은 로봇과 주문을 다시 비교한다.
            for (int i = 0; i < robots.Count; i++)
                if (!TryAssign(robots)) break;
        }

        private bool TryAssign(IReadOnlyList<TransportRobot> robots)
        {
            TransportRobot selected = null;
            TransportJob best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < robots.Count; i++)
            {
                var robot = robots[i];
                if (robot.State != RobotState.Idle) continue;
                CollectSources(robot);
                if (_containers.Count == 0) continue;
                foreach (var facility in _ctx.Grid.Facilities)
                {
                    if (!(facility is OutboundFacility port) || port.IsBusy || port.Orders.Count == 0) continue;
                    var order = port.Orders[0];
                    if (!robot.CanReach(port) || order.IsTimedOut(_ctx.Now)) continue;
                    int distance = robot.DistanceTo(port);
                    if (!_policy.Prefer(order, distance, best?.Order, bestDistance)) continue;
                    var pick = Decide(order);
                    if (!pick.Success) continue;
                    best = new TransportJob(port, order) { Pick = pick, Source = _sources[pick.Source] };
                    selected = robot;
                    bestDistance = distance;
                }
            }
            if (best == null) return false;
            best.Destination.Assign(best.Order);
            _stock.Reserve(best.Pick.Item);
            selected.StartJob(best);
            return true;
        }

        private void CollectSources(TransportRobot robot)
        {
            _containers.Clear();
            _sources.Clear();
            foreach (var facility in _ctx.Grid.Facilities)
            {
                if (!(facility is StorageFacility storage) || !robot.CanReach(storage)) continue;
                _containers.Add(storage.Container);
                _sources.Add(storage.Container, storage);
            }
        }

        private PickResult Decide(Order order)
            => _ctx.PickPolicy.Decide(order, _stock.Available(_ctx.Rules.Get(order.Kind)), _containers, _ctx.Settings.PickCost);

        public void Release(TransportJob job)
        {
            _stock.Release(job.Pick.Item);
            job.Destination.Release();
        }

        public bool Retarget(TransportRobot robot, TransportJob job)
        {
            _stock.Release(job.Pick.Item);
            CollectSources(robot);
            var pick = Decide(job.Order);
            if (!pick.Success) return false;
            if (pick.Item != job.Pick.Item) Wake();
            job.Pick = pick;
            job.Source = _sources[pick.Source];
            _stock.Reserve(pick.Item);
            return true;
        }

        public bool TryLoad(TransportRobot robot, TransportJob job)
        {
            var pick = job.Pick;
            _stock.Release(pick.Item);
            var rule = _stock.Available(_ctx.Rules.Get(job.Order.Kind));
            var proposal = pick.Source.Propose(rule, job.Order, _ctx.Settings.PickCost);
            if (proposal.Candidate != pick.Item) return false;
            CollectSources(robot);
            job.Violation = _ctx.Judge.Evaluate(pick.Item, job.Order, rule, _containers);
            Wake();
            return pick.Source.Take(pick.Item);
        }
    }
}
