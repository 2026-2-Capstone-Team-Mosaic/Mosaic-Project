// ───────────────────────────────────────────────────────────────
// [3단계(완성본) + 배치 데모 병합] 원본 3단계(완성본) 파일에 팀원의 배치 데모 이벤트 3개를 붙인 버전.
// ───────────────────────────────────────────────────────────────
using System;

namespace Mosaic.Core
{
    /// <summary>게임 단계 이름표. 실제 동작은 Phases.cs의 각 단계 클래스에 있다.</summary>
    public enum GamePhaseId
    {
        None,     // 게임 시작 전
        Build,    // 정비 단계 (시간 정지, 설치 가능)
        Run,      // 운영 단계 (시간 흐름)
        Result,   // 하루 결산 (유지비 정산 후 대기)
        GameOver, // 만족도 0
    }

    /// <summary>
    /// 만족도가 바뀐 이유. SatisfactionChanged 이벤트에 실려 다닌다.
    /// 화면은 이걸 보고 "주문 실패 -6" 같은 문구를 띄우고, 통계(DayStats)는 Reset을 빼고 센다.
    /// 이 enum을 서비스 파일이 아니라 여기 둔 이유: 이벤트 선언이 이 타입을 쓰기 때문에,
    /// 단계별로 파일을 넣을 때 GameEvents.cs 하나만 있어도 컴파일되게 하려고.
    /// </summary>
    public enum SatisfactionReason
    {
        Reset,           // 새 게임·재도전 복원으로 값을 덮어씀 (플레이 결과 아님)
        OrderCompleted,  // 주문 완료
        OrderFailed,     // 주문 시간 초과
        Violation = 3,   // 순서 위반
        Discarded = 4,   // 유통기한 지나 폐기
        Rejected = 5,    // 입고구 꽉 차서 거부
        UpkeepDebt = 6,  // 유지비 못 냄
        LateDelivery = 7,  // 시간 넘겨 늦게 배송
        OrderDropped = 8,  // 대기 주문이 꽉 차 고객이 돌아감
        // 번호는 고정: 새 이유는 맨 뒤에 다음 번호로 추가 (중간에 끼우면 번호가 겹치거나 밀림)
    }

    /// <summary>
    /// 게임에서 일어나는 일 목록. 시스템끼리 서로를 직접 부르지 않고 이걸 통해 소식을 주고받는다.
    /// 예: 출고구는 RaiseOrderFailed만 부르고, 만족도·통계·UI가 각자 OrderFailed를 듣는다.
    ///
    /// 쓰는 법
    /// - 듣기(구독):   events.OrderFailed += OnOrderFailed;   그만 듣기: events.OrderFailed -= OnOrderFailed;
    /// - 알리기(발행): events.RaiseOrderFailed(this, order);   ← Core 안에서만 부를 수 있다(internal)
    ///
    /// 해제 규칙
    /// - Core 서비스(돈·만족도·통계)는 GameSession과 수명이 같아서 해제하지 않는다. 람다로 바로 붙여도 된다.
    /// - 화면 쪽은 세션보다 먼저 사라질 수 있으니 Bind에서 +=, Unbind에서 같은 메서드로 -= 한다.
    ///   (람다는 -= 로 뗄 수 없으니 화면 쪽은 이름 있는 메서드로 구독)
    ///
    /// 새 이벤트 추가: event 선언 한 줄 + Raise 메서드 한 줄.
    ///
    /// event 키워드의 의미: 밖에서는 += / -= 만 할 수 있고, 직접 호출(Invoke)이나 = null 덮어쓰기는 못 한다.
    /// Action&lt;A, B&gt; = "A, B를 받고 아무것도 안 돌려주는 함수"를 담는 델리게이트 타입.
    /// 이벤트마다 "발행: 누가 Raise / 구독: 누가 +=" 를 적어 뒀다. 바뀌면 같이 고칠 것.
    /// </summary>
    public sealed class GameEvents
    {
        // ── 배치 데모 (팀원 chan527, 11-19) ─────────────────────
        // GridPlacementDemo 씬 전용. GameSession과는 아직 연결 안 됨(데모가 GameEvents를 따로 하나 만들어 씀).
        // 2단계 정식 설치 이벤트(FacilityPlaced 등)와 별개다. 나중에 GridMap/PlacementService로 통합하면 지운다.
        /// <summary>발행: GridPlacementService.TryPlace / 구독: GridPlacementView</summary>
        public event Action<GridPlacement> OnGridObjectPlaced;
        /// <summary>발행: GridPlacementService.TryRemove / 구독: GridPlacementView</summary>
        public event Action<GridPos> OnGridObjectRemoved;
        /// <summary>발행: GridPlacementService.TryRotate / 구독: GridPlacementView</summary>
        public event Action<GridPlacement> OnGridObjectRotated;
        public event Action<GridPos> OnConveyorConnectionsChanged;

