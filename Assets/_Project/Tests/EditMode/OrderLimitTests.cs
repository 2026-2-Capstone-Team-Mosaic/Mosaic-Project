using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 출고구 대기 주문 상한(BalanceSettings.MaxPendingOrders = 4)과 "고객이 돌아감"(−3).
    /// 창고를 안 깔아서 출고구가 아무것도 못 꺼내게 하고, 주문을 전부 0초에 몰아 넣는다
    /// → 대기 주문이 줄지 않으니 상한을 넘는 주문은 전부 돌아가야 한다.
    /// </summary>
    public class OrderLimitTests
    {
        // 0초에 주문 count개가 출고구 A로 한꺼번에 들어오는 날. 입고는 없음.
        private static DaySettings BurstDay(int count)
        {
            var day = TestWorld.Day1();
            day.Inbound = new List<InboundPlan>();
            day.Orders = new List<OutboundOrderPlan>
            {
                new OutboundOrderPlan
                {
                    OutboundId = "A", ItemType = ItemType.A, OrderCount = count,
                    MinQuantity = 1, MaxQuantity = 1, TimeLimit = 30f,   // 시간 초과(−6)가 섞이지 않게 넉넉히
                    StartFraction = 0f, EndFraction = 0f,
                    Mix = new List<OrderWeight> { new OrderWeight { Kind = OrderKind.Any, Weight = 1f } },
                },
            };
            return day;
        }

        // 새 게임 → 아무것도 안 짓고 운영 시작 → 1초 진행.
        private static GameSession RunOneSecond(int orderCount)
        {
            var s = TestWorld.CreateSession(BurstDay(orderCount));
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);
            return s;
        }

        private static OutboundFacility OutboundA(GameSession s)
            => s.Grid.Facilities.OfType<OutboundFacility>().Single(o => o.OutboundId == "A");

        [Test]
        public void FifthOrder_IsDropped_WithPenalty()
        {
            var s = RunOneSecond(5);

            Assert.AreEqual(4, OutboundA(s).Orders.Count);          // 상한까지만 쌓임
            Assert.AreEqual(1, s.Stats.OrdersDropped);
            Assert.AreEqual(1, s.Stats.DroppedByOutbound["A"]);
            Assert.AreEqual(0, s.Stats.OrdersFailed);               // 시간 초과와는 별개
            Assert.AreEqual(100f - 3f, s.Satisfaction.Value, 0.001f);
        }

        [Test]
        public void UnderLimit_AllOrdersQueued_NoPenalty()
        {
            var s = RunOneSecond(4);

            Assert.AreEqual(4, OutboundA(s).Orders.Count);
            Assert.AreEqual(0, s.Stats.OrdersDropped);
            Assert.AreEqual(100f, s.Satisfaction.Value, 0.001f);
        }

        [Test]
        public void DroppedOrder_RaisesEvent_NotOrderCreated()
        {
            var s = TestWorld.CreateSession(BurstDay(6));
            int created = 0, dropped = 0;
            s.Events.OrderCreated += o => created++;
            s.Events.OrderDropped += (o, order) => dropped++;

            s.StartNewGame();
            s.StartRun();
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);

            Assert.AreEqual(4, created);
            Assert.AreEqual(2, dropped);
        }
    }
}
