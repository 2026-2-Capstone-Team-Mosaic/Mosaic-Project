using System;
using System.Collections.Generic;
using Mosaic.Core;

namespace Mosaic.Presentation
{
    // A continuously supplied presentation map. Only the dock schedule is scripted.
    // Normal game jobs, reservations, BFS, loading and unloading handle every shipment.
    public sealed class TerminalScenario
    {
        public const int Width = 64, Height = 36;
        public const float Tick = 1f / 30;
        public readonly GameSession Session;
        public readonly List<StorageFacility> Stores = new List<StorageFacility>();
        public readonly List<InboundFacility> Inputs = new List<InboundFacility>();
        public readonly List<OutboundFacility> Docks = new List<OutboundFacility>();
        public float Elapsed { get; private set; }
        public int Shipped { get; private set; }
        public int OnBelts => _serial - _received;
        private readonly List<GridPos> _belts = new List<GridPos>();
        private readonly int[] _sequence = new int[4];
        private readonly float[] _arrival = new float[4];
        private int _serial, _received, _order;
        private float _nextOrder;
        private readonly List<BasicContainer> _arrays = new List<BasicContainer>();

        public TerminalScenario(GameSession session)
        {
            Session = session;
            var settings = session.Settings;
            settings.Belt.SecondsPerTile = .37f;
            settings.Robot.Count = 12;
            settings.Robot.SecondsPerTile = .115f;
            settings.Robot.UnloadSeconds = .72f;
            settings.PickCost.PeekSeconds = .004f;
            settings.PickCost.ScanSecondsPerItem = .008f;
            settings.PickCost.HeapSiftSecondsPerLevel = .05f;
            session.StartNewGame();
            for (int i = 0; i < 4; i++) Bay(i);
            session.Placement.LinkStartingBelts(_belts);
            for (int i = 0; i < 10; i++)
                Docks.Add((OutboundFacility)session.Placement.PlaceFixed(session.FindSpec("outbound"),
                    new GridPos(61, 2 + i * 34 / 10), Direction.Right, ((char)('A' + i)).ToString()));

            session.Events.ItemStored += (_, __) => _received++;
            session.Events.OrderCompleted += (_, __) => Shipped++;
            var day = new DaySettings { DurationSeconds = 86400 };
            day.Lifetimes.Clear();
            session.Simulation.PrepareDay(new DayContext(1, day, 42));
            session.Simulation.StartRun();
            // Fill the live conveyors from the inlets before the camera opens.
            for (int i = 0; i < 30 * 31; i++) Advance(true);
            Shipped = 0;
        }

        private Facility Place(string id, int x, int y, Direction facing = Direction.Right)
        {
            var pos = new GridPos(x, y);
            if (id == "belt") _belts.Add(pos);
            return Session.Placement.PlaceStarting(Session.FindSpec(id), pos, facing, null);
        }

        private void Across(int from, int to, int y)
        {
            for (int x = from; x < to; x++) Place("belt", x, y);
        }

        // Includes the turn at x, stops before the first tile on the next row.
        private void Turn(int x, int from, int to)
        {
            var direction = to > from ? Direction.Up : Direction.Down;
            for (int y = from; y != to; y += Math.Sign(to - from)) Place("belt", x, y, direction);
        }

        private void Bay(int index)
        {
            int y = 4 + 9 * index, sign = index % 2 == 0 ? 1 : -1;
            Inputs.Add((InboundFacility)Session.Placement.PlaceFixed(Session.FindSpec("inbound"),
                new GridPos(1, y), Direction.Right, "IN" + (index + 1)));
            Across(3, 7, y);
            Turn(7, y, y + sign * 2);
            Across(7, 12, y + sign * 2);
            Turn(12, y + sign * 2, y);
            Across(12, 16, y);
            Place("hash", 16, y);
            for (int row = -1; row <= 1; row++)
            {
                int lane = y + 3 * row;
                if (row != 0) Turn(17, y + row, lane);
                int split = (row == 0 ? 39 : 32) + (index + row + 1) % 3 * 2;
                Across(row == 0 ? 18 : 17, split, lane);
                var divider = (SplitterFacility)Place("splitter", split, lane);
                // Remainder zero serves three types (0, 3, 6), the others two each.
                if (row == 1) divider.Exits.Insert(1, RelativeSide.Forward);
                for (int side = -1; side <= 1; side++)
                {
                    if (side == 0 && row != 1) continue;
                    int end = split + (side == 0 ? 14 : side > 0 ? 9 : 7);
                    Across(split + (side == 0 ? 1 : 0), end, lane + side);
                    var id = new[] { "queue", "stack", "heap", "basic" }[Stores.Count % 4];
                    var store = (StorageFacility)Place(id, end, lane + side);
                    Stores.Add(store);
                    if (store.Container is BasicContainer array)
                    {
                        array.SetProgram(ArraySortProgram.Preset(ArraySortProgram.Algorithm.Selection));
                        _arrays.Add(array);
                    }
                }
            }
        }

        public void Step()
        {
            Advance(false);
            Elapsed += Tick;
        }

        private void Advance(bool priming)
        {
            float now = Session.Simulation.Now;
            for (int i = 0; i < Inputs.Count; i++)
            {
                var inlet = Inputs[i];
                if (now < _arrival[i] || inlet.WaitingCount != 0) continue;
                int n = _sequence[i]++;
                int kind = (n * 2 + 3 * i + n / 7) % 7;
                // IDs 2–6 are scoped to this demo, leaving the game's A/B catalog unchanged.
                inlet.Deliver(new Item(++_serial, (ItemType)kind, ItemShape.None, _serial, now,
                    76 + (_serial * 13 % 37)));
                _arrival[i] = now + (priming ? .58f : 1.05f) + ((n + i) % 4) * .055f;
            }

            if (now >= 23 && now >= _nextOrder)
            {
                foreach (var dock in Docks)
                {
                    if (dock.Orders.Count != 0) continue;
                    var type = (ItemType)(_order % 7);
                    dock.EnqueueOrder(new Order(++_order, dock.OutboundId, type, OrderKind.Fifo,
                        ItemShape.None, 1, now, 45));
                    _nextOrder = now + .14f;
                    break;
                }
            }
            Session.Simulation.Step(Tick);
            foreach (var array in _arrays) array.Playback.Advance(Tick);
        }
    }
}
