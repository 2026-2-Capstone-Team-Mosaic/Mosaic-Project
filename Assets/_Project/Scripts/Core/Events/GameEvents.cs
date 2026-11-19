// ───────────────────────────────────────────────────────────────
// [1단계 버전 + 배치 데모] 하루 흐름·돈·만족도와 독립 그리드 배치 이벤트.
//  2단계: 설치·물건 이벤트 추가 / 3단계: 주문 이벤트 추가(완성본)
// 돈·만족도 이벤트는 아직 알리는 쪽이 없지만, 듣는 쪽(DebugHud)을 먼저 만들 수 있게 미리 둔다.
// 아래 설명의 OrderFailed 예시는 3단계에서 생긴다.
// ───────────────────────────────────────────────────────────────
using System;

namespace Mosaic.Core
{
    public enum GamePhaseId
    {
        None,
        Build,    // 정비 단계 (시간 정지, 설치 가능)
        Run,      // 운영 단계
        Result,   // 하루 결산
        GameOver,
    }

    /// <summary>만족도가 바뀐 이유. 만족도 이벤트에 실려 다닌다.</summary>
    public enum SatisfactionReason
    {
        Reset,
        OrderCompleted,
        OrderFailed,
        Violation,
        Discarded,
        Rejected,
        UpkeepDebt,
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
    /// </summary>
    public sealed class GameEvents
    {
        // 배치 데모: GridPlacementService가 발행하고 GridPlacementView가 구독한다.
        public event Action<GridPlacement> OnGridObjectPlaced;
        public event Action<GridPos> OnGridObjectRemoved;
        public event Action<GridPlacement> OnGridObjectRotated;

        internal void RaiseGridObjectPlaced(GridPlacement placement) => OnGridObjectPlaced?.Invoke(placement);
        internal void RaiseGridObjectRemoved(GridPos position) => OnGridObjectRemoved?.Invoke(position);
        internal void RaiseGridObjectRotated(GridPlacement placement) => OnGridObjectRotated?.Invoke(placement);

        // ── 흐름 ─────────────────────────────
        /// <summary>새 하루의 정비 단계가 시작됨. (Day 번호)</summary>
        public event Action<int> DayStarted;
        /// <summary>운영(시간 흐름)이 시작됨. "그날 운영 다시"에서도 발생. (Day 번호)</summary>
        public event Action<int> RunStarted;
        /// <summary>하루 결산이 끝남. (Day 번호)</summary>
        public event Action<int> DayEnded;
        /// <summary>단계가 바뀜. (이전 단계, 새 단계)</summary>
        public event Action<GamePhaseId, GamePhaseId> PhaseChanged;
        /// <summary>만족도 0으로 게임오버. (Day 번호)</summary>
        public event Action<int> GameOver;

        // ── 돈·만족도 ─────────────────────────
        /// <summary>(현재 돈, 변화량, 이유)</summary>
        public event Action<float, float, string> MoneyChanged;
        /// <summary>유지비가 모자람. (모자란 금액)</summary>
        public event Action<float> UpkeepDebt;
        /// <summary>(현재 만족도, 변화량, 이유)</summary>
        public event Action<float, float, SatisfactionReason> SatisfactionChanged;

        // ── 발행: Core 안에서만 부른다 ──────────────
        // ?.Invoke = 듣는 쪽이 하나도 없으면(null) 그냥 넘어가고, 있으면 전부 순서대로 호출.
        internal void RaiseDayStarted(int day) => DayStarted?.Invoke(day);
        internal void RaiseRunStarted(int day) => RunStarted?.Invoke(day);
        internal void RaiseDayEnded(int day) => DayEnded?.Invoke(day);
        internal void RaisePhaseChanged(GamePhaseId from, GamePhaseId to) => PhaseChanged?.Invoke(from, to);
        internal void RaiseGameOver(int day) => GameOver?.Invoke(day);

        internal void RaiseMoneyChanged(float money, float delta, string reason) => MoneyChanged?.Invoke(money, delta, reason);
        internal void RaiseUpkeepDebt(float debt) => UpkeepDebt?.Invoke(debt);
        internal void RaiseSatisfactionChanged(float value, float delta, SatisfactionReason why) => SatisfactionChanged?.Invoke(value, delta, why);
    }
}
