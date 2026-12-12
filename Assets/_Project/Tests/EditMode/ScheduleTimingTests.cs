using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 입고·주문 시각의 사인파 분포(웹 v2 기준: 하루 80초, 주기 80초, 진폭 1).
    ///  - 입고(위상 0)는 하루 전반에, 주문(위상 0.5)은 후반에 몰리는가
    ///  - 같은 시드면 같은 일정표가 나오는가(재현성)
    ///  - 균등(Uniform)으로 둔 데이터는 예전과 같은 시각이 나오는가
    /// </summary>
    public class ScheduleTimingTests
    {
        private const float Day = 80f;

        // 80초, 입고 40개·주문 40건을 하루 전체(0~1)에 사인파로 뿌리는 날.
        private static DaySettings SineDay()
        {
            var day = TestWorld.Day1();
            day.DurationSeconds = Day;
            day.Inbound = new List<InboundPlan>
            {
                new InboundPlan
                {
                    Type = ItemType.A, Count = 40, StartFraction = 0f, EndFraction = 1f,
                    Distribution = ScheduleDistribution.Sine, SinePhase = 0f, SineAmplitude = 1f,
                },
            };
            day.Orders = new List<OutboundOrderPlan>
            {
                new OutboundOrderPlan
                {
                    OutboundId = "A", ItemType = ItemType.A, OrderCount = 40,
                    MinQuantity = 1, MaxQuantity = 1, TimeLimit = 18f,
                    StartFraction = 0f, EndFraction = 1f,
                    Distribution = ScheduleDistribution.Sine, SinePhase = 0.5f, SineAmplitude = 1f,
                    Mix = new List<OrderWeight> { new OrderWeight { Kind = OrderKind.Any, Weight = 1f } },
                },
            };
            return day;
        }

        // 하루를 끝까지 돌리고 물건·주문이 나온 시각을 모은다.
        // 창고가 없어서 입고 거부·주문 실패가 잔뜩 나므로, 중간에 게임 오버가 안 되게 감점을 0으로 둔다.
        // 거부·돌아간 것도 "그 시각에 나왔다"는 건 같으니 같이 센다.
        private static (List<float> inbound, List<float> orders) RunAndRecord()
        {
            var s = TestWorld.CreateSession(SineDay());
            var sat = s.Settings.Satisfaction;
            sat.Rejected = sat.OrderFailed = sat.OrderDropped = 0f;

            var inbound = new List<float>();
            var orders = new List<float>();
            s.Events.ItemSpawned += (item, at) => inbound.Add(s.Simulation.Now);
            s.Events.ItemRejected += (item, at) => inbound.Add(s.Simulation.Now);
            s.Events.OrderCreated += order => orders.Add(s.Simulation.Now);
            s.Events.OrderDropped += (o, order) => orders.Add(s.Simulation.Now);

            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.AreEqual(GamePhaseId.Result, s.Flow.CurrentId);
            return (inbound, orders);
        }

        [Test]
        public void Sine_InboundEarly_OrdersLate()
        {
            var (inbound, orders) = RunAndRecord();

            Assert.AreEqual(40, inbound.Count);
            Assert.AreEqual(40, orders.Count);
            // 이론 평균: 입고 40 − 80/2π ≈ 27.3초, 주문 40 + 80/2π ≈ 52.7초.
            Assert.Less(inbound.Average(), Day / 2f);
            Assert.Greater(orders.Average(), Day / 2f);
        }

        [Test]
        public void Sine_SameSeed_SameSchedule()
        {
            var first = RunAndRecord();
            var second = RunAndRecord();

            CollectionAssert.AreEqual(first.inbound, second.inbound);
            CollectionAssert.AreEqual(first.orders, second.orders);
        }

        [Test]
        public void Uniform_MatchesOldSampling()
        {
            // 예전 코드: rng.Range(start, end) * 하루길이. 균등이면 난수 소비까지 똑같아야 한다.
            var oldRng = new SeededRandom(1234);
            var newRng = new SeededRandom(1234);
            for (int i = 0; i < 50; i++)
            {
                float expected = oldRng.Range(0.3f, 0.9f) * 60f;
                float actual = ScheduleTiming.Sample(newRng, ScheduleDistribution.Uniform, 0.3f, 0.9f, 0f, 1f, 60f);
                Assert.AreEqual(expected, actual);
            }
        }

        [Test]
        public void SineDensity_PeaksAndZeros()
        {
            // 위상 0: 1/4 지점이 최대(2), 3/4 지점이 0.
            Assert.AreEqual(2f, ScheduleTiming.SineDensity(0.25f, 0f, 1f), 1e-4f);
            Assert.AreEqual(0f, ScheduleTiming.SineDensity(0.75f, 0f, 1f), 1e-4f);
            // 위상 0.5: 반대.
            Assert.AreEqual(0f, ScheduleTiming.SineDensity(0.25f, 0.5f, 1f), 1e-4f);
            Assert.AreEqual(2f, ScheduleTiming.SineDensity(0.75f, 0.5f, 1f), 1e-4f);
            // 진폭이 1보다 커도 음수는 안 나온다.
            Assert.AreEqual(0f, ScheduleTiming.SineDensity(0.75f, 0f, 2f), 1e-4f);
        }
    }
}
