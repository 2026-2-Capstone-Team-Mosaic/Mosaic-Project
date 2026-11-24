// ───────────────────────────────────────────────────────────────
// [1단계 버전] 부품 없는 뼈대. 하루가 정비 → 운영 → 결산으로 돌기만 한다.
//  2단계: 격자·설치·입고 일정
//  3단계: 주문 규칙·꺼내기·심판·주문 일정·통계
//  4단계: 돈·만족도·다시하기 복원(완성본)
// 단계가 올라갈 때마다 이 파일의 생성자에 부품이 한두 줄씩 늘어나는 걸 보면 된다.
// ───────────────────────────────────────────────────────────────
using System;

namespace Mosaic.Core
{
    /// <summary>GameSession을 만들 때 필요한 재료. 비워 둔 항목은 기본 구현을 쓴다.</summary>
    public sealed class GameSessionSetup
    {
        public BalanceSettings Balance;
        public IDayProvider Days;
    }

    /// <summary>
    /// 게임 한 판의 최상위 객체(Facade). 서비스들을 만들어 연결하고, UI가 부를 명령(StartRun, NextDay…)을 제공한다.
    ///
    /// "GameManager 싱글턴" 대신 이 구조를 쓴 이유:
    /// - 무엇이 무엇에 의존하는지 생성자에서 한눈에 보인다.
    /// - 유니티 없이 new GameSession(...)으로 한 판을 통째로 돌릴 수 있다(테스트, 밸런스 자동 시뮬).
    /// - 유니티 쪽에서는 GameBootstrap이 이걸 하나 만들어서 뷰들에 나눠 준다.
    /// </summary>
    public sealed class GameSession
    {
        public GameSession(GameSessionSetup setup)
        {
            Settings = setup.Balance ?? new BalanceSettings();
            Days = setup.Days ?? throw new ArgumentException("Days(IDayProvider)가 필요합니다.");

            Events = new GameEvents();
            Context = new SimContext(Events, Settings);
            Simulation = new Simulation(Context);

            Flow = new GameFlow(Events);
            Flow.Register(new BuildPhase(this));
            Flow.Register(new RunPhase(this));
            Flow.Register(new ResultPhase(this));
            Flow.Register(new GameOverPhase(this));
        }

        public BalanceSettings Settings { get; }
        public IDayProvider Days { get; }
        public GameEvents Events { get; }
        public SimContext Context { get; }
        public Simulation Simulation { get; }
        public GameFlow Flow { get; }

        public int CurrentDay => Context.Day?.Number ?? 0;
        public DaySettings CurrentDaySettings => Context.Day?.Settings;

        // ── UI가 부르는 명령들 ─────────────────────────

        public void StartNewGame(int startDay = 1)
        {
            Simulation.EndRun();
            BeginDay(startDay);
        }

        /// <summary>정비 → 운영.</summary>
        public bool StartRun()
        {
            if (Flow.CurrentId != GamePhaseId.Build) return false;
            Flow.ChangeTo(GamePhaseId.Run);
            return true;
        }

        public bool NextDay()
        {
            if (Flow.CurrentId != GamePhaseId.Result) return false;
            BeginDay(CurrentDay + 1);
            return true;
        }

        /// <summary>그날 운영 다시. (4단계에서 배치·돈 복원이 추가된다)</summary>
        public bool RetryRun()
        {
            if (!CanRetry) return false;
            ResetDayContext();
            Flow.ChangeTo(GamePhaseId.Run);
            return true;
        }

        /// <summary>그날 정비부터 다시. (4단계에서 배치·돈 복원이 추가된다)</summary>
        public bool RetryBuild()
        {
            if (!CanRetry) return false;
            ResetDayContext();
            Flow.ChangeTo(GamePhaseId.Build);
            return true;
        }

        public void Tick(float dt) => Flow.Tick(dt);

        // ── 내부 ───────────────────────────────────

        private bool CanRetry => Flow.CurrentId == GamePhaseId.Result || Flow.CurrentId == GamePhaseId.GameOver;

        private void BeginDay(int day)
        {
            var settings = Days.GetDay(day) ?? throw new InvalidOperationException($"Day {day} 설정이 없습니다.");
            Simulation.PrepareDay(new DayContext(day, settings, Settings.BaseSeed));
            Events.RaiseDayStarted(day);
            Flow.ChangeTo(GamePhaseId.Build);
        }

        /// <summary>난수 스트림을 처음 상태로 되돌린다(같은 날 재현).</summary>
        private void ResetDayContext()
            => Simulation.PrepareDay(new DayContext(CurrentDay, CurrentDaySettings, Settings.BaseSeed));

        internal void SettleDay() => Events.RaiseDayEnded(CurrentDay);

    }
}
