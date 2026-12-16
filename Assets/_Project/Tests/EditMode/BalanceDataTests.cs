using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace Mosaic.Tests
{
    /// <summary>
    /// 5단계 숫자 입력 확인.
    ///  - 종류별 주문 수량(상품 지정만 1~2개)이 지켜지는가 — 코드 규칙
    ///  - 실제 에셋(GameDatabase·BalanceConfig·설비·Day 1~7)이 작업지시서 표와 같은가 — 데이터 오타 잡기
    /// </summary>
    public class BalanceDataTests
    {
        private const string DatabasePath = "Assets/_Project/Data/GameDatabase.asset";

        private static GameDatabase LoadDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            Assert.IsNotNull(db, DatabasePath + " 없음");
            return db;
        }

        // ── 종류별 수량 ──────────────────────────────

        [Test]
        public void QuantityOverride_AppliesOnlyToThatKind()
        {
            // 0초에 주문 40건(상품 지정 반, 아무거나 반). 기본 수량 3~3, 상품 지정만 1~2.
            var day = TestWorld.Day1();
            day.Inbound = new List<InboundPlan>();
            day.Orders = new List<OutboundOrderPlan>
            {
                new OutboundOrderPlan
                {
                    OutboundId = "A", ItemType = ItemType.A, OrderCount = 40,
                    MinQuantity = 3, MaxQuantity = 3, TimeLimit = 30f,
                    StartFraction = 0f, EndFraction = 0f,
                    Mix = new List<OrderWeight>
                    {
                        new OrderWeight { Kind = OrderKind.Shape, Weight = 1f },
                        new OrderWeight { Kind = OrderKind.Any, Weight = 1f },
                    },
                    QuantityOverrides = new List<OrderQuantityOverride>
                    {
                        new OrderQuantityOverride { Kind = OrderKind.Shape, MinQuantity = 1, MaxQuantity = 2 },
                    },
                },
            };

            var s = TestWorld.CreateSession(day);
            var orders = new List<Order>();
            s.Events.OrderCreated += o => orders.Add(o);
            s.Events.OrderDropped += (outbound, o) => orders.Add(o);   // 상한 넘어 돌아간 주문도 수량은 정해져 있음
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);

            Assert.AreEqual(40, orders.Count);
            var shape = orders.Where(o => o.Kind == OrderKind.Shape).ToList();
            var any = orders.Where(o => o.Kind == OrderKind.Any).ToList();
            Assert.IsTrue(shape.Count > 0 && any.Count > 0, "두 종류가 다 나와야 의미 있음");
            Assert.IsTrue(shape.All(o => o.Quantity >= 1 && o.Quantity <= 2), "상품 지정은 1~2개");
            Assert.IsTrue(shape.Any(o => o.Quantity == 2), "상품 지정 2개짜리도 나와야 함(범위 끝 포함)");
            Assert.IsTrue(any.All(o => o.Quantity == 3), "덮어쓰기 없는 종류는 기본 범위");
        }

        [Test]
        public void QuantityRange_FallsBackToPlanDefault()
        {
            var plan = new OutboundOrderPlan { MinQuantity = 1, MaxQuantity = 3 };
            plan.QuantityOverrides.Add(new OrderQuantityOverride { Kind = OrderKind.Shape, MinQuantity = 1, MaxQuantity = 2 });

            plan.GetQuantityRange(OrderKind.Fifo, out int min, out int max);
            Assert.AreEqual((1, 3), (min, max));
            plan.GetQuantityRange(OrderKind.Shape, out min, out max);
            Assert.AreEqual((1, 2), (min, max));

            // 복사본은 목록을 따로 가진다(하루 설정을 고쳐도 원본 에셋이 안 바뀌게).
            var copy = plan.Clone();
            copy.QuantityOverrides[0].MaxQuantity = 5;
            plan.GetQuantityRange(OrderKind.Shape, out _, out max);
            Assert.AreEqual(2, max);
        }

        // ── 실제 에셋 대조 ──────────────────────────────

        [Test]
        public void BalanceConfig_MatchesTable()
        {
            var b = LoadDatabase().Balance;
            Assert.AreEqual(70f, b.StartMoney);
            Assert.AreEqual(1f, b.RewardPerItem);
            Assert.AreEqual(0.32f, b.Belt.SecondsPerTile, 1e-5f);
            Assert.AreEqual(1, b.Belt.ItemsPerTile);
            Assert.AreEqual(0.15f, b.Robot.SecondsPerTile, 1e-5f);
            Assert.AreEqual(0.3f, b.Robot.UnloadSeconds, 1e-5f);
            Assert.AreEqual(0.6f, b.PickCost.TakeSeconds, 1e-5f);
            Assert.AreEqual(0.1f, b.PickCost.PeekSeconds, 1e-5f);
            Assert.AreEqual(0.28f, b.PickCost.ScanSecondsPerItem, 1e-5f);
            Assert.AreEqual(0.1f, b.PickCost.HashLookupSeconds, 1e-5f);
            Assert.AreEqual(0.05f, b.PickCost.HeapSiftSecondsPerLevel, 1e-5f);
            Assert.AreEqual(4, b.MaxPendingOrders);

            var sat = b.Satisfaction;
            Assert.AreEqual(100f, sat.Start);
            Assert.AreEqual(1.5f, sat.OrderCompleted);
            Assert.AreEqual(-6f, sat.OrderFailed);
            Assert.AreEqual(-2f, sat.Violation);
            Assert.AreEqual(-3f, sat.Discarded);
            Assert.AreEqual(-4f, sat.Rejected);
            Assert.AreEqual(-3f, sat.OrderDropped);
            Assert.AreEqual(-0.2f, sat.PerUpkeepDebt, 1e-5f);
            Assert.AreEqual(1f, b.RefundSameDay);
            Assert.AreEqual(0.5f, b.RefundOtherDay);
        }

        [TestCase("belt", 2, 0)]
        [TestCase("junction", 4, 0)]
        [TestCase("sorter.type", 12, 0)]
        [TestCase("splitter", 10, 0)]
        [TestCase("sorter.condition", 15, 0)]
        [TestCase("stack", 15, 2)]   // 기본 창고 자리를 대신함(기본 창고는 게임에서 뺌)
        [TestCase("queue", 30, 4)]
        [TestCase("hash", 50, 8)]
        [TestCase("heap", 60, 10)]
        public void Facility_CostAndUpkeep_MatchTable(string id, int cost, int upkeep)
        {
            var spec = LoadDatabase().FindFacility(id)?.Spec;
            Assert.IsNotNull(spec, id + " 설비 없음");
            Assert.AreEqual(cost, spec.BuildCost, id + " 설치비");
            Assert.AreEqual(upkeep, spec.DailyUpkeep, id + " 유지비");
        }

        [Test]
        public void Facility_Capacities_MatchTable()
        {
            var db = LoadDatabase();
            Assert.AreEqual(6, db.FindFacility("inbound").Spec.Capacity, "입고구 대기");
            foreach (var id in new[] { "stack", "queue", "hash", "heap" })
                Assert.AreEqual(30, db.FindFacility(id).Spec.Capacity, id + " 용량");
        }

        // Day | 새로 열림 | 지원금 | 유통기한 수(0 = 없음) | 입고 종류당 | 주문 출고구당 | 모양 표시
        [TestCase(1, "belt,junction,sorter.type,stack", 0, 0, 36, 17, false)]
        [TestCase(2, "queue", 0, 0, 40, 19, false)]
        [TestCase(3, "heap", 60, 3, 44, 21, false)]
        [TestCase(4, "sorter.condition", 0, 3, 44, 21, false)]
        [TestCase(5, "", 60, 25, 46, 22, false)]
        [TestCase(6, "hash", 0, 0, 48, 23, true)]
        [TestCase(7, "", 0, 0, 48, 23, true)]   // 스택이 Day 1로 옮겨 가 해금 없음(새 내용은 밸런스 단계에서)
        public void Day_MatchesTable(int dayNumber, string unlocks, int subsidy, int lifetimeCount, int inboundPerType, int ordersPerOutbound, bool showShapes)
        {
            var d = LoadDatabase().FindDay(dayNumber)?.Settings;
            Assert.IsNotNull(d, $"Day {dayNumber} 없음");

            Assert.AreEqual(80f, d.DurationSeconds);
            Assert.AreEqual(subsidy, d.Subsidy);
            var expectedUnlocks = unlocks.Length == 0 ? new string[0] : unlocks.Split(',');
            CollectionAssert.AreEquivalent(expectedUnlocks, d.UnlockFacilityIds);
            Assert.AreEqual(lifetimeCount, d.Lifetimes.Count);
            Assert.AreEqual(lifetimeCount > 0, d.HasLifetimes);
            Assert.AreEqual(showShapes, d.ShowShapes);

            foreach (var type in new[] { ItemType.A, ItemType.B })
            {
                var inbound = d.Inbound.Where(p => p.Type == type).ToList();
                Assert.AreEqual(inboundPerType, inbound.Sum(p => p.Count), $"입고 {type}");
                Assert.IsTrue(inbound.All(p => p.Distribution == ScheduleDistribution.Sine && p.SinePhase == 0f));
            }

            foreach (var outboundId in new[] { "A", "B" })
            {
                var plan = d.Orders.Single(o => o.OutboundId == outboundId);
                Assert.AreEqual(outboundId == "A" ? ItemType.A : ItemType.B, plan.ItemType);
                Assert.AreEqual(ordersPerOutbound, plan.OrderCount, $"주문 {outboundId}");
                Assert.AreEqual(18f, plan.TimeLimit);
                Assert.AreEqual(ScheduleDistribution.Sine, plan.Distribution);
                Assert.AreEqual(0.5f, plan.SinePhase);
                Assert.AreEqual(100f, plan.Mix.Sum(w => w.Weight), 1e-3f, "구성 합 100");
                plan.GetQuantityRange(OrderKind.Any, out int min, out int max);
                Assert.AreEqual((1, 3), (min, max));
                plan.GetQuantityRange(OrderKind.Shape, out min, out max);
                Assert.AreEqual((1, 2), (min, max));
            }
        }

        [Test]
        public void Day5_Lifetimes_30To150_Every5()
        {
            var d = LoadDatabase().FindDay(5).Settings;
            CollectionAssert.AreEqual(Enumerable.Range(0, 25).Select(i => 30f + 5f * i).ToList(), d.Lifetimes);
        }

        [Test]
        public void Splitter_NotUnlockedInDays1To7()
        {
            var db = LoadDatabase();
            for (int day = 1; day <= 7; day++)
                CollectionAssert.DoesNotContain(db.FindDay(day).Settings.UnlockFacilityIds, "splitter", $"Day {day}");
        }

        private static GameSession StartPlayground(GameDatabase db)
        {
            var session = new GameSession(new GameSessionSetup
            {
                IsPlayground = true, Balance = db.Balance, Map = db.PlaygroundMap,
                Catalog = db.Facilities.Select(d => d.Spec).ToList(), Days = db.CreateDayProvider()
            });
            session.StartNewGame();
            return session;
        }

        [Test]
        public void Playground_UsesLargerMapWithDocksAtEdgesAndFreeCorners()
        {
            var db = LoadDatabase();
            var s = StartPlayground(db);
            Assert.AreEqual((16, 9), (db.Map.Width, db.Map.Height));
            Assert.AreEqual((32, 18), (s.Grid.Width, s.Grid.Height));
            Assert.AreEqual(3, s.Grid.Facilities.Count);
            Assert.IsInstanceOf<InboundFacility>(s.Grid.Get(new GridPos(0, 9)));
            Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(new GridPos(31, 13)));
            Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(new GridPos(31, 4)));
            foreach (int x in new[] { 0, 31 })
            foreach (int y in new[] { 0, 17 })
                Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(s.FindSpec("belt"),
                    new GridPos(x, y), Direction.Right, out _));
        }

        [TestCase("basic")]
        [TestCase("queue")]
        [TestCase("heap")]
        public void RectangularStorage_RotatesAtomicallyAndCanBeRemovedFromEitherCell(string id)
        {
            var s = StartPlayground(LoadDatabase());
            var spec = s.FindSpec(id);
            var p = new GridPos(7, 4);
            var top = new GridPos(7, 5);
            var right = new GridPos(8, 4);
            var count = s.Grid.Facilities.Count;
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(spec, p, Direction.Up, out var f));
            Assert.AreSame(f, s.Grid.Get(top));
            Assert.AreEqual(BuildCheck.Occupied, s.Placement.CanBuild(s.FindSpec("belt"), top));
            s.Grid.Block(right);
            Assert.AreEqual(BuildCheck.Blocked, s.Placement.TryRotate(top));
            Assert.AreEqual(Direction.Up, f.Facing);
            Assert.AreSame(f, s.Grid.Get(top));
            s.Grid.Unblock(right);
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryRotate(top));
            Assert.AreSame(f, s.Grid.Get(right));
            Assert.IsTrue(s.Grid.IsFree(top));
            Assert.AreEqual(count + 1, s.Grid.Facilities.Count);
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(right, out _));
            Assert.IsTrue(s.Grid.IsFree(p) && s.Grid.IsFree(right));
            Assert.AreEqual(count, s.Grid.Facilities.Count);
            var edge = new GridPos(s.Grid.Width - 1, s.Grid.Height / 2);
            Assert.AreEqual(BuildCheck.OutOfBounds, s.Placement.CanBuild(spec, edge, Direction.Right));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.CanBuild(spec, edge, Direction.Up));
        }

        [Test]
        public void RealData_Day1_RunsOnStartingLayout()
        {
            // 실제 에셋으로 새 게임 → 시작 배치 그대로 Day 1을 돌린다. 입고 72개가 다 나오고 주문이 처리되는지 확인.
            // 거부·실패 수는 밸런스 결과라 여기서 고정하지 않는다(숫자는 테스트 출력으로 본다).
            var db = LoadDatabase();
            var s = new GameSession(new GameSessionSetup
            {
                Balance = db.Balance,
                Days = db.CreateDayProvider(),
                Catalog = db.Facilities.Where(f => f != null).Select(f => f.Spec).ToList(),
                Map = db.Map,
            });
            CollectionAssert.DoesNotContain(db.FindDay(1).Settings.UnlockFacilityIds, "basic");
            var stack = db.FindFacility("stack");
            Assert.IsNotNull(stack);
            Assert.IsInstanceOf<StorageFacilityView>(stack.Prefab);
            Assert.IsNotNull(((StorageFacilityView)stack.Prefab).PlacementModel);
            s.StartNewGame();
            foreach (int y in new[] { 6, 2 })
            {
                var storage = s.Grid.Get(new GridPos(13, y)) as StorageFacility;
                Assert.IsNotNull(storage);
                Assert.AreEqual("stack", storage.Spec.Id);
                Assert.IsInstanceOf<StackContainer>(storage.Container);
            }
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);

            var st = s.Stats;
            UnityEngine.Debug.Log($"[Day 1 실제 데이터] 입고 {st.ItemsIn} 거부 {st.Rejected} 완료 {st.OrdersCompleted} 실패 {st.OrdersFailed} 돌아감 {st.OrdersDropped} 돈 {s.Economy.Money} 만족도 {s.Satisfaction.Value}");
            Assert.AreEqual(72, st.ItemsIn + st.Rejected, "Day 1 입고 36 + 36");
            Assert.Greater(st.OrdersCompleted, 0);
        }
    }
}
