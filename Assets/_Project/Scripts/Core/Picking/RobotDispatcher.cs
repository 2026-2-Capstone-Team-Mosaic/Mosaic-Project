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

    /// <summary>
    /// 일감 배분기: 로봇이 놀고 있을 때 "다음에 무엇을 할지" 정해 준다.
    /// 로봇 한 대에 하나씩 붙고, 그 로봇의 담당 출고구(Home) 주문만 본다.
    /// 주문은 출고구 하나에 속하므로 두 로봇이 같은 주문을 가져가는 일은 없다.
    /// </summary>
    internal sealed class RobotDispatcher
    {
        private readonly SimContext _ctx;
        private readonly OutboundFacility _home;
        private readonly List<IItemContainer> _containers = new List<IItemContainer>();
        private readonly Dictionary<IItemContainer, StorageFacility> _sources = new Dictionary<IItemContainer, StorageFacility>();
        private bool _homeReachable;
        private bool _dirty;

        // 로봇이 철거될 때 구독을 풀 수 있게 이름을 붙여 둔다.
        private readonly System.Action<Order> _onOrderCreated;
        private readonly System.Action<Item, StorageFacility> _onItemStored;
        private readonly System.Action<Item, Facility> _onItemDiscarded;

        public RobotDispatcher(SimContext context, OutboundFacility home)
        {
            _ctx = context;
            _home = home;
            _onOrderCreated = order => Wake();
            _onItemStored = (item, storage) => Wake();
            _onItemDiscarded = (item, facility) => Wake();
            context.Events.OrderCreated += _onOrderCreated;
            context.Events.ItemStored += _onItemStored;
            context.Events.ItemDiscarded += _onItemDiscarded;
        }

        /// <summary>이벤트 구독 해제. 담당 출고구가 철거돼 로봇이 없어질 때 부른다.</summary>
        public void Detach()
        {
            _ctx.Events.OrderCreated -= _onOrderCreated;
            _ctx.Events.ItemStored -= _onItemStored;
            _ctx.Events.ItemDiscarded -= _onItemDiscarded;
        }

        public void Wake() => _dirty = true;

        public void Refresh(IPathfinder path)
        {
            _containers.Clear();
            _sources.Clear();
            _homeReachable = path.CanReach(_home);
            Wake();
            foreach (var facility in _ctx.Grid.Facilities)
            {
                if (!path.CanReach(facility)) continue;
                if (facility is StorageFacility storage)
                {
                    _containers.Add(storage.Container);
                    _sources.Add(storage.Container, storage);
                }
            }
        }

        public TransportJob Dispatch()
        {
            if (!_dirty) return null;
            _dirty = false;
            if (!_homeReachable) return null;
            for (int j = 0; j < _home.Orders.Count; j++)
            {
                var order = _home.Orders[j];
                var pick = Decide(order);
                if (!pick.Success) continue;
                return new TransportJob(_home, order) { Pick = pick, Source = _sources[pick.Source] };
            }
            return null;
        }

        private PickResult Decide(Order order)
            => _ctx.PickPolicy.Decide(order, _ctx.Rules.Get(order.Kind), _containers, _ctx.Settings.PickCost);

        public bool Retarget(TransportJob job)
        {
            var pick = Decide(job.Order);
            if (!pick.Success) return false;
            job.Pick = pick;
            job.Source = _sources[pick.Source];
            return true;
        }

        public bool TryLoad(TransportJob job)
        {
            var rule = _ctx.Rules.Get(job.Order.Kind);
            var pick = job.Pick;
            var proposal = pick.Source.Propose(rule, job.Order, _ctx.Settings.PickCost);
            if (proposal.Candidate != pick.Item) return false;
            job.Violation = _ctx.Judge.Evaluate(pick.Item, job.Order, rule, _containers);
            return pick.Source.Take(pick.Item);
        }
    }
}
