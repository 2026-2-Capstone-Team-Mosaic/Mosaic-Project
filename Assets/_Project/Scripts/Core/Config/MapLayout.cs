using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 맵 기본 배치: 크기, 고정 설비(입고구·출고구), 막힌 칸(벽).
    /// 게임 시작(StartNewGame) 때 GameSession이 이걸 보고 격자를 만들고 고정 설비를 깐다.
    /// 유니티에서는 GameDatabase 인스펙터에서 편집한다.
    /// </summary>
    [Serializable]
    public class MapLayout
    {
        /// <summary>가로 칸 수.</summary>
        public int Width = 16;
        /// <summary>세로 칸 수.</summary>
        public int Height = 10;

        // Layout coordinates are relative to the initial playable rectangle.
        public int RegionWidth = 4;
        public int RegionHeight = 3;
        public int ExpansionRings;
        public GridPos StartOffset => new GridPos(RegionWidth * ExpansionRings, RegionHeight * ExpansionRings);

        internal GridMap CreateGrid()
        {
            if (ExpansionRings < 0 || (ExpansionRings > 0 && (RegionWidth <= 0 || RegionHeight <= 0 ||
                Width % RegionWidth != 0 || Height % RegionHeight != 0)))
                throw new ArgumentException("The initial map must contain whole expansion regions.");
            return new GridMap(Width + 2 * StartOffset.X, Height + 2 * StartOffset.Y);
        }
        /// <summary>맵에 미리 깔리는 설비들(입고구, 출고구). 플레이어가 못 옮긴다.</summary>
        public List<FixedPlacement> Fixed = new List<FixedPlacement>();
        /// <summary>
        /// 새 게임 시작 때 한 번만 깔아 주는 설비들(기본 벨트·분류 교차로·창고 등).
        /// Fixed와 달리 플레이어가 철거·회전할 수 있다. 설치비 없음, 철거 환불은 BalanceSettings.RefundStarting.
        /// </summary>
        public List<StartingPlacement> Starting = new List<StartingPlacement>();
        /// <summary>아무것도 못 짓는 칸(벽, 기둥).</summary>
        public List<GridPos> Blocked = new List<GridPos>();
    }

    /// <summary>시작 배치 설비 하나.</summary>
    [Serializable]
    public class StartingPlacement
    {
        /// <summary>어떤 설비인지(FacilitySpec.Id).</summary>
        public string FacilityId = "";
        /// <summary>놓을 칸.</summary>
        public GridPos Position;
        /// <summary>바라보는 방향. 벨트는 바라보는 칸에 시작 배치 벨트가 있으면 그쪽과 연결된다.</summary>
        public Direction Facing = Direction.Right;
        /// <summary>
        /// 설비 설정값(분류 규칙 등). 키는 각 설비의 WriteSettings/ReadSettings와 같다.
        /// 예) 분류 교차로: route.Up / route.Right / route.Down / route.Left = 0 빈칸, 물건 번호 + 1 (1 도서, 2 장난감 …), 7 나머지 (RoutingSorterFacility.RouteKey).
        /// </summary>
        public List<FacilitySetting> Settings = new List<FacilitySetting>();
    }

    /// <summary>설비 설정값 한 줄(키, 값).</summary>
    [Serializable]
    public class FacilitySetting
    {
        public string Key = "";
        public float Value;
    }

    /// <summary>고정 설비 하나의 배치 정보.</summary>
    [Serializable]
    public class FixedPlacement
    {
        /// <summary>어떤 설비인지(FacilitySpec.Id).</summary>
        public string FacilityId = "";
        /// <summary>놓을 칸.</summary>
        public GridPos Position;
        /// <summary>바라보는 방향. 입고구는 이 방향으로 물건을 내보낸다.</summary>
        public Direction Facing = Direction.Right;
        /// <summary>
        /// 출고구 이름("A", "B"). 주문 계획(OutboundOrderPlan.OutboundId)이 이 이름으로 출고구를 찾는다.
        /// 출고구가 아니면 비워 둔다.
        /// </summary>
        public string Tag = "";

        /// <summary>
        /// 출고구가 열리는 Day. 그 전에는 자리만 차지하고 닫혀 있다(주문·로봇 없음).
        /// 1 이하 = 처음부터 열림. 출고구 수 = 동시에 처리하는 주문 수라서, 물량이 느는 날 연다.
        /// </summary>
        public int OpenDay = 1;
    }
}
