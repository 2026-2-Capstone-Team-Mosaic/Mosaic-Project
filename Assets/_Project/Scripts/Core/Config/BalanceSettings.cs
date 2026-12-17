using System;
using System.Collections.Generic;
using UnityEngine; // [Header], [Tooltip], [Min] 같은 인스펙터 표시용 속성만 쓴다

namespace Mosaic.Core
{
    /// <summary>
    /// 밸런스 숫자 전부. 코드에 숫자를 박지 않고 여기로 모으는 이유:
    /// 기획이 "위반 −2를 −4로" 같은 걸 바꿀 때 코드를 안 열고 에셋(BalanceConfig)만 고치면 되게.
    /// 기본값은 설계정리 문서(2026-11-05) 기준.
    /// 설명이 두 군데 있다: summary 주석은 비주얼 스튜디오에서, [Tooltip]은 유니티 인스펙터에서 마우스를 올리면 보인다.
    /// </summary>
    [Serializable]
    public class BalanceSettings
    {
        // ── 시뮬레이션 ─────────────────────────────

        /// <summary>
        /// 난수 기본 시드. 같은 시드 + 같은 Day면 들어오는 물건·주문이 항상 똑같다("그날 다시하기"가 재현되는 이유).
        /// 바꾸면 모든 Day의 물건·주문 구성이 통째로 달라진다.
        /// </summary>
        [Header("시뮬레이션")]
        [Tooltip("난수 기본 시드. 바꾸면 모든 Day의 물건·주문 구성이 달라짐")]
        public int BaseSeed = 20261116;

        /// <summary>
        /// 시뮬레이션 한 스텝의 길이(초). 0.05면 게임 속 1초 = 20스텝.
        /// 작을수록 정밀하지만 계산이 많아진다. 배속은 이 값을 바꾸는 게 아니라 프레임당 스텝 수를 늘려서 처리한다.
        /// </summary>
        [Tooltip("시뮬레이션 한 스텝 길이(초). 0.05 = 게임 속 1초에 20스텝")]
        [Min(0.001f)] public float TickSeconds = 0.05f;

        // ── 돈 ─────────────────────────────────

        /// <summary>새 게임 시작 때 가진 돈(원).</summary>
        [Header("돈")]
        [Tooltip("새 게임 시작 돈(원)")]
        public float StartMoney = 70f;

        /// <summary>주문 완료 시 물건 1개당 받는 돈(원). 주문이 끝까지 채워졌을 때 수량 × 이 값을 한 번에 받는다.</summary>
        [Tooltip("주문 완료 시 물건 1개당 보상(원)")]
        public float RewardPerItem = 1.5f;

        /// <summary>오늘 지은 설비를 철거할 때 돌려받는 비율. 1 = 설치비 전액.</summary>
        [Tooltip("오늘 지은 설비 철거 시 환불 비율 (1 = 전액)")]
        public float RefundSameDay = 1f;

        /// <summary>전날 이전에 지은 설비를 철거할 때 돌려받는 비율. 0.5 = 설치비 절반.</summary>
        [Tooltip("전날 이전에 지은 설비 철거 시 환불 비율 (0.5 = 절반)")]
        public float RefundOtherDay = 0.5f;

        /// <summary>새 게임 때 깔아 준 시작 배치(MapLayout.Starting)를 철거할 때 돌려받는 비율. 0 = 환불 없음(공짜로 받은 것이라).</summary>
        [Tooltip("시작 배치 설비 철거 시 환불 비율 (0 = 없음)")]
        public float RefundStarting = 0f;

        // ── 주문 ─────────────────────────────────

        /// <summary>
        /// 출고구 하나에 쌓일 수 있는 대기 주문 수. 이미 이만큼 쌓여 있으면 새 주문은 들어오지 않고
        /// "고객이 돌아감"(Satisfaction.OrderDropped 감점)으로 처리된다. 꺼내는 중인 주문도 대기로 센다.
        /// </summary>
        [Header("주문")]
        [Tooltip("출고구당 대기 주문 상한. 넘치면 새 주문은 고객이 돌아감(감점)")]
        [Min(1)] public int MaxPendingOrders = 4;

        // ── 묶음 설정 (아래 클래스들) ─────────────────

        /// <summary>만족도 시작값과 이벤트별 증감.</summary>
        [Header("세부 규칙")]
        [Tooltip("만족도 시작값과 이벤트별 증감")]
        public SatisfactionSettings Satisfaction = new SatisfactionSettings();

        /// <summary>출고구가 창고에서 물건을 꺼낼 때 걸리는 시간 규칙(시간복잡도).</summary>
        [Tooltip("창고에서 꺼내는 시간 규칙(시간복잡도)")]
        public PickCostModel PickCost = new PickCostModel();

