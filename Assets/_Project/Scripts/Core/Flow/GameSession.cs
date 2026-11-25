// ───────────────────────────────────────────────────────────────
// [3단계 버전] 2단계 + 주문 규칙·꺼내기 정책·심판·주문 일정·통계.  (← 늘어난 줄에 "3단계" 표시)
//  4단계: 돈·만족도·다시하기 복원(완성본)
// ───────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// GameSession을 만들 때 필요한 재료 묶음. 비워 둔(null) 항목은 기본 구현을 쓴다.
    /// 생성자 매개변수를 늘어놓는 대신 이걸 쓰는 이유: 이름이 붙어 있어 읽기 쉽고, 단계가 올라가며 재료가 늘어도
    /// 생성자 모양이 안 바뀐다.
    /// 유니티에서는 GameBootstrap이 GameDatabase 에셋 값으로 채운다. 테스트는 TestWorld가 채운다.
    /// </summary>
    public sealed class GameSessionSetup
    {
        /// <summary>밸런스 숫자. null이면 코드 기본값.</summary>
        public BalanceSettings Balance;
        /// <summary>Day 설정 공급자. 필수(null이면 예외).</summary>
        public IDayProvider Days;
        /// <summary>설비 데이터 목록(가격, 용량…).</summary>
        public IReadOnlyList<FacilitySpec> Catalog;
        /// <summary>맵 크기·고정 설비·벽.</summary>
        public MapLayout Map;
        /// <summary>설비 생성기. null이면 FacilityFactory.CreateDefault().</summary>
        public FacilityFactory Factory;
        /// <summary>주문 규칙표. null이면 기본 5종.</summary>
        public OrderRuleRegistry Rules;               // 3단계
        /// <summary>꺼내기 정책. null이면 SequentialPickPolicy.</summary>
        public IPickPolicy PickPolicy;                // 3단계
    }

    /// <summary>
    /// 게임 한 판의 최상위 객체(Facade + Composition Root).
    ///  - Composition Root: 생성자에서 모든 서비스를 만들고 서로 연결한다(누가 누구를 쓰는지 여기서 다 보임).
    ///  - Facade: UI가 부를 명령(StartNewGame, StartRun, NextDay, RetryRun, RetryBuild)을 한 곳에 모아 제공한다.
    /// </summary>
    /// <remarks>
    /// "GameManager 싱글턴" 대신 이 구조를 쓴 이유:
    ///  - 무엇이 무엇에 의존하는지 생성자에서 한눈에 보인다.
    ///  - 유니티 없이 new GameSession(...)으로 한 판을 통째로 돌릴 수 있다(테스트, 밸런스 자동 시뮬).
    ///  - 새 게임 = 새 GameSession. static에 이전 판 찌꺼기가 남을 일이 없다.
    /// 유니티 쪽에서는 GameBootstrap이 이걸 하나 만들어서 뷰들에 나눠 준다(ViewContext.Session).
    ///
    /// 하루 흐름: BeginDay → [정비] → StartRun → [운영] → [결산] → NextDay …
    /// 이 단계의 재도전은 난수 스트림만 처음으로 돌린다(배치·돈 복원은 4단계 스냅샷에서).
    /// </remarks>
    public sealed class GameSession
    {
        // 설비 Id → 데이터. FindSpec으로 찾는다.
        private readonly Dictionary<string, FacilitySpec> _catalog = new Dictionary<string, FacilitySpec>();
        private readonly MapLayout _map;

        public GameSession(GameSessionSetup setup)
        {
            // 1) 재료 정리 (빠진 건 기본값)
            Settings = setup.Balance ?? new BalanceSettings();
            Days = setup.Days ?? throw new ArgumentException("Days(IDayProvider)가 필요합니다.");
            _map = setup.Map ?? new MapLayout();
            if (setup.Catalog != null)
                foreach (var spec in setup.Catalog) _catalog[spec.Id] = spec;

            // 2) 공유 상태: 이벤트 → 격자 → SimContext(가방)
            Events = new GameEvents();
            Grid = new GridMap(_map.Width, _map.Height);
            Context = new SimContext(Events, Grid, Settings,
                setup.Rules ?? OrderRuleRegistry.CreateDefault(),                   // 3단계
                setup.PickPolicy ?? new SequentialPickPolicy(),                     // 3단계
                new OrderJudge());                                                  // 3단계

            // 3) 서비스: 만들 때 이벤트를 구독한다(통계). 순서 = 같은 이벤트를 받는 순서. (4단계: 돈·만족도 추가)
            Stats = new DayStats(Events);                                              // 3단계
            Placement = new PlacementService(Context, setup.Factory ?? FacilityFactory.CreateDefault());

            // 4) 시뮬레이션 + 하루 시스템(입고 → 주문 순으로 Tick)
            Simulation = new Simulation(Context);
            Simulation.AddSystem(new InboundScheduler(Context));
            Simulation.AddSystem(new OrderScheduler(Context));                      // 3단계

            // 5) 단계 머신
            Flow = new GameFlow(Events);
            Flow.Register(new BuildPhase(this));
            Flow.Register(new RunPhase(this));
            Flow.Register(new ResultPhase(this));
            Flow.Register(new GameOverPhase(this));
            // 여기까지는 아무 단계도 아님(None). StartNewGame을 불러야 게임이 시작된다.
        }

        public BalanceSettings Settings { get; }
        public IDayProvider Days { get; }
        public GameEvents Events { get; }
        public GridMap Grid { get; }
        public SimContext Context { get; }
        public DayStats Stats { get; }                   // 3단계
        public PlacementService Placement { get; }
        public Simulation Simulation { get; }
        public GameFlow Flow { get; }

        /// <summary>오늘 며칠째. 게임 시작 전엔 0.</summary>
        public int CurrentDay => Context.Day?.Number ?? 0;
        /// <summary>오늘 설정. 게임 시작 전엔 null.</summary>
        public DaySettings CurrentDaySettings => Context.Day?.Settings;
        /// <summary>설비 데이터 전체. 툴바 버튼 만들 때 쓴다.</summary>
        public IEnumerable<FacilitySpec> Catalog => _catalog.Values;

        /// <summary>Id로 설비 데이터 찾기. 없으면 null.</summary>
        public FacilitySpec FindSpec(string id) => id != null && _catalog.TryGetValue(id, out var s) ? s : null;

        // ── UI가 부르는 명령들 ─────────────────────────
        // 전부 "지금 단계에서 가능한가"를 먼저 확인하고, 안 되면 false를 돌려준다(예외 대신).
        // UI는 버튼을 눌렀을 때 그냥 부르면 되고, 단계 검사를 따로 할 필요가 없다.

        /// <summary>새 게임: 맵 비우기 → 벽·고정 설비 배치 → startDay 정비 시작. (4단계: 돈·만족도 초기화 추가)</summary>
        public void StartNewGame(int startDay = 1)
        {
            Simulation.EndRun();     // 운영 중에 새 게임을 눌러도 안전하게
            Placement.ClearAll();

            foreach (var p in _map.Blocked) Grid.Block(p);
            foreach (var fixedPlacement in _map.Fixed)
            {
                var spec = FindSpec(fixedPlacement.FacilityId)
                           ?? throw new InvalidOperationException($"맵의 설비 Id '{fixedPlacement.FacilityId}'가 카탈로그에 없습니다.");
                Placement.PlaceFixed(spec, fixedPlacement.Position, fixedPlacement.Facing, fixedPlacement.Tag);
            }

            BeginDay(startDay);
        }

        /// <summary>정비 → 운영. (4단계: 운영 시작 직전 상태를 사진 찍는 줄 추가)</summary>
        public bool StartRun()
        {
            if (Flow.CurrentId != GamePhaseId.Build) return false;
            Flow.ChangeTo(GamePhaseId.Run);
            return true;
        }

        /// <summary>결산 → 다음 날 정비. 게임 오버 상태에선 안 됨(재도전만 가능).</summary>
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

        /// <summary>고정 스텝 한 번. Presentation의 SimulationRunner가 프레임마다 필요한 만큼 부른다.</summary>
        public void Tick(float dt) => Flow.Tick(dt);

        // ── 내부 ───────────────────────────────────

        // 재도전은 결산이나 게임 오버 화면에서만.
        private bool CanRetry => Flow.CurrentId == GamePhaseId.Result || Flow.CurrentId == GamePhaseId.GameOver;

        // 하루 시작(정비 진입): Day 설정 받기 → 해금 → 이벤트 → 정비 단계로. (4단계: 지원금·정비 사진 추가)
        private void BeginDay(int day)
        {
            var settings = Days.GetDay(day) ?? throw new InvalidOperationException($"Day {day} 설정이 없습니다.");
            Simulation.PrepareDay(new DayContext(day, settings, Settings.BaseSeed));
            Placement.SetUnlocked(CollectUnlocks(day));
            Events.RaiseDayStarted(day);
            Flow.ChangeTo(GamePhaseId.Build);
        }

        /// <summary>
        /// 난수 스트림을 처음 상태로 되돌린다(같은 날 재현).
        /// 같은 Day 번호·설정으로 DayContext를 새로 만들면 스트림 캐시가 비어서 수열이 처음부터 다시 나온다.
        /// </summary>
        private void ResetDayContext()
            => Simulation.PrepareDay(new DayContext(CurrentDay, CurrentDaySettings, Settings.BaseSeed));

        // 1일~오늘까지 각 Day의 UnlockFacilityIds를 합친다(해금은 누적).
        private IEnumerable<string> CollectUnlocks(int day)
        {
            var result = new HashSet<string>();
            for (int d = 1; d <= day; d++)
            {
                var s = Days.GetDay(d);
                if (s != null) result.UnionWith(s.UnlockFacilityIds);
            }
            return result;
        }

        /// <summary>결산: DayEnded 이벤트. ResultPhase.Enter가 부른다. (4단계에서 유지비 정산 추가)</summary>
        internal void SettleDay() => Events.RaiseDayEnded(CurrentDay);

    }
}
