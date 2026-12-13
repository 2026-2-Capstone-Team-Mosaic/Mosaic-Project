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

    internal sealed class RobotDispatcher
    {
        private readonly SimContext _ctx;
        private readonly List<OutboundFacility> _ports = new List<OutboundFacility>();
        private readonly List<IItemContainer> _containers = new List<IItemContainer>();
        private readonly Dictionary<IItemContainer, StorageFacility> _sources = new Dictionary<IItemContainer, StorageFacility>();
        private int _cursor;
        private bool _dirty;

        public RobotDispatcher(SimContext context)
        {
            _ctx = context;
            context.Events.OrderCreated += order => Wake();
            context.Events.ItemStored += (item, storage) => Wake();
            context.Events.ItemDiscarded += (item, facility) => Wake();
        }

        public void Wake() => _dirty = true;

        public void Refresh(IPathfinder path)
        {
            _ports.Clear();
            _containers.Clear();
            _sources.Clear();
            _cursor = 0;
            Wake();
            foreach (var facility in _ctx.Grid.Facilities)
            {
                if (!path.CanReach(facility)) continue;
                if (facility is OutboundFacility port) _ports.Add(port);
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
            for (int i = 0; i < _ports.Count; i++)
            {
                var port = _ports[_cursor];
                _cursor = (_cursor + 1) % _ports.Count;
                for (int j = 0; j < port.Orders.Count; j++)
                {
                    var order = port.Orders[j];
                    var pick = Decide(order);
                    if (!pick.Success) continue;
                    return new TransportJob(port, order) { Pick = pick, Source = _sources[pick.Source] };
                }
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