        internal void RaiseGridObjectPlaced(GridPlacement placement) => OnGridObjectPlaced?.Invoke(placement);
        internal void RaiseGridObjectRemoved(GridPos position) => OnGridObjectRemoved?.Invoke(position);
        internal void RaiseGridObjectRotated(GridPlacement placement) => OnGridObjectRotated?.Invoke(placement);
        internal void RaiseConveyorConnectionsChanged(GridPos position) => OnConveyorConnectionsChanged?.Invoke(position);

        // ── 흐름 ─────────────────────────────
        /// <summary>새 하루의 정비 단계가 시작됨. (Day 번호)
        /// 발행: GameSession.BeginDay / 구독: HudView, BuildToolbarView(해금 버튼 갱신)</summary>
        public event Action<int> DayStarted;
        /// <summary>운영(시간 흐름)이 시작됨. "그날 운영 다시"에서도 발생. (Day 번호)
        /// 발행: Simulation.StartRun / 구독: DayStats(통계 초기화)</summary>
        public event Action<int> RunStarted;
        /// <summary>하루 결산이 끝남. (Day 번호)
        /// 발행: GameSession.SettleDay / 구독: 지금은 없음(결과 화면은 PhaseChanged로 뜸)</summary>
        public event Action<int> DayEnded;
        /// <summary>단계가 바뀜. (이전 단계, 새 단계)
        /// 발행: GameFlow.ChangeTo / 구독: HudView, TimeControlView, BuildToolbarView, DayResultView, DebugEventLogger
        /// 화면 패널 전환은 대부분 이 이벤트 하나로 한다.</summary>
        public event Action<GamePhaseId, GamePhaseId> PhaseChanged;
        /// <summary>만족도 0으로 게임오버. (Day 번호)
        /// 발행: GameOverPhase.Enter / 구독: 지금은 없음(PhaseChanged로 처리)</summary>
        public event Action<int> GameOver;

        // ── 설치 ─────────────────────────────
        /// <summary>설비가 놓임(플레이어 설치, 고정 배치, 재도전 복원 전부).
        /// 발행: PlacementService / 구독: GridView(3D 모델 생성)</summary>
        public event Action<Facility> FacilityPlaced;
        /// <summary>설비가 치워짐. (철거된 설비, 환불액 — ClearAll이면 0)
        /// 발행: PlacementService / 구독: GridView(모델 제거)</summary>
        public event Action<Facility, float> FacilityRemoved;
        /// <summary>회전 등 설비 상태가 바뀜.
        /// 발행: PlacementService.TryRotate / 구독: GridView(모델 회전)</summary>
        public event Action<Facility> FacilityChanged;

        // ── 물건 ─────────────────────────────
        /// <summary>입고구에 물건이 들어옴.
        /// 발행: InboundFacility.Deliver / 구독: DayStats</summary>
        public event Action<Item, InboundFacility> ItemSpawned;
        /// <summary>입고구가 꽉 차서 물건을 못 받음(입고 거부).
        /// 발행: InboundFacility.Deliver / 구독: SatisfactionService(감점), DayStats, DebugEventLogger</summary>
        public event Action<Item, InboundFacility> ItemRejected;
        /// <summary>창고에 물건이 들어감.
        /// 발행: StorageFacility.TryAccept / 구독: InspectorView</summary>
        public event Action<Item, StorageFacility> ItemStored;
        /// <summary>로봇이 창고에서 물건을 꺼내 적재함. 출고구 전달(ItemPicked)보다 먼저 발생한다.</summary>
        public event Action<Item, StorageFacility> ItemLoaded;
        /// <summary>유통기한이 지나 버려짐. (물건, 버려진 곳)
        /// 발행: StorageFacility.Tick / 구독: SatisfactionService(감점), DayStats, DebugEventLogger</summary>
        public event Action<Item, Facility> ItemDiscarded;
        /// <summary>하루가 끝나 남은 재고를 반송함. (개수)
        /// 발행: Simulation.EndRun / 구독: DayStats</summary>
        public event Action<int> ItemsReturned;

