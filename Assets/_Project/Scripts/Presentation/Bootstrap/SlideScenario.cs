using System;
using System.Collections.Generic;
using Mosaic.Core;

namespace Mosaic.Presentation
{
    // Only the input schedule and the handoff to an exit belt are scripted.
    // Belts, routing, storage order and sorting are the game's facilities.
    public sealed class SlideScenario
    {
        public readonly GameSession Session;
        public readonly int Slide;
        public readonly List<IItemContainer> Stores = new List<IItemContainer>();
        public HashSorterFacility Hash { get; private set; }
        public BasicContainer Shelf => Slide == 6 ? (BasicContainer)Stores[0] : null;
        public int Divisor = 3;
        private readonly List<BeltFacility> _inputs = new List<BeltFacility>();
        private readonly List<BeltFacility> _exits = new List<BeltFacility>();
        private readonly List<IItemContainer> _sinks = new List<IItemContainer>();
        private readonly List<GridPos> _belts = new List<GridPos>();
        private readonly string _batch;
        private readonly int[] _deadlines = { 8, 17, 12, 32, 21, 26, 4 };
        private int _sent, _serial;
        private float _next, _drain, _epoch;
        public float Now => Session.Simulation.Now;

        public SlideScenario(GameSession session, int slide, string recipe)
        {
            Session = session;
            Slide = slide;
            _batch = slide == 6 ? "111000" : slide == 5 ? "0100111" : "0101";
            session.StartNewGame();
            if (slide == 4)
            {
                _inputs.Add(Line(7, 10, Direction.Right, 4));
                Hash = (HashSorterFacility)Place("hash", 11, 10);
                Outlet(12, 11, Direction.Up);
                Outlet(13, 10, Direction.Right);
                Outlet(12, 9, Direction.Down);
            }
            else
            {
                Store(slide == 5 ? "heap" : slide == 6 ? "basic" : "stack", slide == 3 ? 12 : 10);
                if (slide == 3) Store("queue", 8);
                if (Shelf != null && ArraySortProgram.TryParse(recipe ?? "", out var program))
                    Shelf.SetProgram(program);
            }
            session.Placement.LinkStartingBelts(_belts);
            session.Simulation.PrepareDay(new DayContext(1, new DaySettings(), 42));
            session.Simulation.StartRun();
        }

        private Facility Place(string id, int x, int y, Direction facing = Direction.Right)
            => Session.Placement.PlaceStarting(Session.FindSpec(id), new GridPos(x, y), facing, null);

        private BeltFacility Line(int x, int y, Direction facing, int length)
        {
            var at = new GridPos(x, y);
            BeltFacility first = null;
            for (int i = 0; i < length; i++, at += facing.ToOffset())
            {
                var belt = (BeltFacility)Place("belt", at.X, at.Y, facing);
                if (i == 0) first = belt;
                _belts.Add(at);
            }
            return first;
        }

        private BeltFacility Outlet(int x, int y, Direction facing)
        {
            const int distance = 8;
            var first = Line(x, y, facing, distance);
            var end = new GridPos(x, y);
            for (int i = 0; i < distance; i++) end += facing.ToOffset();
            _sinks.Add(((StorageFacility)Place("stack", end.X, end.Y)).Container);
            return first;
        }

        private void Store(string id, int y)
        {
            _inputs.Add(Line(6, y, Direction.Right, 5));
            var storage = (StorageFacility)Place(id, 11, y);
            Stores.Add(storage.Container);
            if (Slide != 6) _exits.Add(Outlet(11 + storage.Size.X, y, Direction.Right));
        }

        public void Step(float dt)
        {
            if (Shelf != null && Shelf.Program == null) return;
            Hash?.SetDivisor(Divisor);
            Session.Simulation.Step(dt);
            Shelf?.Playback.Advance(dt);
            foreach (var sink in _sinks)
                if (sink.Count > 0) sink.Take(sink.GetDisplayOrder()[0]);
            if (Now < _next) return;
            if (Hash != null || _sent < _batch.Length)
            {
                if (_sent == 0) _epoch = Now;
                int number = _batch[_sent % _batch.Length] - '0';
                float life = Slide == 5 ? _epoch + 9 + _deadlines[_sent] - Now : 9999;
                foreach (var entry in _inputs)
                {
                    var item = new Item(++_serial, (ItemType)number, ItemShape.None, _serial, Now, life);
                    if (!entry.TryAccept(item, Direction.Left))
                        throw new InvalidOperationException("Unexpected backpressure on presentation input");
                }
                _sent++;
                _next = Now + (Slide == 4 ? 1.65f : Slide == 3 || Slide == 2 ? 1.25f : .93f);
                return;
            }
            if (Shelf != null) return;
            if (_drain == 0)
            {
                if (Stores[0].Count == _batch.Length) _drain = Now + 2.1f;
                return;
            }
            if (Now < _drain) return;
            for (int i = 0; i < Stores.Count; i++)
            {
                var store = Stores[i];
                var item = store.GetDisplayOrder()[0];
                if (!_exits[i].TryAccept(item, Direction.Left) || !store.Take(item))
                    throw new InvalidOperationException("Presentation pickup failed");
            }
            _next = Now + (Stores[0].Count == _batch.Length - 1 ? 2.1f : 1.1f);
            if (Stores[0].Count == 0) { _sent = 0; _drain = 0; }
        }
    }
}
