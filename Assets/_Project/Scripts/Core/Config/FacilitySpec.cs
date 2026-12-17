using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 설비 한 종류의 데이터(가격, 유지비, 용량…). 동작 코드는 없고 숫자·이름만 있다.
    /// 유니티에서는 FacilityDefinition 에셋(ScriptableObject)이 이걸 하나 들고 있다.
    /// </summary>
    /// <remarks>
    /// Id와 TypeKey를 나눈 이유:
    ///  - TypeKey = "어떤 코드로 동작하나" (예: storage.queue → QueueContainer를 쓰는 창고)
    ///  - Id      = "어떤 데이터인가"     (예: queue, big_queue)
    ///  → 용량·가격만 다른 변형(대형 큐 등)을 코드 수정 없이 에셋 하나 추가로 만들 수 있다.
    ///  FacilityFactory가 TypeKey를 보고 어떤 클래스를 new 할지 정한다.
    /// </remarks>
    [Serializable]
    public class FacilitySpec
    {
        /// <summary>데이터 고유 이름. 해금 목록(UnlockFacilityIds), 고정 배치(MapLayout)에서 이걸로 가리킨다.</summary>
        public string Id = "";

        /// <summary>동작 종류. FacilityTypeKeys 상수 중 하나. 오타 나면 FacilityFactory가 에러를 낸다.</summary>
        public string TypeKey = "";

        /// <summary>화면에 보일 이름.</summary>
        public string DisplayName = "";

        /// <summary>설치 비용. 철거하면 BalanceSettings의 환불 비율만큼 돌려받는다.</summary>
        public int BuildCost;

        /// <summary>하루 유지비. 매일 운영이 끝나고 정산할 때(GameSession.SettleDay) 빠진다. 돈이 모자라면 만족도 감소.</summary>
        public int DailyUpkeep;

        /// <summary>창고 칸 수 / 벨트 위 최대 물건 수 / 입고 대기 수 등. 0이면 그 설비 클래스의 기본값.</summary>
        public int Capacity;

        /// <summary>플레이어가 설치 도구로 지을 수 있나. 입고구·출고구는 false(맵에 고정).</summary>
        public bool PlayerBuildable = true;

        /// <summary>철거 가능 여부.</summary>
        public bool Removable = true;

        /// <summary>회전 가능 여부.</summary>
        public bool Rotatable = true;
        public int FootprintWidth = 1;
        public int FootprintDepth = 1;

        // Position is the minimum X/Y cell, independent of facing.
        public GridPos SizeFor(Direction facing)
        {
            int width = Math.Max(1, FootprintWidth);
            int depth = Math.Max(1, FootprintDepth);
            return facing == Direction.Left || facing == Direction.Right
                ? new GridPos(depth, width) : new GridPos(width, depth);
        }
    }

    /// <summary>
    /// TypeKey 문자열 상수 모음. "storage.queue"를 여기저기 직접 쓰면 오타를 컴파일러가 못 잡으니,
    /// 코드에서는 항상 FacilityTypeKeys.StorageQueue처럼 이 상수를 쓴다.
    /// 에셋(인스펙터)에는 같은 문자열을 그대로 적는다.
    /// </summary>
    public static class FacilityTypeKeys
    {
        public const string Inbound = "inbound";                  // 입고구 (맵 고정)
        public const string Outbound = "outbound";                // 출고구 (맵 고정)
        public const string Belt = "belt";                        // 벨트: 앞으로 한 칸씩
        public const string Junction = "junction";                // 교차로: 들어온 방향 그대로 통과
        public const string TypeSorter = "sorter.type";           // 종류 분류기: A/B로 나눔
        public const string ConditionSorter = "sorter.condition"; // 조건 분류기: 유통기한 길이 기준으로 나눔
        public const string Splitter = "splitter";                // 분배기: 번갈아 내보냄
        public const string StorageBasic = "storage.basic";       // 기본 창고 (아무 순서)
        public const string StorageQueue = "storage.queue";       // 큐 창고 (선입선출)
        public const string StorageStack = "storage.stack";       // 스택 창고 (후입선출)
        public const string StorageHeap = "storage.heap";         // 힙 창고 (임박순)
        public const string HashSorter = "sorter.hash";           // 해시 분류기 (품목 번호 % 나누는 수)
    }
}
