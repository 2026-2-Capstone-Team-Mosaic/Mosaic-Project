using System;
using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class HashSorterTests
    {
        private GameSession _session;
        private PlacementService _placement;
        private readonly GridPos _anchor = new GridPos(4, 4);

        private static List<FacilitySpec> Catalog()
        {
            var spec = TestWorld.Spec("hash", FacilityTypeKeys.HashSorter);
            spec.FootprintDepth = 2;
            spec.Capacity = 1;
            var catalog = TestWorld.Catalog();
            catalog.Add(spec);
            return catalog;
        }

        [SetUp]
        public void SetUp()
        {
            _session = new GameSession(new GameSessionSetup
            {
                IsPlayground = true, Catalog = Catalog(), Map = new MapLayout { Width = 10, Height = 10 },
                Days = new ScriptedDayProvider(Array.Empty<DaySettings>())
            });
            _session.StartNewGame();
            _placement = _session.Placement;
        }

        private HashSorterFacility Place(Direction facing)
        {
            Assert.AreEqual(BuildCheck.Ok, _placement.TryBuild(_session.FindSpec("hash"), _anchor, facing, out var hash));
            return (HashSorterFacility)hash;
        }

        private BeltFacility Drag(GridPos start, Direction direction)
        {
            var stroke = new GridPlacementStroke(_placement, _session.Grid);
            var next = start + direction.ToOffset();
            stroke.BeginConveyorStroke(_session.FindSpec("belt"), start.X + .5, start.Y + .5, direction);
            stroke.ContinueStroke(next.X + .5, next.Y + .5, direction);
            stroke.EndStroke();
            Assert.AreEqual(PlacementCheck.Ok, stroke.LastResult);
            return (BeltFacility)_session.Grid.Get(next);
        }

        [Test]
        public void RoutesFromFrontCellThroughAllThreePorts([Values] Direction facing, [Values(1,2,3)] int divisor)
        {
            var hash = Place(facing);
            Assert.AreEqual(3, hash.Divisor);
            Assert.IsTrue(hash.SetDivisor(divisor));
            Assert.AreEqual(hash.Entrance + facing.ToOffset(), hash.Junction);
            var exits = new[] { facing.RotateCCW(), facing, facing.RotateCW() };
            var belts = new BeltFacility[3];
            for (int i = 0; i < exits.Length; i++)
            {
                belts[i] = Drag(hash.Junction, exits[i]);
                Assert.AreEqual(exits[i].Opposite(), belts[i].Flow.InputSide);
                Assert.IsTrue((_placement.Conveyors.GetVisualConnections(belts[i]) &
                    exits[i].Opposite().ToConnection()) != 0);
            }
            for (int n = 0; n < 3; n++)
            {
                // 2번은 향후 품목용. 실제 카탈로그에 추가하지 않는다.
                var item = TestItems.MakeItem(n + 1, 0, 100, (ItemType)n);
                Assert.IsFalse(hash.TryAccept(item, facing.RotateCW()));
                Assert.IsTrue(hash.TryAccept(item, facing.Opposite()));
                Assert.AreEqual(exits[n % divisor], hash.Transits[0].ExitTo);
                hash.Tick(2);
                Assert.AreEqual(0, hash.Transits.Count);
                Assert.AreSame(item, belts[n % divisor].Transits[0].Item);
                belts[n % divisor].OnDayEnd(null);
                Assert.AreEqual(n % divisor, hash.Recent[0].Output);
            }
            Assert.AreEqual(3, hash.Total);
        }

        [Test]
        public void RunDeliversRepeatedTypesToTheirAssignedLanes()
        {
            var day = TestWorld.Day1();
            day.Orders.Clear();
            day.UnlockFacilityIds.Add("hash");
            day.Inbound[0].Count = 3;
            day.Inbound.Add(new InboundPlan { Type = ItemType.B, Count = 3, EndFraction = .5f });
            var session = new GameSession(new GameSessionSetup
            {
                Catalog = Catalog(),
                Days = new ScriptedDayProvider(new[] { day }),
                Map = new MapLayout
                {
                    Width = 8, Height = 6,
                    Fixed = new List<FixedPlacement>
                    {
                        new FixedPlacement { FacilityId = "inbound", Position = new GridPos(0, 2), Facing = Direction.Right }
                    }
                }
            });
            session.StartNewGame();
            Facility Build(string id, int x, int y, Direction facing)
            {
                Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(session.FindSpec(id), new GridPos(x, y), facing, out var facility));
                return facility;
            }
            Build("belt", 1, 2, Direction.Right);
            var hash = (HashSorterFacility)Build("hash", 2, 2, Direction.Right);
            Build("belt", 3, 3, Direction.Up);
            var left = Build("queue", 3, 4, Direction.Up);
            Build("belt", 4, 2, Direction.Right);
            var forward = Build("queue", 5, 2, Direction.Right);

            int stored = 0;
            session.Events.ItemStored += (item, storage) =>
            {
                Assert.AreSame(item.Type == ItemType.A ? left : forward, storage);
                stored++;
            };
            Assert.IsTrue(session.StartRun());
            TestWorld.RunUntilPhaseChanges(session);
            Assert.AreEqual(6, stored);
            CollectionAssert.AreEqual(new[] { 3, 3, 0 }, hash.Counts);
            Assert.AreEqual(4, hash.Recent.Count);
        }

        [Test]
        public void BlockedExitStopsAtOneAndCountsOnlySuccessfulTransfers()
        {
            var hash = Place(Direction.Right);
            var item = TestItems.MakeItem(1, 0, 100);
            Drag(hash.Junction, Direction.Right);
            Assert.IsTrue(hash.TryAccept(item, Direction.Left));
            hash.Tick(2);
            hash.Tick(2);
            Assert.IsTrue(hash.Blocked);
            Assert.IsFalse(hash.TryAccept(TestItems.MakeItem(2, 0, 100), Direction.Left));
            Assert.IsFalse(hash.SetDivisor(2));
            Assert.AreEqual(0, hash.Total);
            var target = Drag(hash.Junction, Direction.Up);
            hash.Tick(1);
            Assert.AreSame(item, target.Transits[0].Item);
            Assert.AreEqual(1, hash.Counts[0]);
            Assert.IsFalse(hash.Blocked);
            hash.OnDayStart();
            Assert.AreEqual(0, hash.Total);
            Assert.IsEmpty(hash.Recent);
        }

        [Test]
        public void EnterFromBeltAndRestoreSettings()
        {
            var hash = Place(Direction.Right);
            Assert.IsFalse(hash.SetDivisor(0));
            Assert.IsFalse(hash.SetDivisor(4));
            Assert.AreEqual(3, hash.Divisor);
            Assert.IsTrue(hash.SetDivisor(1));
            var belt = Drag(new GridPos(2, 4), Direction.Right);
            Assert.AreEqual(ConveyorShape.Straight, _placement.Conveyors.GetVisualConnections(belt).GetShape());
            var snapshot = SessionSnapshot.Capture(_session);
            var item = TestItems.MakeItem(1, 0, 100, ItemType.B);
            Assert.IsTrue(belt.TryAccept(item, Direction.Left));
            belt.Tick(1f);
            Assert.AreSame(item, hash.Transits[0].Item);
            Assert.AreEqual(Direction.Up, hash.Transits[0].ExitTo);
            snapshot.Restore(_session);
            var restored = (HashSorterFacility)_session.Grid.Get(_anchor);
            Assert.AreEqual(1, restored.Divisor);
            Assert.AreEqual(0, restored.Transits.Count);
            Assert.AreEqual(BuildCheck.Ok, _placement.TryRotate(_anchor));
            Assert.AreEqual(ConveyorShape.End, _placement.Conveyors.GetVisualConnections(belt).GetShape());
        }
    }
}