        // ── 주문 ─────────────────────────────
        /// <summary>새 주문이 출고구에 붙음.
        /// 발행: OrderScheduler / 구독: DebugEventLogger (주문 레일 UI는 이벤트 대신 0.2초마다 직접 읽음)</summary>
        public event Action<Order> OrderCreated;
        /// <summary>주문을 끝까지 채움.
        /// 발행: OutboundFacility / 구독: EconomyService(보상), SatisfactionService, DayStats, DebugEventLogger</summary>
        public event Action<OutboundFacility, Order> OrderCompleted;
        public event Action<OutboundFacility, Order> OrderDeliveredLate;
        internal void RaiseOrderDeliveredLate(OutboundFacility port, Order order)
            => OrderDeliveredLate?.Invoke(port, order);
        /// <summary>제한 시간 초과로 주문 실패.
        /// 발행: OutboundFacility / 구독: SatisfactionService(감점), DayStats, DebugEventLogger</summary>
        public event Action<OutboundFacility, Order> OrderFailed;
        /// <summary>출고구 대기 주문이 꽉 차서(BalanceSettings.MaxPendingOrders) 새 주문이 안 들어감 = "고객이 돌아감".
        /// 이 주문은 출고구 목록에 들어가지 않는다(OrderCreated도 안 나감).
        /// 발행: OrderScheduler / 구독: SatisfactionService(감점), DayStats, DebugEventLogger</summary>
        public event Action<OutboundFacility, Order> OrderDropped;
        /// <summary>출고구가 물건 하나를 다 꺼냄(꺼내는 시간이 끝난 시점).
        /// 발행: OutboundFacility / 구독: DayStats, DebugEventLogger</summary>
        public event Action<OutboundFacility, Order, PickResult> ItemPicked;
        /// <summary>꺼낸 물건이 주문 기준상 정답이 아니었음(순서 위반).
        /// 발행: OutboundFacility / 구독: SatisfactionService(종류별 감점), DayStats, DebugEventLogger</summary>
        public event Action<OutboundFacility, Order, OrderViolation> OrderViolated;

        // ── 돈·만족도 ─────────────────────────
        /// <summary>(현재 돈, 변화량, 이유)
        /// 발행: EconomyService / 구독: HudView, DebugHud</summary>
        public event Action<float, float, string> MoneyChanged;
        /// <summary>유지비가 모자람. (모자란 금액)
        /// 발행: EconomyService.ChargeDailyUpkeep / 구독: SatisfactionService(감점)</summary>
        public event Action<float> UpkeepDebt;
        /// <summary>(현재 만족도, 변화량, 이유)
        /// 발행: SatisfactionService / 구독: HudView, DebugHud, DayStats</summary>
        public event Action<float, float, SatisfactionReason> SatisfactionChanged;

        // ── 발행: Core 안에서만 부른다 ──────────────
        // ?.Invoke = 듣는 쪽이 하나도 없으면(null) 그냥 넘어가고, 있으면 전부 순서대로 호출.
        internal void RaiseDayStarted(int day) => DayStarted?.Invoke(day);
        internal void RaiseRunStarted(int day) => RunStarted?.Invoke(day);
        internal void RaiseDayEnded(int day) => DayEnded?.Invoke(day);
        internal void RaisePhaseChanged(GamePhaseId from, GamePhaseId to) => PhaseChanged?.Invoke(from, to);
        internal void RaiseGameOver(int day) => GameOver?.Invoke(day);

        internal void RaiseFacilityPlaced(Facility f) => FacilityPlaced?.Invoke(f);
        internal void RaiseFacilityRemoved(Facility f, float refund) => FacilityRemoved?.Invoke(f, refund);
        internal void RaiseFacilityChanged(Facility f) => FacilityChanged?.Invoke(f);

        internal void RaiseItemSpawned(Item item, InboundFacility at) => ItemSpawned?.Invoke(item, at);
        internal void RaiseItemRejected(Item item, InboundFacility at) => ItemRejected?.Invoke(item, at);
        internal void RaiseItemLoaded(Item item, StorageFacility at) => ItemLoaded?.Invoke(item, at);
        internal void RaiseItemStored(Item item, StorageFacility at) => ItemStored?.Invoke(item, at);
        internal void RaiseItemDiscarded(Item item, Facility at) => ItemDiscarded?.Invoke(item, at);
        internal void RaiseItemsReturned(int count) => ItemsReturned?.Invoke(count);

        internal void RaiseOrderCreated(Order order) => OrderCreated?.Invoke(order);
        internal void RaiseOrderCompleted(OutboundFacility o, Order order) => OrderCompleted?.Invoke(o, order);
        internal void RaiseOrderFailed(OutboundFacility o, Order order) => OrderFailed?.Invoke(o, order);
        internal void RaiseOrderDropped(OutboundFacility o, Order order) => OrderDropped?.Invoke(o, order);
        internal void RaiseItemPicked(OutboundFacility o, Order order, PickResult r) => ItemPicked?.Invoke(o, order, r);
        internal void RaiseOrderViolated(OutboundFacility o, Order order, OrderViolation v) => OrderViolated?.Invoke(o, order, v);

        internal void RaiseMoneyChanged(float money, float delta, string reason) => MoneyChanged?.Invoke(money, delta, reason);
        internal void RaiseUpkeepDebt(float debt) => UpkeepDebt?.Invoke(debt);
        internal void RaiseSatisfactionChanged(float value, float delta, SatisfactionReason why) => SatisfactionChanged?.Invoke(value, delta, why);
    }
}
