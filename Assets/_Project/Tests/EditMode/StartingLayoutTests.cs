using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 시작 배치(MapLayout.Starting) — 웹 buildDefault와 같은 16×9 맵.
    /// 웹은 y가 아래로 증가해서 유니티 좌표로 y → 8 − y 뒤집었다(위쪽 출고구 A = y 6, 아래쪽 출고구 B = y 2).
    ///
    ///   y=6:            [벨트→]…[벨트→][스택][출고 A]
    ///   y=5:      [벨트↑]
    ///   y=4: [입고→][벨트→]×4 [분류 교차로]   (A → 위, B → 아래)
    ///   y=3:      [벨트↓]
    ///   y=2:            [벨트→]…[벨트→][스택][출고 B]
    /// </summary>
    public class StartingLayoutTests
    {
        private static readonly GridPos StorageA = new GridPos(14, 6);
        private static readonly GridPos StorageB = new GridPos(14, 2);
        private static readonly GridPos Sorter = new GridPos(5, 4);

        private static StartingPlacement Place(string id, int x, int y, Direction facing, params (string key, float value)[] settings)
            => new StartingPlacement
            {
                FacilityId = id,
                Position = new GridPos(x, y),
                Facing = facing,
                Settings = settings.Select(s => new FacilitySetting { Key = s.key, Value = s.value }).ToList(),
            };

        /// <summary>웹 buildDefault 배치(유니티 좌표).</summary>
        public static MapLayout WebMap()
        {
            var starting = new List<StartingPlacement>();
            for (int x = 1; x <= 4; x++) starting.Add(Place("belt", x, 4, Direction.Right));
            // 분류 교차로: 위 = A, 아래 = B, 왼쪽·오른쪽은 빈칸(입구).
            starting.Add(Place("sorter.type", 5, 4, Direction.Right,
                (RoutingSorterFacility.RouteKey(Direction.Up), TypeSorterFacility.RouteA),
                (RoutingSorterFacility.RouteKey(Direction.Down), TypeSorterFacility.RouteB)));
            starting.Add(Place("belt", 5, 5, Direction.Up));
            starting.Add(Place("belt", 5, 6, Direction.Right));
            starting.Add(Place("belt", 5, 3, Direction.Down));
            starting.Add(Place("belt", 5, 2, Direction.Right));
            for (int x = 6; x <= 13; x++)
            {
                starting.Add(Place("belt", x, 6, Direction.Right));
                starting.Add(Place("belt", x, 2, Direction.Right));
            }
            starting.Add(Place("stack", 14, 6, Direction.Right));
            starting.Add(Place("stack", 14, 2, Direction.Right));

            return new MapLayout
            {
                Width = 16,
                Height = 9,
                Fixed = new List<FixedPlacement>
                {
                    new FixedPlacement { FacilityId = "inbound", Position = new GridPos(0, 4), Facing = Direction.Right },
                    new FixedPlacement { FacilityId = "outbound", Position = new GridPos(15, 6), Facing = Direction.Right, Tag = "A" },
                    new FixedPlacement { FacilityId = "outbound", Position = new GridPos(15, 2), Facing = Direction.Right, Tag = "B" },
                },
                Starting = starting,
            };
        }

        // 30초, A·B 5개씩 앞 절반에 균등 입고, 주문 없음.
        private static DaySettings InboundOnlyDay()
        {
            var day = TestWorld.Day1();
            day.DurationSeconds = 30f;
            day.Inbound = new List<InboundPlan>
            {
                new InboundPlan { Type = ItemType.A, Count = 5, StartFraction = 0f, EndFraction = 0.5f },
                new InboundPlan { Type = ItemType.B, Count = 5, StartFraction = 0f, EndFraction = 0.5f },
            };
            day.Orders = new List<OutboundOrderPlan>();
            return day;
        }

        private static GameSession CreateSession()
        {
            var catalog = TestWorld.Catalog();
            catalog.Add(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter, 12));
            var day1 = InboundOnlyDay();
            return new GameSession(new GameSessionSetup
            {
                Balance = new BalanceSettings(),
                Days = new ScriptedDayProvider(new[] { day1 }, new RandomDayProvider(day1, 1)),
                Catalog = catalog,
                Map = WebMap(),
            });
        }

        [Test]
        public void NewGame_TypeA_ReachesStorageA_TypeB_ReachesStorageB()
        {
            var s = CreateSession();
            var stored = new List<(ItemType type, GridPos at)>();
            s.Events.ItemStored += (item, storage) => stored.Add((item.Type, storage.Position));

            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);

            Assert.AreEqual(0, s.Stats.Rejected, "입고 거부 없이 다 받아야 함");
            Assert.AreEqual(5, stored.Count(x => x.type == ItemType.A && x.at == StorageA));
            Assert.AreEqual(5, stored.Count(x => x.type == ItemType.B && x.at == StorageB));
            Assert.AreEqual(10, stored.Count, "엉뚱한 창고로 간 물건 없음");
        }

        [Test]
        public void NewGame_PlacesStartingLayout_FreeOfCharge()
        {
            var s = CreateSession();
            s.StartNewGame();

            Assert.AreEqual(s.Settings.StartMoney, s.Economy.Money, 0.001f);
            Assert.IsInstanceOf<TypeSorterFacility>(s.Grid.Get(Sorter));
            Assert.IsInstanceOf<StorageFacility>(s.Grid.Get(StorageA));
            Assert.IsInstanceOf<StorageFacility>(s.Grid.Get(StorageB));
            // 시작 창고 = 스택(기본 창고 자리)
            Assert.IsInstanceOf<StackContainer>(((StorageFacility)s.Grid.Get(StorageA)).Container);
            Assert.IsInstanceOf<StackContainer>(((StorageFacility)s.Grid.Get(StorageB)).Container);
            Assert.AreEqual(24, s.Grid.Facilities.OfType<BeltFacility>().Count());
        }

        [Test]
        public void StartingBelts_TurnCornersLikeDraggedBelts()
        {
            var s = CreateSession();
            s.StartNewGame();

            // 분류 교차로 위·아래 꺾이는 칸: 아래(위)에서 받아 오른쪽으로 내보내는 곡선.
            var up = (BeltFacility)s.Grid.Get(new GridPos(5, 6));
            var down = (BeltFacility)s.Grid.Get(new GridPos(5, 2));
            Assert.AreEqual(new ConveyorFlow(Direction.Down, Direction.Right), up.Flow);
            Assert.AreEqual(new ConveyorFlow(Direction.Up, Direction.Right), down.Flow);
            Assert.AreEqual(ConveyorShape.Curve, up.Connections.GetShape());
            Assert.AreEqual(ConveyorShape.Curve, down.Connections.GetShape());
        }

        [Test]
        public void StartingFacilities_Removable_WithNoRefund()
        {
            var s = CreateSession();
            s.StartNewGame();
            float before = s.Economy.Money;

            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(new GridPos(1, 4), out float beltRefund));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(Sorter, out float sorterRefund));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(StorageA, out float storageRefund));
            Assert.AreEqual(0f, beltRefund + sorterRefund + storageRefund, 0.001f);
            Assert.AreEqual(before, s.Economy.Money, 0.001f);
        }

        [Test]
        public void StartingFacilities_Rotatable()
        {
            var s = CreateSession();
            s.StartNewGame();
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryRotate(StorageA));
            Assert.AreEqual(Direction.Down, s.Grid.Get(StorageA).Facing);
        }

        [Test]
        public void InboundAndOutbound_NotRemovable()
        {
            var s = CreateSession();
            s.StartNewGame();
            Assert.AreEqual(BuildCheck.NotRemovable, s.Placement.TryDemolish(new GridPos(0, 4), out _));
            Assert.AreEqual(BuildCheck.NotRemovable, s.Placement.TryDemolish(new GridPos(15, 6), out _));
            Assert.AreEqual(BuildCheck.NotRemovable, s.Placement.TryDemolish(new GridPos(15, 2), out _));
        }

        [Test]
        public void PlayerBuilt_StillRefundsFully_SameDay()
        {
            // 시작 배치 규칙이 일반 설비 환불(당일 100%)을 건드리지 않았는지.
            var s = CreateSession();
            s.StartNewGame();
            var spot = new GridPos(8, 4);
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryBuild(s.FindSpec("queue"), spot, Direction.Right, out _));
            Assert.AreEqual(BuildCheck.Ok, s.Placement.TryDemolish(spot, out float refund));
            Assert.AreEqual(30f, refund, 0.001f);
        }
    }
}
