using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 4단계: 출고구가 열리는 Day(MapLayout.Fixed.OpenDay).
    ///  - 열리기 전: 자리는 차지하지만 주문을 안 받고, 로봇도 그 옆에 서지 않는다
    ///  - 열리는 Day부터 평소처럼
    ///  - 재도전(출고구를 새로 만듦) 뒤에도 같은 상태
    /// 맵은 StartingLayoutTests.WebMap (A 위, B 아래), B만 Day 2에 열린다.
    /// </summary>
    public class OutboundOpenDayTests
    {
        private static DaySettings Day(int number) => new DaySettings
        {
            Day = number,
            DurationSeconds = 30f,
            UnlockFacilityIds = new List<string> { "belt", "stack" },
            Lifetimes = new List<float> { 100f },
            Inbound = new List<InboundPlan>(),
            Orders = new List<OutboundOrderPlan>
            {
                Orders("A"),
                Orders("B"),
            },
        };

        private static OutboundOrderPlan Orders(string outboundId) => new OutboundOrderPlan
        {
            OutboundId = outboundId, ItemType = ItemType.A, OrderCount = 3,
            MinQuantity = 1, MaxQuantity = 1, TimeLimit = 30f,
            StartFraction = 0f, EndFraction = 0f,
            Mix = new List<OrderWeight> { new OrderWeight { Kind = OrderKind.Any, Weight = 1f } },
        };

        private static GameSession CreateSession()
        {
            var catalog = TestWorld.Catalog();
            catalog.Add(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter, 12));
            var map = StartingLayoutTests.WebMap();
            map.Fixed.Single(f => f.Tag == "B").OpenDay = 2;

            var day1 = Day(1);
            return new GameSession(new GameSessionSetup
            {
                Balance = new BalanceSettings(),
                Days = new ScriptedDayProvider(new[] { day1, Day(2) }, new RandomDayProvider(day1, 1)),
                Catalog = catalog,
                Map = map,
            });
        }

        private static OutboundFacility Port(GameSession s, string id)
            => s.Grid.OfType<OutboundFacility>().Single(o => o.OutboundId == id);

        // 운영을 조금 돌려서 출고구별 주문 수(받은 것 + 돌아간 것)를 센다.
        private static Dictionary<string, int> RunOrders(GameSession s)
        {
            var count = new Dictionary<string, int> { ["A"] = 0, ["B"] = 0 };
            s.Events.OrderCreated += o => count[o.OutboundId]++;
            s.Events.OrderDropped += (port, o) => count[o.OutboundId]++;
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);
            return count;
        }

        [Test]
        public void BeforeOpenDay_OutboundTakesNoOrdersAndNoParkedRobot()
        {
            var s = CreateSession();
            s.StartNewGame(1);

            var a = Port(s, "A");
            var b = Port(s, "B");
            Assert.IsTrue(a.IsOpen);
            Assert.IsFalse(b.IsOpen, "B는 Day 2에 열림");
            Assert.AreEqual(2, b.OpenDay);

            // 로봇은 열린 A 쪽에만 선다(A는 위 y=6, B는 아래 y=2).
            foreach (var robot in s.Simulation.Robots)
                Assert.Greater(robot.Position.Y, 4, "닫힌 B 옆에 주차하면 안 됨: " + robot.Position);

            var count = RunOrders(s);
            Assert.AreEqual(3, count["A"]);
            Assert.AreEqual(0, count["B"], "닫힌 출고구는 주문을 안 받는다");
        }

        [Test]
        public void OnOpenDay_OutboundWorksAsUsual()
        {
            var s = CreateSession();
            s.StartNewGame(2);

            Assert.IsTrue(Port(s, "B").IsOpen);
            var count = RunOrders(s);
            Assert.AreEqual(3, count["A"]);
            Assert.AreEqual(3, count["B"]);
        }

        [Test]
        public void RetryRun_KeepsOutboundClosed()
        {
            var s = CreateSession();
            s.StartNewGame(1);
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.IsTrue(s.RetryRun());

            Assert.IsFalse(Port(s, "B").IsOpen, "재도전으로 새로 만든 출고구도 닫혀 있어야 함");
            Assert.AreEqual(2, Port(s, "B").OpenDay);
        }
    }
}
