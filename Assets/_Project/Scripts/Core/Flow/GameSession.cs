using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// GameSession을 만들 때 필요한 재료 묶음. 비워 둔(null) 항목은 기본 구현을 쓴다.
    /// 생성자 매개변수를 7개 늘어놓는 대신 이걸 쓰는 이유: 이름이 붙어 있어 읽기 쉽고, 필요한 것만 채우면 된다.
    /// 유니티에서는 GameBootstrap이 GameDatabase 에셋 값으로 채운다. 테스트는 TestWorld가 채운다.
    /// </summary>
    public sealed class GameSessionSetup
    {
        /// <summary>밸런스 숫자. null이면 코드 기본값.</summary>
        public BalanceSettings Balance;
        /// <summary>Day 진행 없이 자유롭게 배치하는 세션.</summary>
        public bool IsPlayground;
        /// <summary>Day 설정 공급자. 필수(null이면 예외).</summary>
        public IDayProvider Days;
        /// <summary>설비 데이터 목록(가격, 용량…).</summary>
        public IReadOnlyList<FacilitySpec> Catalog;
        /// <summary>맵 크기·고정 설비·벽.</summary>
        public MapLayout Map;
        /// <summary>설비 생성기. null이면 FacilityFactory.CreateDefault().</summary>
        public FacilityFactory Factory;
        /// <summary>주문 규칙표. null이면 기본 5종.</summary>
        public OrderRuleRegistry Rules;
        /// <summary>꺼내기 정책. null이면 SequentialPickPolicy.</summary>
        public IPickPolicy PickPolicy;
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
    /// 하루 흐름과 스냅샷:
    ///  BeginDay → [정비] 여기서 _buildSnapshot 찍음 → StartRun 때 _runSnapshot 찍음 → [운영] → [결산]
    ///  RetryBuild = _buildSnapshot 복원, RetryRun = _runSnapshot 복원. 둘 다 난수 스트림도 처음으로.
    /// </remarks>
    public sealed class GameSession
    {
        // 설비 Id → 데이터. FindSpec으로 찾는다.
        private readonly Dictionary<string, FacilitySpec> _catalog = new Dictionary<string, FacilitySpec>();
        private readonly MapLayout _map;

        // 재도전용 사진. 정비 시작 때 / 운영 시작 때.
        private SessionSnapshot _buildSnapshot;
        private SessionSnapshot _runSnapshot;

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
            Grid = _map.CreateGrid();
            Context = new SimContext(Events, Grid, Settings,
                setup.Rules ?? OrderRuleRegistry.CreateDefault(),
                setup.PickPolicy ?? new SequentialPickPolicy(),
                new OrderJudge());
            foreach (var p in _map.Fixed)
                if (p.OpenDay > 1 && !string.IsNullOrEmpty(p.Tag)) Context.OutboundOpenDays[p.Tag] = p.OpenDay;

            // 3) 서비스: 만들 때 이벤트를 구독한다(돈·만족도·통계). 순서 = 같은 이벤트를 받는 순서.
            Economy = new EconomyService(Events, Settings);
            Satisfaction = new SatisfactionService(Events, Settings.Satisfaction);
            Stats = new DayStats(Events);
            IsPlayground = setup.IsPlayground;
            Placement = new PlacementService(Context, setup.Factory ?? FacilityFactory.CreateDefault(IsPlayground), Economy, IsPlayground);

            // 4) 시뮬레이션 + 하루 시스템(입고 → 주문 순으로 Tick)
            Expansion = new MapExpansionService(_map, Grid, Placement, IsPlayground, FindSpec(FacilityTypeKeys.Belt), Economy);
            Simulation = new Simulation(Context);
            Expansion.Changed += Simulation.RefreshRobots;
            Simulation.AddSystem(new InboundScheduler(Context));
            Simulation.AddSystem(new OrderScheduler(Context));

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
        /// <summary>게임 이벤트 목록. 화면 쪽은 여기서 += 로 구독한다.</summary>
        public GameEvents Events { get; }
        public GridMap Grid { get; }
        public MapExpansionService Expansion { get; }
        public SimContext Context { get; }
        public EconomyService Economy { get; }
        public SatisfactionService Satisfaction { get; }
        public DayStats Stats { get; }
        public PlacementService Placement { get; }
        public bool IsPlayground { get; }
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

        /// <summary>새 게임: 맵 비우기 → 벽·고정 설비 배치 → 돈·만족도 초기화 → startDay 정비 시작.</summary>
        public void StartNewGame(int startDay = 1)
        {
            Simulation.EndRun();     // 운영 중에 새 게임을 눌러도 안전하게
            Placement.ClearAll();
            Expansion.Restore(Array.Empty<GridPos>());
            _buildSnapshot = _runSnapshot = null;

            foreach (var p in _map.Blocked) Grid.Block(p + Expansion.Start);
            foreach (var fixedPlacement in _map.Fixed)
            {
                var spec = FindSpec(fixedPlacement.FacilityId)
                           ?? throw new InvalidOperationException($"맵의 설비 Id '{fixedPlacement.FacilityId}'가 카탈로그에 없습니다.");
                Placement.PlaceFixed(spec, fixedPlacement.Position + Expansion.Start, fixedPlacement.Facing, fixedPlacement.Tag);
            }
            // 플레이그라운드는 고정 입출고구만 놓고 Day를 만들지 않는다.
            if (IsPlayground)
            {
                // Playground has no order income. Fund the entire unlockable area.
                Economy.SetMoney(Grid.Width * Grid.Height - _map.Width * _map.Height);
                Placement.SetUnlocked(_catalog.Keys);
                Flow.ChangeTo(GamePhaseId.Build);
                return;
            }
            PlaceStartingLayout();

            Economy.SetMoney(Settings.StartMoney);
            Satisfaction.SetValue(Settings.Satisfaction.Start);
            BeginDay(startDay);
        }

        // 시작 배치(MapLayout.Starting): 전부 놓은 다음 벨트끼리 연결한다(놓는 순서와 상관없이 같은 결과).
        private void PlaceStartingLayout()
        {
            var belts = new List<GridPos>();
            foreach (var p in _map.Starting)
            {
                var spec = FindSpec(p.FacilityId)
                           ?? throw new InvalidOperationException($"시작 배치의 설비 Id '{p.FacilityId}'가 카탈로그에 없습니다.");
                Dictionary<string, float> settings = null;
                if (p.Settings != null && p.Settings.Count > 0)
                {
                    settings = new Dictionary<string, float>();
                    foreach (var s in p.Settings) settings[s.Key] = s.Value;
                }
                var cell = p.Position + Expansion.Start;
                if (Placement.PlaceStarting(spec, cell, p.Facing, settings) is BeltFacility) belts.Add(cell);
            }
            Placement.LinkStartingBelts(belts);
        }

        /// <summary>정비 → 운영. 운영 시작 직전 상태를 사진 찍어 둔다(RetryRun용).</summary>
        public bool StartRun()
        {
            if (IsPlayground || Flow.CurrentId != GamePhaseId.Build) return false;
            _runSnapshot = SessionSnapshot.Capture(this);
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

        /// <summary>그날 운영 다시 (배치 그대로). 같은 Day라 같은 물건·주문이 재현된다.</summary>
        public bool RetryRun()
        {
            if (_runSnapshot == null || !CanRetry) return false;
            _runSnapshot.Restore(this);
            ResetDayContext();
            Flow.ChangeTo(GamePhaseId.Run);
            return true;
        }

        /// <summary>그날 정비부터 다시. 그날 지은 것·쓴 돈이 전부 정비 시작 때로 돌아간다.</summary>
        public bool RetryBuild()
        {
            if (_buildSnapshot == null || !CanRetry) return false;
            _buildSnapshot.Restore(this);
            ResetDayContext();
            Flow.ChangeTo(GamePhaseId.Build);
            return true;
        }

        /// <summary>고정 스텝 한 번. Presentation의 SimulationRunner가 프레임마다 필요한 만큼 부른다.</summary>
        public void Tick(float dt) => Flow.Tick(dt);

        // ── 내부 ───────────────────────────────────

        // 재도전은 결산이나 게임 오버 화면에서만.
        private bool CanRetry => Flow.CurrentId == GamePhaseId.Result || Flow.CurrentId == GamePhaseId.GameOver;

        // 하루 시작(정비 진입): Day 설정 받기 → 지원금 → 해금 → 정비 사진 → 이벤트 → 정비 단계로.
        private void BeginDay(int day)
        {
            var settings = Days.GetDay(day) ?? throw new InvalidOperationException($"Day {day} 설정이 없습니다.");
            Simulation.PrepareDay(new DayContext(day, settings, Settings.BaseSeed));

            if (settings.Subsidy > 0) Economy.Earn(settings.Subsidy, "지원금");
            Placement.SetUnlocked(CollectUnlocks(day));

            // 지원금을 받은 "뒤"에 찍는다 → 정비부터 다시 해도 지원금을 두 번 받지 않음.
            _buildSnapshot = SessionSnapshot.Capture(this);
            _runSnapshot = null;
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

        /// <summary>결산: 유지비 정산 + DayEnded. ResultPhase.Enter가 부른다.</summary>
        internal void SettleDay()
        {
            Economy.ChargeDailyUpkeep(Grid.Facilities);
            Events.RaiseDayEnded(CurrentDay);
        }
    }
}
