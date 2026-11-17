// ───────────────────────────────────────────────────────────────
// [1단계 버전] 하루 흐름 이벤트 + 돈·만족도 이벤트만 있다.
//  2단계: 설치·물건 이벤트 추가 / 3단계: 주문 이벤트 추가(완성본)
// 돈·만족도 이벤트는 아직 보내는 쪽이 없지만, 듣는 쪽(DebugHud)을 먼저 만들 수 있게 미리 둔다.
// ───────────────────────────────────────────────────────────────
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

    /// <summary>만족도가 바뀐 이유. 이벤트에 실려 다니는 값이라 이벤트 파일에 둔다.</summary>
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

    // ── 흐름 ─────────────────────────────────────
    public readonly struct DayStartedEvent
    {
        public readonly int Day;
        public DayStartedEvent(int day) { Day = day; }
    }

    /// <summary>운영 단계 시작(시간이 흐르기 시작). "운영 다시하기"에서도 발생한다.</summary>
    public readonly struct RunStartedEvent
    {
        public readonly int Day;
        public RunStartedEvent(int day) { Day = day; }
    }

    public readonly struct DayEndedEvent
    {
        public readonly int Day;
        public DayEndedEvent(int day) { Day = day; }
    }

    public readonly struct PhaseChangedEvent
    {
        public readonly GamePhaseId From;
        public readonly GamePhaseId To;
        public PhaseChangedEvent(GamePhaseId from, GamePhaseId to) { From = from; To = to; }
    }

    public readonly struct GameOverEvent
    {
        public readonly int Day;
        public GameOverEvent(int day) { Day = day; }
    }

    // ── 돈·만족도 ─────────────────────────────────
    public readonly struct MoneyChangedEvent
    {
        public readonly float Money;
        public readonly float Delta;
        public readonly string Reason;
        public MoneyChangedEvent(float money, float delta, string reason) { Money = money; Delta = delta; Reason = reason; }
    }

    public readonly struct UpkeepDebtEvent
    {
        public readonly float Debt;
        public UpkeepDebtEvent(float debt) { Debt = debt; }
    }

    public readonly struct SatisfactionChangedEvent
    {
        public readonly float Value;
        public readonly float Delta;
        public readonly SatisfactionReason Reason;
        public SatisfactionChangedEvent(float value, float delta, SatisfactionReason reason) { Value = value; Delta = delta; Reason = reason; }
    }
}
