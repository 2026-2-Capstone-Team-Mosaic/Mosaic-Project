using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>유니티 씬 없이 하루를 통째로 돌려 보는 통합 테스트.</summary>
    // 실행: Unity 메뉴 Window → General → Test Runner → EditMode 탭 → Run All.
    // EditMode 테스트 = 플레이 버튼 없이 에디터에서 바로 도는 테스트. Core가 일반 C# 클래스라 가능하다.
    // [Test]가 붙은 메서드 하나 = 테스트 하나. Assert.AreEqual(기대값, 실제값)이 틀리면 실패로 표시된다.

    /// <summary>
    /// 게임 한 판 전체(GameSession)를 유니티 없이 돌려 보는 통합 테스트. TestWorld의 작은 맵을 쓴다.
    ///  - Day 1을 큐 라인으로 돌리면 주문이 완료되는가
    ///  - "그날 운영 다시"를 하면 같은 결과가 나오는가(재현성)
    ///  - 당일 철거는 전액 환불되는가
    ///  - 운영 중엔 설치가 막히는가
    /// </summary>
    public class SessionTests
    {
        private static GameSession Playground() => new GameSession(new GameSessionSetup
        {
            IsPlayground = true,
            Catalog = TestWorld.Catalog(),
            Map = StartingLayoutTests.WebMap(),
            Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>()),
        });

        [Test]
        public void Playground_SkipsDaysAndStartingLayout_AndKeepsFixedPorts()
        {
            var s = Playground();
            int days = 0;
            s.Events.DayStarted += _ => days++;
            s.StartNewGame();

            Assert.AreEqual(0, days);
            Assert.IsNull(s.CurrentDaySettings);
            Assert.IsInstanceOf<InboundFacility>(s.Grid.Get(new GridPos(0, 4)));
            Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(new GridPos(15, 6)));
            Assert.IsNull(s.Grid.Get(new GridPos(1, 4)));
            Assert.IsNull(s.Grid.Get(new GridPos(14, 6)));
            Assert.IsFalse(s.StartRun());
            s.Tick(120f);
            Assert.AreEqual(GamePhaseId.Build, s.Flow.CurrentId);
            Assert.IsFalse(s.Simulation.IsRunning);
        }

        [Test]
        public void Playground_BuildRetraceAndRemove_NeverChangeMoney()
        {
            var s = Playground();
            s.StartNewGame();
            int transactions = 0;
            s.Events.MoneyChanged += (_, _, _) => transactions++;
            var cell = new GridPos(4, 0);
            var heap = s.FindSpec("heap");
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(heap, cell, Direction.Right, out _));
            Assert.AreEqual(BuildCheck.Occupied, s.Placement.CanBuild(heap, cell));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(cell, out float refund));
            Assert.AreEqual(0f, refund);

            var stroke = new GridPlacementStroke(s.Placement, s.Grid);
            stroke.BeginConveyorStroke(s.FindSpec("belt"), 0.5, 0.5, Direction.Right);
            stroke.ContinueStroke(3.5, 0.5, Direction.Right);
            stroke.ContinueStroke(2.5, 0.5, Direction.Left);
            stroke.EndStroke();
            Assert.IsInstanceOf<BeltFacility>(s.Grid.Get(new GridPos(2, 0)));
            Assert.IsNull(s.Grid.Get(new GridPos(3, 0)));
            Assert.AreEqual(0, transactions);
            Assert.AreEqual(60, heap.BuildCost);
        }

        [Test]
        public void ItemNumbers_AreSharedAcrossTypesAndContinuePast100()
        {
            var items = new ItemFactory();
            for (int i = 0; i < 105; i++)
            {
                var type = i % 2 == 0 ? ItemType.A : ItemType.B;
                var item = items.Create(type, ItemShape.Circle, 30, 0);
                Assert.AreEqual(i, item.Number);
                Assert.AreEqual($"{type}{i}", item.Label);
                Assert.AreEqual(i + 1, item.Id);
                Assert.AreEqual(i / 2 + 1, item.SerialOfDay);
            }
        }

        [Test]
        public void ItemNumbers_SkipRejectedDeliveriesAndReachStorageInOrder()
        {
            var day = TestWorld.Day1();
            day.Orders.Clear();
            day.Inbound.Clear();
            // 같은 시각에 4개가 오면 대기열 3칸이 차서 4번째만 거부된다.
            day.Inbound.Add(new InboundPlan { Type = ItemType.A, Count = 1, EndFraction = 0 });
            day.Inbound.Add(new InboundPlan { Type = ItemType.B, Count = 3, EndFraction = 0 });
            day.Inbound.Add(new InboundPlan { Type = ItemType.A, Count = 1, StartFraction = 0.5f, EndFraction = 0.5f });
            var s = TestWorld.CreateSession(day);
            s.StartNewGame();
            TestWorld.BuildLine(s, "queue");
            var spawned = new System.Collections.Generic.List<string>();
            var stored = new System.Collections.Generic.List<string>();
            int rejected = 0;
            s.Events.ItemSpawned += (item, _) => spawned.Add(item.Label);
            s.Events.ItemRejected += (item, _) => rejected++;
            s.Events.ItemStored += (item, _) => stored.Add(item.Label);
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.AreEqual(1, rejected);
            CollectionAssert.AreEqual(new[] { "A0", "B1", "B2", "A3" }, spawned);
            CollectionAssert.AreEqual(spawned, stored);
        }

        [Test]
        public void ItemNumbers_ContinueAcrossDaysAndRewindOnRetryAndNewGame()
        {
            var day = TestWorld.Day1();
            day.Orders.Clear();
            day.Inbound[0].Count = 2;
            var s = TestWorld.CreateSession(day);
            var numbers = new System.Collections.Generic.List<int>();
            s.Events.ItemSpawned += (item, _) => numbers.Add(item.Number);
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.IsTrue(s.NextDay());
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.IsTrue(s.RetryRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.IsTrue(s.RetryBuild());
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 2, 3, 2, 3, 0, 1 }, numbers);
        }

        [Test]
        public void Day1_QueueLine_CompletesOrders()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            Assert.AreEqual(GamePhaseId.Build, s.Flow.CurrentId);

            TestWorld.BuildLine(s, "queue");
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);

            Assert.AreEqual(GamePhaseId.Result, s.Flow.CurrentId);
            Assert.Greater(s.Stats.OrdersCompleted, 0);
            Assert.AreEqual(0, s.Stats.Violations); // 큐 + 선입선출 → 위반 없음
        }

        [Test]
        public void RetryRun_ReproducesSameDay()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            TestWorld.BuildLine(s, "stack");
            s.StartRun();
            TestWorld.RunUntilPhaseChanges(s);
            var first = (s.Stats.OrdersCompleted, s.Stats.OrdersFailed, s.Stats.Violations, s.Economy.Money);

            Assert.IsTrue(s.RetryRun());
            TestWorld.RunUntilPhaseChanges(s);
            var second = (s.Stats.OrdersCompleted, s.Stats.OrdersFailed, s.Stats.Violations, s.Economy.Money);

            Assert.AreEqual(first, second);
            Assert.Greater(s.Stats.Violations, 0); // 스택 + 선입선출 주문 → 최신 것이 먼저 나가 위반이 생긴다
        }

        [Test]
        public void Demolish_RefundsFully_OnSameDay()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            float before = s.Economy.Money;
            s.Placement.TryBuild(s.FindSpec("queue"), new GridPos(3, 1), Direction.Right, out _);
            s.Placement.TryDemolish(new GridPos(3, 1), out float refund);
            Assert.AreEqual(30f, refund, 0.001f);
            Assert.AreEqual(before, s.Economy.Money, 0.001f);
        }

        [Test]
        public void CannotBuild_DuringRun()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            s.StartRun();
            var check = s.Placement.CanBuild(s.FindSpec("belt"), new GridPos(1, 1));
            Assert.AreEqual(BuildCheck.NotBuildPhase, check);
        }

        [Test]
        public void ConveyorStroke_ChargesOnlyNewTiles_AndKeepsConnectedBendOnRestore()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var beltSpec = s.FindSpec("belt");
            var start = new GridPos(1, 0);
            var bend = new GridPos(2, 0);
            var end = new GridPos(2, 1);
            float money = s.Economy.Money;
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuildConveyorPath(beltSpec, start, Direction.Right, null));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuildConveyorPath(beltSpec, end, Direction.Up, null));

            var stroke = new GridPlacementStroke(s.Placement, s.Grid);
            stroke.BeginConveyorStroke(beltSpec, 1.5, 0.5, Direction.Right);
            stroke.ContinueStroke(2.5, 0.5, Direction.Right);
            stroke.ContinueStroke(2.5, 1.5, Direction.Right);
            stroke.EndStroke();

            Assert.IsNull(stroke.LastFailure);
            Assert.AreEqual(money - beltSpec.BuildCost * 3, s.Economy.Money);
            var middle = (BeltFacility)s.Grid.Get(bend);
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up), middle.Flow);
            Assert.AreEqual(ConveyorShape.Curve, middle.Connections.GetShape());
            var snapshot = SessionSnapshot.Capture(s);

            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(bend, out float refund));
            Assert.AreEqual(beltSpec.BuildCost, refund);
            Assert.AreEqual(ConveyorConnections.None, ((BeltFacility)s.Grid.Get(end)).Connections);
            snapshot.Restore(s);
            middle = (BeltFacility)s.Grid.Get(bend);
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up), middle.Flow);
            Assert.AreEqual(ConveyorConnections.Up | ConveyorConnections.Left, middle.Connections);
            Assert.AreEqual(money - beltSpec.BuildCost * 3, s.Economy.Money);
        }

        [Test]
        public void MergeCandidate_TransfersBothInputs_IntoStorageWithoutCheckingItsFacing()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var beltSpec = s.FindSpec("belt");
            var placement = s.Placement;
            var left = new GridPos(1, 0);
            var above = new GridPos(2, 1);
            var output = new GridPos(3, 0);
            var merge = new GridPos(2, 0);
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuildConveyorPath(beltSpec, left, Direction.Right, null));
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuildConveyorPath(beltSpec, above, Direction.Down, null));
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuildConveyorPath(beltSpec, output, Direction.Right, null));
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuild(s.FindSpec("queue"), new GridPos(4, 0), Direction.Right, out _));

            var candidates = new ConveyorPlacementCandidate[ConveyorConnectionService.MaxPlacementCandidates];
            int count = placement.Conveyors.GetPlacementCandidates(merge, Direction.Right, candidates);
            var candidate = System.Array.Find(candidates, c => c.Position == merge && c.Connections.Count() == 3
                && c.Flow.OutputSide == Direction.Right && c.Flow.SecondaryInputSide.HasValue);
            Assert.Greater(count, 1);
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuildConveyor(beltSpec, candidate, out _));
            Assert.IsTrue(s.StartRun());
            var first = TestItems.MakeItem(100, 0f, 100f);
            var second = TestItems.MakeItem(101, 0f, 100f);
            Assert.IsTrue(((BeltFacility)s.Grid.Get(left)).TryAccept(first, Direction.Left));
            Assert.IsTrue(((BeltFacility)s.Grid.Get(above)).TryAccept(second, Direction.Up));
            int stored = 0;
            s.Events.ItemStored += (item, storage) =>
            {
                if (item == first || item == second) stored++;
            };
            for (int i = 0; i < 100; i++) s.Tick(s.Settings.TickSeconds);
            Assert.AreEqual(2, stored);
        }

        [Test]
        public void UnlinkedNewBelt_BlocksTransferFromAdjacentLegacyBelt()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var beltSpec = s.FindSpec("belt");
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(beltSpec, new GridPos(1, 0), Direction.Right, out _));
            var position = new GridPos(2, 0);
            var candidate = new ConveyorPlacementCandidate(position, ConveyorConnections.None, ConveyorFlow.Straight(Direction.Right));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuildConveyor(beltSpec, candidate, out var unlinked));
            Assert.IsFalse(((BeltFacility)unlinked).TryAccept(TestItems.MakeItem(100, 0f, 100f), Direction.Left));
        }

        [Test]
        public void ExtendingLegacyBelt_DoesNotBreakItsExistingSideMerge()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var spec = s.FindSpec("belt");
            var center = new GridPos(2, 0);
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(spec, center, Direction.Right, out var receiver));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(spec, new GridPos(2, 1), Direction.Down, out _));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuildConveyorPath(spec, new GridPos(3, 0), Direction.Right, center));
            Assert.IsTrue(((BeltFacility)receiver).TryAccept(TestItems.MakeItem(100, 0f, 100f), Direction.Up));
        }

        [Test]
        public void ConveyorStroke_TurningFromInboundOutlet_ReceivesAndMovesCargo()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var first = new GridPos(1, 1);
            var next = new GridPos(1, 2);
            var stroke = new GridPlacementStroke(s.Placement, s.Grid);
            stroke.BeginConveyorStroke(s.FindSpec("belt"), 1.5, 1.5, Direction.Up);
            stroke.ContinueStroke(1.5, 2.5, Direction.Up);
            stroke.EndStroke();
            Assert.IsNull(stroke.LastFailure);

            var firstBelt = (BeltFacility)s.Grid.Get(first);
            var nextBelt = (BeltFacility)s.Grid.Get(next);
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up), firstBelt.Flow);
            Assert.AreEqual(ConveyorShape.Curve,
                s.Placement.Conveyors.IncludeInboundPort(first, firstBelt.Connections, firstBelt.Flow).GetShape());
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 80 && nextBelt.Transits.Count == 0; i++) s.Tick(s.Settings.TickSeconds);
            Assert.Greater(nextBelt.Transits.Count, 0);
        }

        [Test]
        public void ConveyorStroke_StartingOnInbound_OnlyBuildsFromItsOutlet()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var inboundPosition = new GridPos(0, 1);
            var inbound = s.Grid.Get(inboundPosition);
            var spec = s.FindSpec("belt");
            var money = s.Economy.Money;
            var stroke = new GridPlacementStroke(s.Placement, s.Grid);

            stroke.BeginConveyorStroke(spec, 0.5, 1.5, Direction.Up);
            stroke.ContinueStroke(0.5, 2.5, Direction.Up);
            Assert.IsNull(s.Grid.Get(new GridPos(0, 2)));
            Assert.AreEqual(money, s.Economy.Money);
            stroke.ContinueStroke(0.5, 1.5, Direction.Up);
            stroke.ContinueStroke(1.5, 1.5, Direction.Up);
            stroke.ContinueStroke(1.5, 2.5, Direction.Up);
            stroke.EndStroke();

            Assert.IsNull(stroke.LastFailure);
            Assert.AreSame(inbound, s.Grid.Get(inboundPosition));
            Assert.AreEqual(money - 2 * spec.BuildCost, s.Economy.Money);
            var first = (BeltFacility)s.Grid.Get(new GridPos(1, 1));
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up), first.Flow);
            Assert.AreEqual(ConveyorConnections.Up, first.Connections);
        }

        [Test]
        public void ConveyorStroke_ClosingLoopAtInbound_KeepsIntakeAndAddsReturnPort()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var entryPosition = new GridPos(1, 1);
            var returnPosition = new GridPos(2, 1);
            var stroke = new GridPlacementStroke(s.Placement, s.Grid);
            stroke.BeginConveyorStroke(s.FindSpec("belt"), 0.5, 1.5, Direction.Right);
            foreach (var cell in new[] { entryPosition, new GridPos(1, 2), new GridPos(2, 2), returnPosition, entryPosition })
                stroke.ContinueStroke(cell.X + 0.5, cell.Y + 0.5, Direction.Right);
            stroke.EndStroke();

            Assert.IsNull(stroke.LastFailure);
            var entry = (BeltFacility)s.Grid.Get(entryPosition);
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up, Direction.Right), entry.Flow);
            Assert.AreEqual(ConveyorShape.Merge,
                s.Placement.Conveyors.IncludeInboundPort(entryPosition, entry.Connections, entry.Flow).GetShape());
            var snapshot = SessionSnapshot.Capture(s);
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(returnPosition, out _));
            Assert.AreEqual(new ConveyorFlow(Direction.Left, Direction.Up), entry.Flow);
            snapshot.Restore(s);
            entry = (BeltFacility)s.Grid.Get(entryPosition);
            Assert.IsTrue(s.StartRun());
            var inbound = (InboundFacility)s.Grid.Get(new GridPos(0, 1));
            inbound.Deliver(TestItems.MakeItem(100, 0f, 100f));
            inbound.Tick(s.Settings.TickSeconds);
            Assert.AreEqual(1, entry.Transits.Count);
            Assert.AreEqual(100, entry.Transits[0].Item.Id);
            Assert.AreEqual(Direction.Left, entry.Transits[0].EnteredFrom);
        }

        [Test]
        public void MainDrag_UsesCenterThresholdAndRefundsOnlyNewCells()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var spec = session.FindSpec("belt");
            var stroke = new GridPlacementStroke(session.Placement, session.Grid);
            var money = session.Economy.Money;
            stroke.BeginConveyorStroke(spec, 1.5, 0.5, Direction.Right);
            stroke.ContinueStroke(2.1, 0.5, Direction.Right);
            Assert.IsNull(session.Grid.Get(new GridPos(2, 0)));
            stroke.ContinueStroke(3.5, 0.5, Direction.Right);
            stroke.EndStroke();
            var original = session.Grid.Get(new GridPos(2, 0));
            stroke.BeginConveyorStroke(spec, 2.5, 0.5, Direction.Right);
            stroke.ContinueStroke(2.5, 1.5, Direction.Up);
            Assert.AreEqual(money - spec.BuildCost * 4, session.Economy.Money);
            stroke.ContinueStroke(2.5, 0.5, Direction.Down);
            Assert.AreEqual(money - spec.BuildCost * 3, session.Economy.Money);
            Assert.AreSame(original, session.Grid.Get(new GridPos(2, 0)));
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, ((BeltFacility)original).Connections);
        }

        [Test]
        public void MainDrag_CrossingRestoresAndPassesTrafficOnUnblockedAxis()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var spec = session.FindSpec("belt");
            var stroke = new GridPlacementStroke(session.Placement, session.Grid);
            stroke.BeginConveyorStroke(spec, 1.5, 1.5, Direction.Right);
            stroke.ContinueStroke(3.5, 1.5, Direction.Right);
            stroke.EndStroke();
            stroke.BeginConveyorStroke(spec, 2.5, 2.5, Direction.Down);
            stroke.ContinueStroke(2.5, 0.5, Direction.Down);
            stroke.EndStroke();
            var center = new GridPos(2, 1);
            var snapshot = SessionSnapshot.Capture(session);
            session.Placement.TryDemolish(new GridPos(2, 2), out _);
            Assert.IsNull(session.Placement.Conveyors.GetCrossingFlow(center));
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right,
                session.Placement.Conveyors.GetConnections(center));
            snapshot.Restore(session);
            var cross = (BeltFacility)session.Grid.Get(center);
            Assert.AreEqual(ConveyorFlow.Straight(Direction.Down), cross.CrossingFlow);
            var right = (BeltFacility)session.Grid.Get(new GridPos(3, 1));
            var bottom = (BeltFacility)session.Grid.Get(new GridPos(2, 0));
            Assert.IsTrue(right.TryAccept(TestItems.MakeItem(1, 0f, 100f), Direction.Left));
            Assert.IsTrue(cross.TryAccept(TestItems.MakeItem(2, 0f, 100f), Direction.Left));
            Assert.IsTrue(cross.TryAccept(TestItems.MakeItem(3, 0f, 100f), Direction.Up));
            cross.Tick(session.Settings.Belt.SecondsPerTile);
            Assert.AreEqual(1, cross.Transits.Count);
            Assert.AreEqual(2, cross.Transits[0].Item.Id);
            Assert.AreEqual(3, bottom.Transits[0].Item.Id);
            session.Placement.TryDemolish(right.Position, out _);
            Assert.IsNull(cross.CrossingFlow);
            Assert.AreEqual(Direction.Left, cross.Flow.SecondaryInputSide);
        }

        [Test]
        public void ConveyorStroke_StopsAtUnaffordableCell_AndPreservesFirstPurchase()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            var spec = s.FindSpec("belt");
            Assert.IsTrue(s.Economy.TrySpend(s.Economy.Money - spec.BuildCost, "Test setup"));
            var stroke = new GridPlacementStroke(s.Placement, s.Grid);

            stroke.BeginConveyorStroke(spec, 0.5, 0.5, Direction.Right);
            stroke.ContinueStroke(5.5, 0.5, Direction.Right);
            stroke.EndStroke();

            Assert.AreEqual(PlacementCheck.NotEnoughMoney, stroke.LastFailure);
            Assert.AreEqual(2, stroke.AttemptedCount);
            Assert.IsInstanceOf<BeltFacility>(s.Grid.Get(new GridPos(0, 0)));
            Assert.IsNull(s.Grid.Get(new GridPos(1, 0)));
            Assert.IsNull(s.Grid.Get(new GridPos(5, 0)));
            Assert.AreEqual(0f, s.Economy.Money);
        }
    }
}
