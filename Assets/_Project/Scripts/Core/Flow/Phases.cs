namespace Mosaic.Core
{
    // ═══════════════════════════════════════════════════════════════
    //  게임 단계 4개.  흐름:
    //
    //   [Build 정비] ──StartRun──▶ [Run 운영] ──시간 끝──▶ [Result 결산] ──NextDay──▶ [Build] (다음 날)
    //                                  │                        │
    //                                  └─만족도 0──▶ [GameOver] ├─RetryRun──▶ [Run]  (같은 날, 배치 그대로)
    //                                                           └─RetryBuild─▶ [Build](같은 날 정비부터)
    //   (GameOver에서도 RetryRun/RetryBuild 가능)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 단계 공통 부모. GameSession 참조를 들고 있고, Enter/Exit/Tick의 "아무것도 안 함" 기본값을 준다.
    /// 자식은 필요한 것만 override 하면 된다.
    /// </summary>
    /// <remarks>
    /// IGamePhase 인터페이스와 이 부모 클래스가 같이 있는 건 "약속 + 기본 구현" 스타일이다.
    /// 솔직히 지금은 모든 단계가 이 부모를 상속해서 인터페이스 쪽은 없어도 동작이 같다(지워도 됨).
    /// </remarks>
    public abstract class GamePhaseBase : IGamePhase
    {
        protected GamePhaseBase(GameSession session)
        {
            Session = session;
        }

        /// <summary>게임 전체. 단계가 시뮬레이션·배치·경제 등에 접근하는 통로.</summary>
        protected GameSession Session { get; }

        public abstract GamePhaseId Id { get; }
        public virtual void Enter() { }
        public virtual void Exit() { }
        public virtual void Tick(float dt) { }
    }

    /// <summary>정비 단계: 시간 정지. 설치·철거·회전 가능.</summary>
    public sealed class BuildPhase : GamePhaseBase
    {
        public BuildPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Build;

        // 설치 허용 스위치를 켜고 끈다. PlacementService가 이 값을 보고 설치 요청을 거절한다.
        public override void Enter() => Session.Placement.IsBuildAllowed = true;
        public override void Exit() => Session.Placement.IsBuildAllowed = false;
    }

    /// <summary>운영 단계: 시뮬레이션이 돈다. 하루가 끝나거나 만족도가 0이 되면 다음 단계로.</summary>
    public sealed class RunPhase : GamePhaseBase
    {
        public RunPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Run;

        public override void Enter() => Session.Simulation.StartRun();
        public override void Exit() => Session.Simulation.EndRun();   // 남은 물건 반송

        public override void Tick(float dt)
        {
            Session.Simulation.Step(dt);

            // 만족도 0 체크를 시간 체크보다 먼저: 마지막 순간에 0이 됐으면 결과가 아니라 게임 오버.
            if (Session.Satisfaction.IsDepleted) Session.Flow.ChangeTo(GamePhaseId.GameOver);
            else if (Session.Simulation.IsDayFinished) Session.Flow.ChangeTo(GamePhaseId.Result);
        }
    }

    /// <summary>하루 결산: 유지비 정산 후 대기. UI가 NextDay / RetryRun / RetryBuild 중 하나를 부른다.</summary>
    public sealed class ResultPhase : GamePhaseBase
    {
        public ResultPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Result;
        public override void Enter() => Session.SettleDay();   // 유지비 빼고 DayEnded 이벤트
    }

    /// <summary>게임 오버: 이벤트만 발행하고 대기. 재도전은 가능.</summary>
    public sealed class GameOverPhase : GamePhaseBase
    {
        public GameOverPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.GameOver;
        public override void Enter() => Session.Events.RaiseGameOver(Session.CurrentDay);
    }
}