        /// <summary>벨트 속도와 간격.</summary>
        [Tooltip("벨트 속도와 간격")]
        public BeltSettings Belt = new BeltSettings();

        /// <summary>운반 로봇 속도(창고 ↔ 출고구 왕복). 출고 처리량을 정하는 큰 손잡이.</summary>
        [Tooltip("운반 로봇 이동·내려놓기 시간")]
        public RobotSettings Robot = new RobotSettings();

        /// <summary>물건 목록: 종류별 이름, 고정 주문 방식, 유통기한 종류. 물건 번호는 ItemType 값.</summary>
        [Tooltip("물건 종류별 이름·주문 방식·유통기한")]
        public ItemCatalog Items = new ItemCatalog();
    }

    /// <summary>만족도 규칙. 0이 되면 게임오버. 음수 = 감점, 양수 = 가점.</summary>
    [Serializable]
    public class SatisfactionSettings
    {
        /// <summary>새 게임 시작 때 만족도.</summary>
        [Tooltip("새 게임 시작 만족도")]
        public float Start = 100f;

        /// <summary>만족도 최댓값. 가점을 받아도 이 이상 오르지 않는다.</summary>
        [Tooltip("만족도 최댓값")]
        public float Max = 100f;

        /// <summary>주문 하나를 끝까지 채웠을 때(주문 1건당, 물건 수와 무관).</summary>
        [Tooltip("주문 1건 완료 시 (+)")]
        public float OrderCompleted = 0.5f;
        [Tooltip("지연 배송 완료 시 적용하는 만족도")]
        public float LateDelivery = -3f;

        /// <summary>주문이 제한 시간 안에 다 채워지지 못했을 때(주문 1건당).</summary>
        [Tooltip("주문 1건 실패(시간 초과) 시 (−)")]
        public float OrderFailed = -6f;

        /// <summary>고객이 돌아감: 출고구 대기 주문이 꽉 차서(MaxPendingOrders) 새 주문을 못 받았을 때(주문 1건당).</summary>
        [Tooltip("대기 주문이 꽉 차 고객이 돌아갈 때, 주문 1건당 (−)")]
        public float OrderDropped = -3f;

        /// <summary>
        /// 순서 위반: 꺼낸 물건이 주문 기준(선입·임박·최신)상 진짜 정답이 아니었을 때(물건 1개당).
        /// 주문 자체는 그대로 채워진다. 주문 종류별로 다르게 하려면 ViolationOverrides 사용.
        /// </summary>
        [Tooltip("순서 위반 물건 1개당 (−). 종류별로 다르게 하려면 아래 목록")]
        public float Violation = -2f;

        /// <summary>유통기한이 지나 창고에서 버려졌을 때(물건 1개당).</summary>
        [Tooltip("유통기한 폐기 물건 1개당 (−)")]
        public float Discarded = -3f;

        /// <summary>입고 거부: 입고구가 꽉 차서(벨트가 막혀서) 물건을 못 받았을 때(물건 1개당).</summary>
        [Tooltip("입고 거부 물건 1개당 (−)")]
        public float Rejected = -4f;

        /// <summary>
        /// 하루 결산 때 유지비가 모자란 경우, 모자란 1원당 감점.
        /// 예: 유지비 20원인데 돈이 15원뿐이면 5원 모자람 → 5 × −0.2 = −1.
        /// </summary>
        [Tooltip("유지비가 모자랄 때 1원당 (−)")]
        public float PerUpkeepDebt = -0.2f;

        /// <summary>
        /// 주문 종류별로 순서 위반 감점을 다르게 할 때 쓰는 목록 (예: 임박순만 −4).
        /// 목록에 없는 종류는 위의 Violation 값을 쓴다.
        /// </summary>
        [Tooltip("주문 종류별 위반 감점 덮어쓰기 (예: 임박순만 −4)")]
        public List<OrderKindPenalty> ViolationOverrides = new List<OrderKindPenalty>();

        /// <summary>이 주문 종류의 위반 감점. 덮어쓴 값이 있으면 그걸, 없으면 기본 Violation.</summary>
        public float GetViolationPenalty(OrderKind kind)
        {
            foreach (var o in ViolationOverrides)
                if (o.Kind == kind) return o.Penalty;
            return Violation;
        }
    }

    /// <summary>ViolationOverrides의 한 줄: "이 주문 종류는 위반 감점을 이만큼".</summary>
    [Serializable]
    public class OrderKindPenalty
    {
        /// <summary>대상 주문 종류.</summary>
        [Tooltip("대상 주문 종류")]
        public OrderKind Kind;

        /// <summary>그 종류의 위반 감점(음수).</summary>
        [Tooltip("그 종류의 위반 감점(음수)")]
        public float Penalty = -2f;
    }

