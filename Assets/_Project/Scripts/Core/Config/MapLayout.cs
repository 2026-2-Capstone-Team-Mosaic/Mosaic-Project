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
        /// <summary>맵에 미리 깔리는 설비들(입고구, 출고구). 플레이어가 못 옮긴다.</summary>
        public List<FixedPlacement> Fixed = new List<FixedPlacement>();
        /// <summary>아무것도 못 짓는 칸(벽, 기둥).</summary>
        public List<GridPos> Blocked = new List<GridPos>();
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
    }
}
