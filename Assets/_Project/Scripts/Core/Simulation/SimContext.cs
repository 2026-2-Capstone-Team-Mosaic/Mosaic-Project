using System.Collections.Generic;

namespace Mosaic.Core
{
    // ═══════════════════════════════════════════════════════════════
    //  이 파일에 든 것 (세 클래스 모두 "시뮬레이션이 돌 때 공유하는 상태")
    //
    //   SimClock    : 지금 몇 초인가        (운영 중에만 흐르는 게임 속 시간)
    //   DayContext  : 오늘은 며칠째인가     (오늘 설정 + 오늘 쓸 난수)
    //   SimContext  : 위 둘 + 설정·이벤트…  (설비·시스템에 통째로 넘기는 가방)
    //
    //  관계:  SimContext ─┬─ Clock (SimClock)   ← 게임 내내 같은 객체, 매일 0으로 리셋
    //                     └─ Day   (DayContext) ← 매일(그리고 재도전할 때마다) 새 객체로 교체
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 시뮬레이션 시계. 값은 "오늘 운영이 시작된 뒤 몇 초 지났나".
    /// 운영(Run) 단계에서만 흐르고, 정비(Build)·결과(Result) 단계에서는 멈춰 있다.
    /// </summary>
    /// <remarks>
    /// 왜 Unity의 Time.time을 안 쓰나:
    ///  - Time.time은 일시정지·배속·정비 단계와 상관없이 계속 흐른다.
    ///  - 우리 게임 시간은 Simulation.Step(dt)이 불릴 때만 dt만큼 늘어야 한다.
    ///    그래야 배속 4배여도 같은 결과가 나오고, 테스트에서 Unity 없이 시간을 돌릴 수 있다.
    /// Advance/Reset이 internal인 이유:
    ///  - 시간을 움직이는 건 Simulation만 해야 한다. 설비나 View가 실수로 시간을 바꾸면
    ///    재현성이 깨지니까, 같은 어셈블리(Core) 밖에서는 읽기(Now)만 되게 막았다.
    /// </remarks>
    public sealed class SimClock
    {
        /// <summary>오늘 운영 시작 후 지난 시간(초). 물건 유통기한, 주문 마감 계산에 쓴다.</summary>
        public float Now { get; private set; }

        /// <summary>고정 스텝 한 번만큼 시간을 민다. Simulation.Step()에서만 호출.</summary>
        internal void Advance(float dt) => Now += dt;

        /// <summary>0초로 되돌린다. 하루 준비(PrepareDay)와 운영 시작(StartRun) 때 호출.</summary>
        internal void Reset() => Now = 0f;
    }

    /// <summary>
    /// "오늘"에 대한 정보: 며칠째인지, 오늘 설정(DaySettings), 오늘 쓸 난수 스트림.
    /// 하루가 바뀌면 GameSession이 새 DayContext를 만들어 SimContext.Day에 꽂는다.
    /// </summary>
    /// <remarks>
    /// 재도전(F5/F6)할 때도 새 DayContext를 만든다 → 난수 스트림이 처음부터 다시 시작
    /// → 같은 물건이 같은 순서로 들어오고 같은 주문이 나온다. 이게 "결정적 재도전"의 핵심.
    /// </remarks>
    public sealed class DayContext
    {
        // 이름 → 난수. 처음 요청될 때 만들어서 캐시해 둔다(같은 날 안에서는 같은 객체를 돌려줘야
        // 수열이 이어진다. 매번 새로 만들면 매번 첫 번째 수만 나온다).
        private readonly Dictionary<string, SeededRandom> _streams = new Dictionary<string, SeededRandom>();

        // 게임 전체 기본 시드(BalanceSettings.BaseSeed). Day 번호, 스트림 이름과 섞어서 각 스트림 시드를 만든다.
        private readonly int _baseSeed;

        /// <param name="number">며칠째인지 (1부터).</param>
        /// <param name="settings">오늘의 설정. IDayProvider가 만들어 준다.</param>
        /// <param name="baseSeed">게임 전체 기본 시드.</param>
        public DayContext(int number, DaySettings settings, int baseSeed)
        {
            Number = number;
            Settings = settings;
            _baseSeed = baseSeed;
        }

        /// <summary>며칠째인지. 설비 환불 계산(오늘 지은 건가?), 이벤트 발행 등에 쓴다.</summary>
        public int Number { get; }

        /// <summary>오늘 운영 시간, 입고 목록, 주문 설정 등. 읽기 전용으로 취급할 것.</summary>
        public DaySettings Settings { get; }

        /// <summary>
        /// 용도별 난수를 꺼낸다. 같은 (기본 시드, Day, 이름)이면 항상 같은 수열.
        /// 지금 쓰는 이름: "inbound"(InboundScheduler), "orders"(OrderScheduler).
        /// </summary>
        /// <remarks>
        /// 왜 하나로 안 쓰고 이름별로 나누나:
        ///  난수 하나를 같이 쓰면, 예를 들어 주문 쪽에서 난수를 한 번 더 뽑도록 고치는 순간
        ///  입고 물건 순서까지 전부 밀려 버린다. 스트림을 나누면 서로 영향을 안 준다.
        /// 새 용도가 생기면(예: 랜덤 이벤트) 그냥 Stream("events")처럼 새 이름을 쓰면 된다.
        /// </remarks>
        public SeededRandom Stream(string name)
        {
            // 이미 만든 적 있으면 그대로(수열이 이어짐), 없으면 새로 만들어 캐시
            if (!_streams.TryGetValue(name, out var rng))
            {
                rng = SeededRandom.ForStream(_baseSeed, Number, name);
                _streams[name] = rng;
            }
            return rng;
        }
    }

