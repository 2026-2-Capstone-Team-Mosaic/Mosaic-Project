// ───────────────────────────────────────────────────────────────
// [1단계 버전] 단계 전환만 한다.
//  2단계: 정비 단계에서 설치 허용 켜고 끄기 추가
//  4단계: 만족도 0이면 게임오버 추가(완성본)
// ───────────────────────────────────────────────────────────────
namespace Mosaic.Core
{
    public abstract class GamePhaseBase : IGamePhase
    {
        protected GamePhaseBase(GameSession session)
        {
            Session = session;
        }

        protected GameSession Session { get; }
        public abstract GamePhaseId Id { get; }
        public virtual void Enter() { }
        public virtual void Exit() { }
        public virtual void Tick(float dt) { }
    }

    /// <summary>정비 단계: 시간 정지. (2단계부터 설치 가능)</summary>
    public sealed class BuildPhase : GamePhaseBase
    {
        public BuildPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Build;
    }

    /// <summary>운영 단계: 시뮬레이션이 돈다. 하루가 끝나면 결산으로.</summary>
    public sealed class RunPhase : GamePhaseBase
    {
        public RunPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Run;

        public override void Enter() => Session.Simulation.StartRun();
        public override void Exit() => Session.Simulation.EndRun();

        public override void Tick(float dt)
        {
            Session.Simulation.Step(dt);
            if (Session.Simulation.IsDayFinished) Session.Flow.ChangeTo(GamePhaseId.Result);
        }
    }

    /// <summary>하루 결산: 대기. UI(지금은 단축키)가 NextDay/RetryRun/RetryBuild 중 하나를 부른다.</summary>
    public sealed class ResultPhase : GamePhaseBase
    {
        public ResultPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.Result;
        public override void Enter() => Session.SettleDay();
    }

    public sealed class GameOverPhase : GamePhaseBase
    {
        public GameOverPhase(GameSession session) : base(session) { }
        public override GamePhaseId Id => GamePhaseId.GameOver;
        public override void Enter() => Session.Events.RaiseGameOver(Session.CurrentDay);
    }
}
