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
            var hash = db.FindFacility("hash");
            Assert.AreEqual("해시 분류기", hash.Spec.DisplayName);
            Assert.AreEqual(FacilityTypeKeys.HashSorter, hash.Spec.TypeKey);
            Assert.AreEqual(1, hash.Spec.Capacity);
            Assert.IsInstanceOf<TransportFacilityView>(hash.Prefab);
            Assert.IsNotNull(hash.Prefab.PlacementModel);
            foreach (var id in new[] { "stack", "queue", "heap" })
                Assert.AreEqual(30, db.FindFacility(id).Spec.Capacity, id + " 용량");
        }

        // Day | 새로 열림 | 지원금 | 유통기한 수(0 = 없음) | 입고 종류당 | 주문 출고구당 | 모양 표시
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

        // Day 재설계(6단계): 물건별 고정 주문 방식, 출고구는 A부터(B는 Day 3에 열림).
        // Day | 새로 열림 | 물건(글자) | 출고구 | 출고구당 주문 | 최대 수량
        [TestCase(1, "belt,stack", "A", "A", 12, 2)]
        [TestCase(2, "sorter.type,junction", "AB", "A", 14, 3)]
        public void RedesignedDay_MatchesTable(int dayNumber, string unlocks, string items, string outbounds,
            int ordersPerOutbound, int maxQuantity)
        {
            var db = LoadDatabase();
            var d = db.FindDay(dayNumber)?.Settings;
            Assert.IsNotNull(d, $"Day {dayNumber} 없음");

            Assert.AreEqual(80f, d.DurationSeconds);
            CollectionAssert.AreEquivalent(unlocks.Split(','), d.UnlockFacilityIds);
            Assert.IsFalse(d.HasLifetimes, "유통기한은 상하는 물건 목록 값만 쓴다");
            Assert.IsFalse(d.ShowShapes);

            var types = items.Select(c => (ItemType)(c - 'A')).ToList();
            CollectionAssert.AreEquivalent(types, d.Inbound.Select(p => p.Type).Distinct());
            CollectionAssert.AreEquivalent(outbounds.Select(c => c.ToString()), d.Orders.Select(o => o.OutboundId).Distinct());

            foreach (var id in outbounds.Select(c => c.ToString()))
                Assert.AreEqual(ordersPerOutbound, d.Orders.Where(o => o.OutboundId == id).Sum(o => o.OrderCount), $"주문 {id}");

            foreach (var plan in d.Orders)
            {
                Assert.IsEmpty(plan.Mix, "주문 방식은 물건 목록을 따른다");
                Assert.AreEqual(18f, plan.TimeLimit);
                Assert.AreEqual((1, maxQuantity), (plan.MinQuantity, plan.MaxQuantity));
                // 출고구가 그날 열려 있어야 주문이 들어온다.
                var port = db.Map.Fixed.Single(f => f.Tag == plan.OutboundId);
                Assert.LessOrEqual(port.OpenDay, dayNumber, $"출고구 {plan.OutboundId}");
            }

            // 입고는 주문에 필요한 평균 수량보다 넉넉하게(1.1배 이상).
            foreach (var type in types)
            {
                float demand = d.Orders.Where(o => o.ItemType == type)
                    .Sum(o => o.OrderCount * (o.MinQuantity + o.MaxQuantity) / 2f);
                int supply = d.Inbound.Where(p => p.Type == type).Sum(p => p.Count);
                Assert.GreaterOrEqual(supply, demand * 1.1f, $"입고 {type}");
            }
        }

        [Test]
        public void DayMap_OutboundBOpensOnDay3_AndStartsWithOneLane()
        {
            var map = LoadDatabase().Map;
            Assert.AreEqual(1, map.Fixed.Single(f => f.Tag == "A").OpenDay);
            Assert.AreEqual(3, map.Fixed.Single(f => f.Tag == "B").OpenDay);
            Assert.IsFalse(map.Starting.Any(p => p.FacilityId.StartsWith("sorter")), "Day 1은 레인 하나");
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

        [Test]
        public void Expansion_MovesBothOutputsTogetherAndExtendsConnectedInput()
        {
            var s = StartPlayground(LoadDatabase());
            var input = s.Grid.OfType<InboundFacility>().Single();
            var a = s.Grid.OfType<OutboundFacility>().Single(f => f.Tag == "A");
            var b = s.Grid.OfType<OutboundFacility>().Single(f => f.Tag == "B");
            var oldA = a.Position;
            var oldB = b.Position;
            var oldInput = input.Position;
            var first = input.EdgeCell(Direction.Right) + Direction.Right.ToOffset();
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(s.FindSpec("belt"), first, Direction.Right, out var belt));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(0, 1)));
            Assert.AreEqual(0, input.Position.X);
            Assert.AreSame(input, s.Grid.Get(input.EdgeCell(Direction.Right)));
            Assert.IsFalse(s.Placement.Conveyors.TryGetInboundOutlet(oldInput + Direction.Right.ToOffset(), out _));
            Assert.IsTrue(s.Placement.Conveyors.TryGetInboundOutlet(input.EdgeCell(Direction.Right), out _));
            Assert.AreSame(belt, s.Grid.Get(first));
            for (int x = input.Position.X + input.Size.X; x < first.X; x++)
            {
                var link = (BeltFacility)s.Grid.Get(new GridPos(x, first.Y));
                Assert.AreEqual(Direction.Right, link.Flow.OutputSide);
                Assert.IsTrue(link.Connections.HasFlag(ConveyorConnections.Right));
                var next = (BeltFacility)s.Grid.Get(new GridPos(x + 1, first.Y));
                Assert.IsTrue(next.Connections.HasFlag(ConveyorConnections.Left));
            }
            Assert.AreEqual(BuildCheck.InvalidConnection, s.Placement.TryRotate(input.Position));
            Assert.AreEqual(oldB, b.Position);
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(3, 1)));
            Assert.AreEqual(s.Grid.Width - 1, a.EdgeCell(Direction.Right).X);
            Assert.AreSame(a, s.Grid.Get(a.EdgeCell(Direction.Right)));
            Assert.IsTrue(s.Grid.IsFree(oldA));
            Assert.IsTrue(s.Grid.IsFree(oldB));
            Assert.AreEqual(240f, s.Economy.Money);
            Assert.AreEqual(s.Grid.Width - 1, b.EdgeCell(Direction.Right).X);
            Assert.AreEqual("B", b.Tag);
            var expanded = SessionSnapshot.Capture(s);
            s.StartNewGame();
            expanded.Restore(s);
            Assert.AreEqual(5, s.Grid.OfType<BeltFacility>().Count());
            Assert.AreEqual(2, s.Grid.OfType<OutboundFacility>().Count());
        }

        [Test]
        public void Expansion_OpensOnlyAdjacentRegions_AndRestoresBeforeFacilities()
        {
            var s = StartPlayground(LoadDatabase());
            var initial = SessionSnapshot.Capture(s);
            Assert.AreEqual(6, s.Expansion.Available().Count());
            Assert.AreEqual(384f, s.Economy.Money);
            foreach (int x in new[] { 0, 3 })
            {
                Assert.AreEqual(72, s.Expansion.Cost(new GridPos(x, 1)));
                Assert.AreEqual(new GridPos(4, 18), s.Expansion.Size(new GridPos(x, 1)));
            }
            var map = s.Grid;
            int CountOwned() => Enumerable.Range(0, map.Width * map.Height)
                .Count(i => map.IsOwned(new GridPos(i % map.Width, i / map.Width)));
            Assert.AreEqual(576, CountOwned());
            Assert.AreEqual(960, map.Width * map.Height);
            var edge = new GridPos(20, 20);
            var outside = new GridPos(20, 21);
            var queue = s.FindSpec("queue");
            Assert.IsFalse(map.IsFree(outside));
            Assert.AreEqual(BuildCheck.Locked, s.Placement.CanBuild(queue, edge, Direction.Up));
            Assert.AreEqual(BuildCheck.OutOfBounds, s.Placement.CanBuild(queue, new GridPos(40, 21)));
            Assert.IsFalse(s.Expansion.TryUnlock(new GridPos(0, 0)));
            Assert.IsFalse(s.Expansion.TryUnlock(new GridPos(-1, 1)));
            var region = new GridPos(2, 2);
            Assert.IsTrue(s.Expansion.TryUnlock(region));
            Assert.IsFalse(s.Expansion.TryUnlock(region));
            Assert.AreEqual(624, CountOwned());
            Assert.AreEqual(336f, s.Economy.Money);
            Assert.AreEqual(new GridPos(16, 3), s.Expansion.Size(region));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(1, 2)));
            Assert.AreEqual(672, CountOwned());
            for (int x = 4; x < 36; x++) Assert.IsTrue(map.IsOwned(new GridPos(x, 23)));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(0, 1)));
            Assert.AreEqual(744, CountOwned());
            Assert.AreEqual(216f, s.Economy.Money);
            Assert.IsTrue(map.IsFree(outside));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(queue, edge, Direction.Up, out _));
            var expanded = SessionSnapshot.Capture(s);
            initial.Restore(s);
            Assert.AreEqual(576, CountOwned());
            Assert.IsNull(map.Get(outside));
            expanded.Restore(s);
            Assert.AreSame(map.Get(edge), map.Get(outside));
            Assert.IsInstanceOf<StorageFacility>(map.Get(outside));
            foreach (var available in s.Expansion.Available().ToArray())
                Assert.IsTrue(s.Expansion.TryUnlock(available));
            foreach (var corner in s.Expansion.Available().ToArray())
                Assert.IsTrue(s.Expansion.TryUnlock(corner));
            Assert.AreEqual(960, CountOwned());
            Assert.AreEqual(0f, s.Economy.Money);
            Assert.IsFalse(s.Expansion.Available().Any());
            s.StartNewGame();
            Assert.AreEqual(576, CountOwned());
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
        public void Playground_ToolbarShowsBeltFourStorageTypesAndHashSorter()
        {
            var db = LoadDatabase();
            var session = StartPlayground(db);
            var tools = db.Facilities.Where(d => d.ShowInToolbar(session.IsPlayground)
                && session.Placement.Unlocked.Contains(d.Spec.Id)).OrderBy(d => d.SortOrder);
            CollectionAssert.AreEqual(new[] { "belt", "basic", "stack", "queue", "heap", "hash" },
                tools.Select(d => d.Spec.Id));
            var array = db.FindFacility("basic");
            Assert.AreEqual("배열 창고", array.Spec.DisplayName);
            Assert.IsNotNull(array.Icon);
            foreach (var def in db.Facilities)
                Assert.AreEqual(def.Spec.PlayerBuildable, def.ShowInToolbar(false), def.Spec.Id);
        }

        [Test]
        public void Playground_UsesLargerMapWithDocksAtEdgesAndFreeCorners()
        {
            var db = LoadDatabase();
            var s = StartPlayground(db);
            Assert.AreEqual((16, 9), (db.Map.Width, db.Map.Height));
            Assert.AreEqual((32, 18), (db.PlaygroundMap.Width, db.PlaygroundMap.Height));
            var start = s.Expansion.Start;
            Assert.AreEqual(3, s.Grid.Facilities.Count);
            Assert.IsInstanceOf<InboundFacility>(s.Grid.Get(start + new GridPos(0, 9)));
            Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(start + new GridPos(31, 13)));
            Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(start + new GridPos(31, 4)));
            foreach (int x in new[] { 0, 31 })
            foreach (int y in new[] { 0, 17 })
                Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(s.FindSpec("belt"),
                    start + new GridPos(x, y), Direction.Right, out _));
        }

        [TestCase("basic")]
        [TestCase("queue")]
        [TestCase("heap")]
        public void RectangularStorage_RotatesAtomicallyAndCanBeRemovedFromEitherCell(string id)
        {
            var s = StartPlayground(LoadDatabase());
            var spec = s.FindSpec(id);
            var p = s.Expansion.Start + new GridPos(7, 4);
            var top = s.Expansion.Start + new GridPos(7, 5);
            var right = s.Expansion.Start + new GridPos(8, 4);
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
            var edge = new GridPos(s.Expansion.MaxExclusive.X - 1, s.Grid.Height / 2);
            Assert.AreEqual(BuildCheck.Locked, s.Placement.CanBuild(spec, edge, Direction.Right));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.CanBuild(spec, edge, Direction.Up));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(3, 1)));
            edge = new GridPos(s.Grid.Width - 1, s.Grid.Height / 2);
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

            Assert.IsFalse(s.Expansion.Available().Any());
            Assert.IsFalse(s.Expansion.TryUnlock(new GridPos(2, 2)));

            var storage = s.Grid.Get(s.Expansion.Start + new GridPos(13, 4)) as StorageFacility;
            Assert.IsNotNull(storage);
            Assert.AreEqual("stack", storage.Spec.Id);
            Assert.IsInstanceOf<StackContainer>(storage.Container);

            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);

            var st = s.Stats;
            UnityEngine.Debug.Log($"[Day 1 실제 데이터] 입고 {st.ItemsIn} 거부 {st.Rejected} 완료 {st.OrdersCompleted} 실패 {st.OrdersFailed} 돌아감 {st.OrdersDropped} 돈 {s.Economy.Money} 만족도 {s.Satisfaction.Value}");
            Assert.AreEqual(22, st.ItemsIn + st.Rejected, "Day 1 입고 도서 22");
            Assert.Greater(st.OrdersCompleted, 0);
        }
    }
}