    /// <summary>
    /// 꺼내기 시간 모델. 게임이 가르치는 시간복잡도가 여기 숫자로 표현된다.
    /// 출고구는 꺼내는 동안 바빠서 다음 주문을 못 받으므로, 시간이 길수록 주문 실패 위험이 커진다.
    /// 창고를 여러 개 확인하면 확인 시간은 전부 더하고, 꺼내는 시간은 실제로 꺼낸 창고 것만 더한다.
    /// </summary>
    [Serializable]
    public class PickCostModel
    {
        /// <summary>맨 앞만 보는 창고(큐·스택·힙)에서 맨 앞 물건을 확인하는 시간(창고 1개당). O(1).</summary>
        [Tooltip("맨 앞만 보는 창고(큐·스택·힙)의 맨 앞 확인 시간, 창고 1개당. O(1)")]
        public float PeekSeconds = 0.1f;

        /// <summary>물건을 실제로 꺼내는 기본 시간(모든 창고 공통).</summary>
        [Tooltip("물건을 실제로 꺼내는 기본 시간")]
        public float TakeSeconds = 0.6f;

        /// <summary>
        /// 힙에서 꺼낸 뒤 다시 정리(sift-down)하는 시간, 트리 한 층당.
        /// 힙은 꺼낼 때 TakeSeconds + 이 값 × log₂(물건 수 + 1)이 걸린다. O(log n).
        /// </summary>
        [Tooltip("힙 정리 시간, 트리 한 층당. 총 = 이 값 × log₂(n+1). O(log n)")]
        public float HeapSiftSecondsPerLevel = 0.3f;

        /// <summary>하나씩 뒤질 때 물건 1개를 확인하는 시간. 기본 창고처럼 다 뒤지면 이 값 × 물건 수. O(n).</summary>
        [Tooltip("하나씩 뒤질 때 물건 1개 확인 시간. O(n)")]
        public float ScanSecondsPerItem = 0.28f;

        /// <summary>해시 창고에서 상품 지정 주문일 때 모양 칸으로 바로 찾아가는 시간. O(1).</summary>
        [Tooltip("해시에서 모양 칸으로 바로 찾아가는 시간. O(1)")]
        public float HashLookupSeconds = 0.1f;

        /// <summary>힙에 물건이 count개 있을 때 꺼낸 뒤 정리하는 데 드는 시간.</summary>
        public float HeapSiftSeconds(int count)
            => HeapSiftSecondsPerLevel * (float)(Math.Log(count + 1) / Math.Log(2));
    }

    /// <summary>벨트(교차로·분류기·분배기 포함) 이동 규칙.</summary>
    [Serializable]
    public class BeltSettings
    {
        /// <summary>물건이 타일 한 칸을 지나는 데 걸리는 시간(초). 작을수록 빠름.</summary>
        [Tooltip("물건이 한 칸 지나는 시간(초). 작을수록 빠름")]
        public float SecondsPerTile = 0.5f;

        /// <summary>
        /// 한 칸에 동시에 올라갈 수 있는 물건 수. 물건끼리 이 간격(1/이 값 칸)을 유지하고, 앞이 막히면 뒤가 밀린다.
        /// 설비 정의(FacilitySpec)의 Capacity를 넣으면 그 설비만 따로 정할 수 있다.
        /// </summary>
        [Tooltip("한 칸에 동시에 올라갈 수 있는 물건 수")]
        [Min(1)] public int ItemsPerTile = 2;

        /// <summary>
        /// 분류 교차로를 물건 하나가 지나는 시간(초). 이름표를 읽는 장치라 컨베이어보다 느리게 둔다.
        /// 해시 분류기는 계산만 해서 컨베이어 속도(SecondsPerTile)로 지나간다 → 물량이 많으면 해시가 빠르다.
        /// </summary>
        [Tooltip("분류 교차로 통과 시간(초). 컨베이어보다 느리게")]
        [Min(0.01f)] public float TypeSorterSecondsPerTile = 0.8f;
    }

    /// <summary>운반 로봇 시간 규칙. 꺼내는 시간은 PickCost(창고 자료구조)가 따로 정한다.</summary>
    [Serializable]
    public class RobotSettings
    {
        [Min(1)] public int Count = 2;

        /// <summary>로봇이 한 칸 움직이는 데 걸리는 시간(초). 작을수록 빠름.</summary>
        [Tooltip("로봇이 한 칸 움직이는 시간(초). 작을수록 빠름")]
        [Min(0.01f)] public float SecondsPerTile = 0.2f;

        /// <summary>출고구에 물건을 내려놓는 데 걸리는 시간(초). 이게 끝나야 배달 완료.</summary>
        [Tooltip("출고구에 내려놓는 시간(초)")]
        [Min(0f)] public float UnloadSeconds = 0.5f;
    }
}