    /// <summary>
    /// 설비·시스템이 공통으로 필요로 하는 것들을 한데 묶은 "가방".
    /// GameSession이 하나 만들어서, 설비(Facility)와 시스템(ISimSystem) 생성자에 넘겨준다.
    /// </summary>
    /// <remarks>
    /// 왜 싱글턴(XxxManager.Instance) 대신 이걸 넘기나:
    ///  - 의존성이 보인다: 생성자에 ctx를 받는 클래스 = 공유 상태를 쓰는 클래스. 어디서 뭘 쓰는지
    ///    Find All References로 바로 추적된다. 싱글턴은 아무 데서나 몰래 꺼내 쓸 수 있어서 추적이 어렵다.
    ///  - 테스트가 쉽다: 테스트에서 가짜 설정·가짜 정책을 넣은 SimContext를 만들어 넘기면 끝.
    ///  - 재시작이 깔끔하다: 새 게임 = 새 GameSession = 새 SimContext. 싱글턴처럼 static 값이
    ///    이전 판 상태를 들고 남아 있을 일이 없다.
    ///
    /// 규칙:
    ///  - 여기에 "아무거나" 넣지 말 것. 설비·시스템 "여럿이" 쓰는 것만 넣는다.
    ///    한 클래스만 쓰는 건 그 클래스 생성자로 직접 받는 게 낫다.
    ///  - 읽기 전용 프로퍼티({ get; })로 둔다. 바꿀 수 있는 건 Day 하나뿐이고 그것도 internal.
    /// </remarks>
    public sealed class SimContext
    {
        /// <summary>GameSession.cs 생성자에서 한 번만 호출된다.</summary>
        public SimContext(GameEvents events, GridMap grid, BalanceSettings settings, OrderRuleRegistry rules,
                          IPickPolicy pickPolicy, OrderJudge judge)
        {
            Events = events;
            Grid = grid;
            Settings = settings;
            Rules = rules;
            PickPolicy = pickPolicy;
            Judge = judge;
        }

        // ── 생성자로 받는 것 (밖에서 만들어 꽂아 줌) ───────────────────────

        /// <summary>게임 이벤트(돈 변화, 주문 완료 등) 발행·구독 창구. 설비가 Raise, 서비스·View가 구독.</summary>
        public GameEvents Events { get; }

        /// <summary>격자 지도. 설비가 "내 앞 칸에 뭐가 있나" 찾을 때(Neighbor) 쓴다.</summary>
        public GridMap Grid { get; }

        /// <summary>밸런스 숫자(돈, 페널티, 꺼내기 시간…). 인스펙터 값이 BalanceConfig를 거쳐 여기로 들어온다.</summary>
        public BalanceSettings Settings { get; }

        /// <summary>주문 종류(Any/FIFO/Expiry/Shape/LIFO) → 규칙 객체 표. 출고구가 주문 검사할 때 쓴다.</summary>
        public OrderRuleRegistry Rules { get; }

        /// <summary>창고에서 물건을 "어떤 순서로, 몇 초 걸려" 꺼낼지 정하는 정책. 교체 가능하게 인터페이스로 받는다.</summary>
        public IPickPolicy PickPolicy { get; }

        /// <summary>꺼낸 물건이 주문 규칙을 어겼는지 판정하는 심판.</summary>
        public OrderJudge Judge { get; }

        // ── 여기서 직접 만드는 것 (게임 내내 하나) ─────────────────────────

        /// <summary>게임 속 시계. 시간을 움직이는 건 Simulation만.</summary>
        public SimClock Clock { get; } = new SimClock();

        /// <summary>물건 생성기. 물건 번호(Id, 종류별 일련번호)를 매기는 규칙을 한 곳에 모아 둠. 매일 번호 리셋.</summary>
        public ItemFactory Items { get; } = new ItemFactory();

        // ── 매일 바뀌는 것 ─────────────────────────────────────────────

        /// <summary>
        /// 오늘 정보. 게임 시작 전엔 null이라서 읽는 쪽은 <c>Day?.Number ?? 0</c>처럼 null 체크를 한다.
        /// set이 internal인 이유: Simulation.PrepareDay()에서만 바꾸게 하려고.
        /// </summary>
        public DayContext Day { get; internal set; }

        /// <summary>
        /// 출고구 이름 → 열리는 Day (MapLayout.Fixed의 OpenDay가 2 이상인 것만).
        /// 설비가 아니라 여기 두는 이유: 재도전·세션 복원이 출고구를 새로 만들어도 이름으로 다시 찾을 수 있게.
        /// </summary>
        internal Dictionary<string, int> OutboundOpenDays { get; } = new Dictionary<string, int>();

        /// <summary>현재 시뮬레이션 시간. <c>Clock.Now</c>를 매번 쓰기 귀찮아서 만든 지름길.</summary>
        public float Now => Clock.Now;
    }
}
