using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 방향별 분류기(분류 교차로·조건 분류기) 규칙 — 12-13 확정:
    ///  - 상하좌우마다 물류(빈칸/1/2)를 정한다. 빈칸 방향이 입구.
    ///  - 같은 물류를 여러 방향에 정하면 번갈아 보낸다.
    ///  - 갈 방향이 없는 물건은 받지 않는다(앞 벨트에서 기다림).
    /// 맵은 StartingLayoutTests.WebMap(분류 교차로 (5,4), 위 = A, 아래 = B).
    /// </summary>
    public class RoutingSorterTests
    {
        private static readonly GridPos SorterPos = new GridPos(5, 4);
        private static readonly GridPos UpperStorage = new GridPos(14, 6);   // 출고구 A 옆
        private static readonly GridPos LowerStorage = new GridPos(14, 2);   // 출고구 B 옆

        // 30초, 입고만 있는 날. sorterId를 바꾸면 (5,4)에 다른 분류기를 놓는다.
        private static GameSession CreateSession(List<InboundPlan> inbound, List<float> lifetimes = null, string sorterId = "sorter.type")
        {
            var catalog = TestWorld.Catalog();
            catalog.Add(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter, 12));
            catalog.Add(TestWorld.Spec("sorter.condition", FacilityTypeKeys.ConditionSorter, 15));
            var day = TestWorld.Day1();
            day.DurationSeconds = 30f;
            day.Inbound = inbound;
            day.Orders = new List<OutboundOrderPlan>();
            if (lifetimes != null) day.Lifetimes = lifetimes;

            var map = StartingLayoutTests.WebMap();
            var sorter = map.Starting.Single(p => p.Position == SorterPos);
            sorter.FacilityId = sorterId;

            return new GameSession(new GameSessionSetup
            {
                Balance = new BalanceSettings(),
                Days = new ScriptedDayProvider(new[] { day }, new RandomDayProvider(day, 1)),
                Catalog = catalog,
                Map = map,
            });
        }

        private static InboundPlan Plan(ItemType type, int count)
            => new InboundPlan { Type = type, Count = count, StartFraction = 0f, EndFraction = 0.3f };

        // 하루를 돌리고 (물건, 들어간 창고) 목록을 돌려준다.
        private static List<(Item item, GridPos at)> RunDay(GameSession s)
        {
            var stored = new List<(Item, GridPos)>();
            s.Events.ItemStored += (item, storage) => stored.Add((item, storage.Position));
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            return stored;
        }

        private static void SetRoutes(RoutingSorterFacility sorter, int up, int right, int down, int left)
        {
            sorter.SetRoute(Direction.Up, up);
            sorter.SetRoute(Direction.Right, right);
            sorter.SetRoute(Direction.Down, down);
            sorter.SetRoute(Direction.Left, left);
        }

        [Test]
        public void CycleRoute_GoesEmptyThenEachItemThenRestThenEmpty()
        {
            var s = CreateSession(new List<InboundPlan>());
            s.StartNewGame();
            var sorter = (TypeSorterFacility)s.Grid.Get(SorterPos);

            Assert.AreEqual(0, sorter.GetRoute(Direction.Right));
            sorter.CycleRoute(Direction.Right);
            Assert.AreEqual(TypeSorterFacility.RouteA, sorter.GetRoute(Direction.Right));
            sorter.CycleRoute(Direction.Right);
            Assert.AreEqual(TypeSorterFacility.RouteB, sorter.GetRoute(Direction.Right));
            for (int i = 0; i < 5; i++) sorter.CycleRoute(Direction.Right);   // 통조림 … 생수, 나머지
            Assert.AreEqual(TypeSorterFacility.RouteRest, sorter.GetRoute(Direction.Right));
            sorter.CycleRoute(Direction.Right);
            Assert.AreEqual(0, sorter.GetRoute(Direction.Right));
        }

        [Test]
        public void SwappedRoutes_SendAToLowerStorage()
        {
            var s = CreateSession(new List<InboundPlan> { Plan(ItemType.A, 3) });
            s.StartNewGame();
            SetRoutes((RoutingSorterFacility)s.Grid.Get(SorterPos), up: TypeSorterFacility.RouteB, right: 0, down: TypeSorterFacility.RouteA, left: 0);

            var stored = RunDay(s);
            Assert.AreEqual(3, stored.Count);
            Assert.IsTrue(stored.All(x => x.at == LowerStorage));
        }

        [Test]
        public void SameRouteOnTwoSides_Alternates()
        {
            var s = CreateSession(new List<InboundPlan> { Plan(ItemType.A, 4) });
            s.StartNewGame();
            SetRoutes((RoutingSorterFacility)s.Grid.Get(SorterPos), up: TypeSorterFacility.RouteA, right: 0, down: TypeSorterFacility.RouteA, left: 0);

            var stored = RunDay(s);
            Assert.AreEqual(2, stored.Count(x => x.at == UpperStorage));
            Assert.AreEqual(2, stored.Count(x => x.at == LowerStorage));
        }

        [Test]
        public void ItemWithNoRoute_IsNotAccepted_AndWaitsOnBelt()
        {
            // B는 어디에도 안 정함 → 분류기가 안 받는다. 앞 벨트 (4,4)에서 기다린다.
            var s = CreateSession(new List<InboundPlan> { Plan(ItemType.B, 2) });
            s.StartNewGame();
            var sorter = (RoutingSorterFacility)s.Grid.Get(SorterPos);
            SetRoutes(sorter, up: TypeSorterFacility.RouteA, right: 0, down: 0, left: 0);

            bool sawWaiting = false;
            var feeder = (BeltFacility)s.Grid.Get(new GridPos(4, 4));
            var stored = new List<GridPos>();
            s.Events.ItemStored += (item, storage) => stored.Add(storage.Position);
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 100000 && s.Flow.CurrentId == GamePhaseId.Run; i++)
            {
                s.Tick(s.Settings.TickSeconds);
                Assert.AreEqual(0, sorter.Transits.Count, "분류기가 B를 받으면 안 됨");
                if (feeder.Transits.Count > 0) sawWaiting = true;
            }
            Assert.AreEqual(0, stored.Count);
            Assert.IsTrue(sawWaiting, "B는 앞 벨트에서 기다려야 함");
        }

        [Test]
        public void AcceptsOnlyFromEmptySides()
        {
            var s = CreateSession(new List<InboundPlan>());
            s.StartNewGame();
            var sorter = (RoutingSorterFacility)s.Grid.Get(SorterPos);   // 위 = A, 아래 = B, 왼·오 빈칸
            Assert.IsTrue(s.StartRun());

            Assert.IsFalse(sorter.TryAccept(TestItems.MakeItem(1, 0f, 100f), Direction.Up), "물류를 정한 방향(위)에서는 안 받음");
            Assert.IsTrue(sorter.TryAccept(TestItems.MakeItem(2, 0f, 100f), Direction.Right), "빈칸(오른쪽)에서는 받음");
        }

        [Test]
        public void ConditionSorter_SplitsByThreshold()
        {
            // 유통기한 40초짜리와 100초짜리를 섞어 보내고, 기준 60초: 미만은 위, 이상은 아래.
            var s = CreateSession(new List<InboundPlan> { Plan(ItemType.A, 8) }, new List<float> { 40f, 100f }, "sorter.condition");
            s.StartNewGame();
            var sorter = (ConditionSorterFacility)s.Grid.Get(SorterPos);
            sorter.Threshold = 60f;
            SetRoutes(sorter, up: ConditionSorterFacility.RouteBelow, right: 0, down: ConditionSorterFacility.RouteAtOrAbove, left: 0);

            var stored = RunDay(s);
            Assert.AreEqual(8, stored.Count);
            Assert.IsTrue(stored.Where(x => x.item.Lifetime < 60f).All(x => x.at == UpperStorage));
            Assert.IsTrue(stored.Where(x => x.item.Lifetime >= 60f).All(x => x.at == LowerStorage));
            Assert.IsTrue(stored.Any(x => x.item.Lifetime < 60f) && stored.Any(x => x.item.Lifetime >= 60f), "두 종류가 다 섞여야 의미 있음");
        }

        [Test]
        public void Routes_SurviveRetryRun()
        {
            // 재도전(운영 다시하기)은 운영 시작 직전 상태로 되돌린다 → 바꾼 방향 설정도 그대로여야 함.
            var s = CreateSession(new List<InboundPlan> { Plan(ItemType.A, 2) });
            s.StartNewGame();
            SetRoutes((RoutingSorterFacility)s.Grid.Get(SorterPos), up: 0, right: TypeSorterFacility.RouteA, down: TypeSorterFacility.RouteB, left: 0);
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);
            Assert.IsTrue(s.RetryRun());

            var restored = (RoutingSorterFacility)s.Grid.Get(SorterPos);
            Assert.AreEqual(0, restored.GetRoute(Direction.Up));
            Assert.AreEqual(TypeSorterFacility.RouteA, restored.GetRoute(Direction.Right));
            Assert.AreEqual(TypeSorterFacility.RouteB, restored.GetRoute(Direction.Down));
        }
    }
}
