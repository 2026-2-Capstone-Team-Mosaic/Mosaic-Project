using System.Collections.Generic;
using Mosaic.Core;

namespace Mosaic.Tests
{
    /// <summary>
    /// 테스트용 작은 세계(8×3 맵). BuildLine까지 하면:
    ///
    ///   y=1:  [입고구 →][벨트 →][벨트 →][창고][출고구 A]
    ///          (0,1)     (1,1)   (2,1)   (3,1)  (4,1)
    ///
    /// 출고구는 오른쪽을 보고 있어서 왼쪽(뒤)의 창고에서 꺼낼 수 있다.
    /// Day 1: 60초, A 물건 15개(0~50% 구간), 선입선출 주문 5개(30~80% 구간).
    /// </summary>
    public static class TestWorld
    {
        /// <summary>FacilitySpec 짧게 만들기. 플레이어가 못 짓는 설비는 철거도 못 하게.</summary>
        public static FacilitySpec Spec(string id, string typeKey, int cost = 0, bool playerBuildable = true)
            => new FacilitySpec
            {
                Id = id,
                TypeKey = typeKey,
                DisplayName = id,
                BuildCost = cost,
                PlayerBuildable = playerBuildable,
                Removable = playerBuildable,
            };

        public static List<FacilitySpec> Catalog() => new List<FacilitySpec>
        {
            Spec("inbound", FacilityTypeKeys.Inbound, playerBuildable: false),
            Spec("outbound", FacilityTypeKeys.Outbound, playerBuildable: false),
            Spec("belt", FacilityTypeKeys.Belt, 2),
            Spec("queue", FacilityTypeKeys.StorageQueue, 30),
            Spec("heap", FacilityTypeKeys.StorageHeap, 60),
            Spec("stack", FacilityTypeKeys.StorageStack, 15),   // 기본 창고 자리(게임에서 기본 창고는 뺌)
        };

        public static DaySettings Day1() => new DaySettings
        {
            Day = 1,
            DurationSeconds = 60f,
            UnlockFacilityIds = new List<string> { "belt", "queue", "heap", "stack" },
            Lifetimes = new List<float> { 100f },
            Inbound = new List<InboundPlan>
            {
                new InboundPlan { Type = ItemType.A, Count = 15, StartFraction = 0f, EndFraction = 0.5f },
            },
            Orders = new List<OutboundOrderPlan>
            {
                new OutboundOrderPlan
                {
                    OutboundId = "A", ItemType = ItemType.A, OrderCount = 5,
                    MinQuantity = 1, MaxQuantity = 2, TimeLimit = 30f,
                    StartFraction = 0.3f, EndFraction = 0.8f,
                    Mix = new List<OrderWeight> { new OrderWeight { Kind = OrderKind.Fifo, Weight = 1f } },
                },
            },
        };

        /// <summary>
        /// 세션 생성. StartNewGame은 안 부른 상태로 돌려준다(테스트에서 직접 부름).
        /// Day 2부터는 RandomDayProvider가 Day 1을 틀로 무작위 생성.
        /// </summary>
        public static GameSession CreateSession() => CreateSession(Day1());

        /// <summary>Day 1 설정을 직접 넘겨서 세션 생성(특정 상황만 만들고 싶은 테스트용).</summary>
        public static GameSession CreateSession(DaySettings day1)
        {
            var setup = new GameSessionSetup
            {
                Balance = new BalanceSettings(),
                Days = new ScriptedDayProvider(new[] { day1 }, new RandomDayProvider(day1, 1)),
                Catalog = Catalog(),
                Map = new MapLayout
                {
                    Width = 8,
                    Height = 3,
                    Fixed = new List<FixedPlacement>
                    {
                        new FixedPlacement { FacilityId = "inbound", Position = new GridPos(0, 1), Facing = Direction.Right },
                        new FixedPlacement { FacilityId = "outbound", Position = new GridPos(4, 1), Facing = Direction.Right, Tag = "A" },
                    },
                },
            };
            return new GameSession(setup);
        }

        /// <summary>정비 단계에서 벨트 2칸 + 창고 하나를 깐다.</summary>
        public static void BuildLine(GameSession s, string storageId)
        {
            s.Placement.TryBuild(s.FindSpec("belt"), new GridPos(1, 1), Direction.Right, out _);
            s.Placement.TryBuild(s.FindSpec("belt"), new GridPos(2, 1), Direction.Right, out _);
            s.Placement.TryBuild(s.FindSpec(storageId), new GridPos(3, 1), Direction.Right, out _);
        }

        /// <summary>운영 단계가 끝날 때까지(결산이나 게임 오버) 고정 스텝을 반복. 무한 루프 방지용 상한 있음.</summary>
        public static void RunUntilPhaseChanges(GameSession s, int maxSteps = 100000)
        {
            for (int i = 0; i < maxSteps && s.Flow.CurrentId == GamePhaseId.Run; i++)
                s.Tick(s.Settings.TickSeconds);
        }
    }
}
