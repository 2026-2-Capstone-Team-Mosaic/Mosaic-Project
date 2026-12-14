using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 출고구마다 운반 로봇 한 대.
    ///   - 출고구 수만큼 로봇이 생기고, 출고구를 치우면 그 로봇도 빠진다.
    ///   - 각 로봇은 자기 출고구(Home) 주문만 처리한다.
    ///   - 두 로봇이 같은 물건을 노려도 물건은 한 번만 나간다.
    ///
    /// 맵(TestWorld, 8×3)에 출고구 B를 (7,1)에 더하고, 창고는 (1,2)에 둔다:
    ///   y=2:  .  [창고] .  .  .  .  .  .
    ///   y=1: [입고]  .  .  . [A]  .  . [B]
    ///   y=0:  .   .  .  .  .  .  .  .
    /// </summary>
    public class MultiRobotTests
    {
        private static readonly GridPos PortA = new GridPos(4, 1);
        private static readonly GridPos PortB = new GridPos(7, 1);
        private static readonly GridPos Warehouse = new GridPos(1, 2);

        [Test]
        public void OneRobotPerOutbound()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var robots = session.Simulation.Robots;
            Assert.AreEqual(1, robots.Count);
            var first = robots[0];
            Assert.AreSame(session.Grid.Get(PortA), first.Home);

            var b = (OutboundFacility)session.Placement.PlaceFixed(session.FindSpec("outbound"), PortB, Direction.Right, "B");
            Assert.AreEqual(2, robots.Count);
            Assert.AreSame(first, robots[0], "이미 있던 출고구의 로봇은 새로 만들지 않는다");
            Assert.AreSame(b, robots[1].Home);
            Assert.AreEqual(1, Distance(robots[1].Position, PortB), "자기 출고구 옆에 대기");

            session.StartRun();
            Assert.AreEqual(2, robots.Count, "운영 시작해도 수는 그대로");
        }

        [Test]
        public void RemovingOutboundRemovesItsRobot()
        {
            // 철거 가능한 출고구가 있어야 해서 카탈로그에 "port"(플레이어가 짓는 출고구)를 더한다.
            var session = CreateSessionWithBuildablePort();
            session.StartNewGame();
            var robots = session.Simulation.Robots;
            var first = robots[0];

            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(session.FindSpec("port"), PortB, Direction.Right, out _));
            Assert.AreEqual(2, robots.Count);

            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryDemolish(PortB, out _));
            Assert.AreEqual(1, robots.Count);
            Assert.AreSame(first, robots[0]);

            // 빠진 로봇이 남긴 게 없어서 하루가 정상으로 돈다.
            TestWorld.BuildLine(session, "queue");
            session.StartRun();
            TestWorld.RunUntilPhaseChanges(session);
            Assert.AreNotEqual(GamePhaseId.Run, session.Flow.CurrentId);
        }

        [Test]
        public void EachRobotServesOnlyItsOwnOutbound()
        {
            var session = PrepareTwoPorts(out var storage, out var a, out var b);
            session.StartRun();
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            var order = new Order(1, "B", ItemType.A, OrderKind.Any, ItemShape.None, 1, 0, 30);
            b.EnqueueOrder(order);   // B에만 주문

            var robotA = RobotOf(session, a);
            var parkedA = robotA.Position;
            for (int i = 0; i < 300 && !order.IsComplete; i++)
            {
                session.Tick(0.05f);
                Assert.AreEqual(RobotState.Idle, robotA.State, "A 로봇은 B 주문을 가져가지 않는다");
                Assert.AreEqual(parkedA, robotA.Position);
            }
            Assert.IsTrue(order.IsComplete, "B 로봇이 배달");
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

            for (int i = 0; i < 300; i++) session.Tick(0.05f);   // 15초: 제한 시간(30초) 전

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

        private static TransportRobot RobotOf(GameSession session, OutboundFacility port)
        {
            foreach (var robot in session.Simulation.Robots)
                if (robot.Home == port) return robot;
            return null;
        }

        private static int Distance(GridPos p, GridPos q)
            => System.Math.Abs(p.X - q.X) + System.Math.Abs(p.Y - q.Y);
    }
}
