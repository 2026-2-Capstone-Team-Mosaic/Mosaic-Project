using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class TransportRobotTests
    {
        [Test]
        public void ParksBesideOutboundDuringBuildAndBetweenDays()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var robot = session.Simulation.Robots[0];
            var port = new GridPos(4, 1);
            Assert.AreEqual(RobotState.Idle, robot.State);
            Assert.AreEqual(new GridPos(3, 1), robot.Position);

            TestWorld.BuildLine(session, "queue");
            var parking = robot.Position;
            Assert.IsTrue(session.Grid.IsFree(parking));
            Assert.AreEqual(1, Distance(port, parking));
            session.StartRun();
            Assert.AreEqual(parking, robot.Position);
            TestWorld.RunUntilPhaseChanges(session);
            Assert.AreEqual(RobotState.Idle, robot.State);
            Assert.AreEqual(parking, robot.Position);
            Assert.IsTrue(session.NextDay());
            Assert.AreEqual(parking, robot.Position);
        }

        [Test]
        public void EachPortsRobotDeliversOnlyAfterUnloading()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var grid = session.Grid;
            var first = (OutboundFacility)grid.Get(new GridPos(4, 1));
            var second = (OutboundFacility)session.Placement.PlaceFixed(
                session.FindSpec("outbound"), new GridPos(7, 1), Direction.Right, "B");
            var warehouse = new GridPos(1, 2);
            session.Placement.TryBuild(session.FindSpec("queue"), warehouse, Direction.Right, out _);
            var storage = (StorageFacility)grid.Get(warehouse);
            grid.Block(new GridPos(3, 2));
            grid.Block(new GridPos(3, 1));
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            storage.TryAccept(TestItems.MakeItem(2, 0, 30), Direction.Left);
            var a = TestItems.MakeOrder(OrderKind.Any);
            var b = new Order(2, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30);
            first.EnqueueOrder(a);
            second.EnqueueOrder(b);
            var robots = session.Simulation.Robots;
            Assert.AreEqual(2, robots.Count);
            bool detour = false;
            int deliveries = 0;
            session.Events.OrderCompleted += (port, order) =>
            {
                Assert.AreSame(order == a ? first : second, port);
                var robot = RobotOf(session, port);
                Assert.AreEqual(RobotState.Unloading, robot.State);
                Assert.AreEqual(1, Distance(robot.Position, port.Position));
                deliveries++;
            };
            var before = new GridPos[robots.Count];
            for (int i = 0; i < 350 && !(a.IsComplete && b.IsComplete); i++)
            {
                for (int r = 0; r < robots.Count; r++) before[r] = robots[r].Position;
                session.Tick(0.05f);
                for (int r = 0; r < robots.Count; r++)
                {
                    var robot = robots[r];
                    Assert.LessOrEqual(Distance(before[r], robot.Position), 1);
                    Assert.IsTrue(grid.IsFree(robot.Position));
                    if (robot.Position == new GridPos(3, 0)) detour = true;
                    if (robot.Outbound != null) Assert.AreSame(robot.Home, robot.Outbound);   // 남의 출고구 일은 안 함
                    if (robot.Cargo == null) continue;
                    Assert.IsFalse(robot.Outbound == first ? a.IsComplete : b.IsComplete);
                }
            }
            Assert.IsTrue(detour);
            Assert.AreEqual(2, deliveries);
            Assert.AreEqual(0, storage.Container.Count);
        }

        private static GameSession Prepare(out StorageFacility storage, out OutboundFacility port)
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var cell = new GridPos(1, 2);
            session.Placement.TryBuild(session.FindSpec("queue"), cell, Direction.Right, out _);
            storage = (StorageFacility)session.Grid.Get(cell);
            port = (OutboundFacility)session.Grid.Get(new GridPos(4, 1));
            return session;
        }

        private static void Advance(GameSession session, int ticks)
        {
            for (int i = 0; i < ticks; i++) session.Tick(0.05f);
        }

        [TestCase(0.25f, 1, 0, 1, 0)]
        [TestCase(1f, 1, 1, 0, 1)]
        [TestCase(1f, 2, 0, 1, 1)]
        public void TimeoutSettlesOnce(float limit, int quantity, int late, int failed, int picked)
        {
            var session = Prepare(out var storage, out var port);
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            port.EnqueueOrder(new Order(1, "A", ItemType.A, OrderKind.Any, ItemShape.None, quantity, 0, limit));
            Advance(session, 60);
            Assert.AreEqual(late, session.Stats.LateDeliveries);
            Assert.AreEqual(late, session.Stats.OrdersCompleted);
            Assert.AreEqual(failed, session.Stats.OrdersFailed);
            Assert.AreEqual(picked, session.Stats.ItemsPicked);
            Assert.AreEqual(1 - picked, storage.Container.Count);
            Assert.AreEqual(late == 1 ? -3f : -6f, session.Stats.SatisfactionDelta);
            Assert.IsEmpty(port.Orders);
        }

        [TestCase(0.3f)]
        [TestCase(1.3f)]
        public void ExpiredStockIsReplacedWithoutLosingOrder(float lifetime)
        {
            var session = Prepare(out var storage, out var port);
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, lifetime), Direction.Left);
            storage.TryAccept(TestItems.MakeItem(2, 0, 30), Direction.Left);
            var order = TestItems.MakeOrder(OrderKind.Any);
            port.EnqueueOrder(order);
            Advance(session, 90);
            Assert.IsTrue(order.IsComplete);
            Assert.AreEqual(1, session.Stats.Discarded);
            Assert.AreEqual(1, session.Stats.ItemsPicked);
        }

        [Test]
        public void BlockedWarehouseIsSkippedUntilPathOpens()
        {
            var session = Prepare(out var storage, out var port);
            for (int y = 0; y < 3; y++) session.Grid.Block(new GridPos(2, y));
            session.StartRun();
            var robot = session.Simulation.Robots[0];
            Assert.IsFalse(robot.CanReach(storage));
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            var order = TestItems.MakeOrder(OrderKind.Any);
            port.EnqueueOrder(order);
            Advance(session, 20);
            Assert.AreEqual(RobotState.Idle, robot.State);
            session.Grid.Unblock(new GridPos(2, 2));
            Advance(session, 60);
            Assert.IsTrue(order.IsComplete);
        }

        private static TransportRobot RobotOf(GameSession session, OutboundFacility port)
        {
            foreach (var robot in session.Simulation.Robots)
                if (robot.Home == port) return robot;
            return null;
        }

        private static int Distance(GridPos a, GridPos b)
            => System.Math.Abs(a.X - b.X) + System.Math.Abs(a.Y - b.Y);
    }
}
