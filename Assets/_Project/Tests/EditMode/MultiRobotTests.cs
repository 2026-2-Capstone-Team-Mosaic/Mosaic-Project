using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class MultiRobotTests
    {
        private static readonly GridPos PortA = new GridPos(4, 1);
        private static readonly GridPos PortB = new GridPos(7, 1);
        private static readonly GridPos Warehouse = new GridPos(1, 2);

        [Test]
        public void FleetSizeDoesNotChangeWhenAddingOrRemovingPorts()
        {
            var session = CreateSessionWithBuildablePort();
            session.Settings.Robot.Count = 1;
            session.StartNewGame();
            var robots = session.Simulation.Robots;
            var first = robots[0];
            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(session.FindSpec("port"), PortB, Direction.Right, out _));
            Assert.AreEqual(1, robots.Count);
            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryDemolish(PortB, out _));
            Assert.AreSame(first, robots[0]);
        }

        [Test]
        public void OneRobotVisitsOldestHeadThenReturnsToOtherPort()
        {
            var session = PrepareTwoPorts(out var storage, out var a, out var b);
            session.Settings.Robot.Count = 1;
            session.StartRun();
            var robot = session.Simulation.Robots[0];
            Assert.AreEqual(1, Distance(robot.Position, PortA));
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            storage.TryAccept(TestItems.MakeItem(2, 0, 30), Direction.Left);
            b.EnqueueOrder(new Order(1, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30));
            a.EnqueueOrder(new Order(2, "A", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0.01f, 30));
            var delivered = new List<OutboundFacility>();
            session.Events.OrderCompleted += (port, order) => delivered.Add(port);
            session.Tick(0.05f);
            Assert.AreSame(b, robot.Outbound);
            Assert.AreEqual(RobotState.ToOutbound, robot.State);
            for (int i = 0; i < 280 && delivered.Count < 2; i++) session.Tick(0.05f);
            CollectionAssert.AreEqual(new[] { b, a }, delivered);
        }

        [Test]
        public void MissingHeadDoesNotAllowOvertakingAndTimeoutWakesDispatch()
        {
            var session = PrepareTwoPorts(out var storage, out var a, out var b);
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            storage.TryAccept(TestItems.MakeItem(2, 0, 30), Direction.Left);
            a.EnqueueOrder(new Order(1, "A", ItemType.B, OrderKind.Any, ItemShape.None, 1, 0, 5));
            var next = new Order(2, "A", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30);
            a.EnqueueOrder(next);
            b.EnqueueOrder(new Order(3, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30));
            for (int i = 0; i < 95; i++)
            {
                session.Tick(0.05f);
                Assert.IsFalse(a.IsBusy);
            }
            Assert.IsEmpty(b.Orders);
            for (int i = 0; i < 130 && !next.IsComplete; i++) session.Tick(0.05f);
            Assert.IsTrue(next.IsComplete);
            Assert.AreEqual(1, session.Stats.OrdersFailed);
        }

        [Test]
        public void EqualTimePrefersNearestPortAndLocksItUntilUnload()
        {
            var session = PrepareTwoPorts(out var storage, out var a, out var b);
            session.Settings.Robot.Count = 1;
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            b.EnqueueOrder(new Order(1, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30));
            a.EnqueueOrder(new Order(2, "A", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30));
            session.Tick(0.05f);
            Assert.IsTrue(a.IsBusy);
            Assert.IsFalse(b.IsBusy);
            Assert.AreSame(a, session.Simulation.Robots[0].Outbound);
            for (int i = 0; i < 90 && a.Orders.Count > 0; i++)
            {
                Assert.IsTrue(a.IsBusy);
                session.Tick(0.05f);
            }
            Assert.IsFalse(a.IsBusy);
            Assert.IsEmpty(a.Orders);
        }

        [Test]
        public void TwoRobotsReserveDistinctStockAndNeverShareACell()
        {
            var session = PrepareTwoPorts(out var first, out var a, out var b);
            var second = (StorageFacility)session.Placement.PlaceFixed(
                session.FindSpec("queue"), new GridPos(6, 0), Direction.Right, "");
            session.StartRun();
            first.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            second.TryAccept(TestItems.MakeItem(2, 0, 30), Direction.Left);
            a.EnqueueOrder(TestItems.MakeOrder(OrderKind.Any));
            b.EnqueueOrder(new Order(2, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30));
            var robots = session.Simulation.Robots;
            session.Tick(0.05f);
            Assert.IsTrue(a.IsBusy && b.IsBusy);
            Assert.AreSame(a, robots[0].Outbound);
            Assert.AreSame(b, robots[1].Outbound);
            var items = new HashSet<Item>();
            session.Events.ItemPicked += (port, order, result) => items.Add(result.Item);
            for (int i = 0; i < 200 && items.Count < 2; i++)
            {
                session.Tick(0.05f);
                Assert.AreNotEqual(robots[0].Position, robots[1].Position);
            }
            Assert.AreEqual(2, items.Count);
            Assert.AreEqual(2, session.Stats.OrdersCompleted);
        }

        [Test]
        public void SameItemIsTakenOnlyOnce()
        {
            var session = PrepareTwoPorts(out var storage, out var a, out var b);
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);   // 물건은 딱 하나
            var orderA = new Order(1, "A", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30);
            var orderB = new Order(2, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30);
            a.EnqueueOrder(orderA);
            b.EnqueueOrder(orderB);   // 같은 틱에 두 로봇이 같은 물건을 고른다

            session.Tick(0.05f);
            Assert.IsTrue(a.IsBusy ^ b.IsBusy);
            for (int i = 0; i < 299; i++) session.Tick(0.05f);   // 15초: 제한 시간(30초) 전

            Assert.AreEqual(1, session.Stats.ItemsPicked);
            Assert.AreEqual(1, session.Stats.OrdersCompleted);
            Assert.AreEqual(0, storage.Container.Count);
            Assert.IsTrue(orderA.IsComplete ^ orderB.IsComplete, "둘 중 하나만 완료");
            foreach (var robot in session.Simulation.Robots)
                Assert.IsNull(robot.Cargo, "못 가져간 로봇은 빈손으로 대기");
        }

        [Test]
        public void ParksWhereMostStoragesAreReachable()
        {
            //   y=2:  .  .  #  .  .  . [창고] .
            //   y=1: [입고] . # (3,1)[A]  .  .  .     (3,1) = 출고구 뒤(첫 후보)인데 막힌 구석
            //   y=0:  .  .  .  #  .  .  .  .
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            session.Grid.Block(new GridPos(2, 1));
            session.Grid.Block(new GridPos(3, 0));
            session.Grid.Block(new GridPos(3, 2));
            var cell = new GridPos(6, 2);
            session.Placement.TryBuild(session.FindSpec("queue"), cell, Direction.Right, out _);
            var storage = (StorageFacility)session.Grid.Get(cell);
            session.StartRun();

            var robot = session.Simulation.Robots[0];
            Assert.AreNotEqual(new GridPos(3, 1), robot.Position, "창고에 못 닿는 구석엔 안 선다");
            Assert.AreEqual(new GridPos(4, 2), robot.Position, "창고에 닿는 칸 중 먼저 본 칸(위)");
            Assert.IsTrue(robot.CanReach(storage));

            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            var order = TestItems.MakeOrder(OrderKind.Any);
            ((OutboundFacility)session.Grid.Get(PortA)).EnqueueOrder(order);
            for (int i = 0; i < 200 && !order.IsComplete; i++) session.Tick(0.05f);
            Assert.IsTrue(order.IsComplete);
        }

        // ---------- 도우미 ----------

        private static GameSession PrepareTwoPorts(out StorageFacility storage, out OutboundFacility a, out OutboundFacility b)
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            a = (OutboundFacility)session.Grid.Get(PortA);
            b = (OutboundFacility)session.Placement.PlaceFixed(session.FindSpec("outbound"), PortB, Direction.Right, "B");
            session.Placement.TryBuild(session.FindSpec("queue"), Warehouse, Direction.Right, out _);
            storage = (StorageFacility)session.Grid.Get(Warehouse);
            return session;
        }

        private static GameSession CreateSessionWithBuildablePort()
        {
            var day1 = TestWorld.Day1();
            day1.UnlockFacilityIds.Add("port");
            var catalog = TestWorld.Catalog();
            catalog.Add(TestWorld.Spec("port", FacilityTypeKeys.Outbound, cost: 0));
            return new GameSession(new GameSessionSetup
            {
                Balance = new BalanceSettings(),
                Days = new ScriptedDayProvider(new[] { day1 }, new RandomDayProvider(day1, 1)),
                Catalog = catalog,
                Map = new MapLayout
                {
                    Width = 8,
                    Height = 3,
                    Fixed = new List<FixedPlacement>
                    {
                        new FixedPlacement { FacilityId = "inbound", Position = new GridPos(0, 1), Facing = Direction.Right },
                        new FixedPlacement { FacilityId = "outbound", Position = PortA, Facing = Direction.Right, Tag = "A" },
                    },
                },
            });
        }

        private static int Distance(GridPos p, GridPos q)
            => System.Math.Abs(p.X - q.X) + System.Math.Abs(p.Y - q.Y);
    }
}
