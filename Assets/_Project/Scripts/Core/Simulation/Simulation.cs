using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 하루 운영의 시계태엽. Step(dt)이 한 번 불릴 때마다 게임 시간이 dt만큼 흐르고,
    /// 시스템(입고·주문)과 설비(벨트·창고·출고구)가 순서대로 한 번씩 움직인다.
    /// </summary>
    /// <remarks>
    /// 프레임 시간(Time.deltaTime)을 직접 안 쓰는 이유:
    ///  프레임 시간은 컴퓨터마다, 매 프레임마다 다르다(0.016초, 0.033초…). 그대로 쓰면 같은 배치인데
    ///  느린 컴퓨터에서 결과가 달라지고, "그날 다시하기"가 다른 결과를 낸다.
    ///  그래서 항상 같은 dt(BalanceSettings.TickSeconds, 0.05초)로만 Step을 부른다.
    ///  프레임 시간을 고정 스텝 몇 번으로 바꾸는 건 Presentation의 SimulationRunner가 한다(배속도 거기서).
    ///
    /// 하루 흐름:
    ///  PrepareDay(정비 진입) → [정비: 시간 멈춤] → StartRun → Step × N → EndRun
    ///  각각 누가 부르나: PrepareDay = GameSession, 나머지 = RunPhase.
    /// </remarks>
    public sealed class Simulation
    {
        private readonly SimContext _ctx;

        // 등록된 시스템들. 등록 순서 = Tick 순서(입고 → 주문).
        private readonly List<ISimSystem> _systems = new List<ISimSystem>();

        // 하루 끝에 설비들이 내놓는 남은 물건을 모으는 통. 매번 new 안 하게 재사용한다.
        private readonly List<Item> _leftovers = new List<Item>();

        private readonly List<TransportRobot> _robots = new List<TransportRobot>();
        private readonly RobotDispatcher _dispatcher;
        private readonly HashSet<GridPos> _parking = new HashSet<GridPos>();
        public IReadOnlyList<TransportRobot> Robots => _robots;

        public Simulation(SimContext ctx)
        {
            _ctx = ctx;
            _dispatcher = new RobotDispatcher(ctx, new FifoDispatchPolicy());
            ctx.Events.FacilityPlaced += _ => RefreshRobots();
            ctx.Events.FacilityRemoved += (_, _) => RefreshRobots();
            ctx.Events.FacilityChanged += f =>
            {
                if (f.Spec.FootprintWidth != f.Spec.FootprintDepth) RefreshRobots();
            };
        }

        /// <summary>정비 중 설비가 바뀌면 로봇 수를 맞추고 다시 세운다(운영 중엔 설치/철거가 없음).</summary>
        internal void RefreshRobots()
        {
            if (IsRunning) return;
            ParkRobots();
        }

        private void ParkRobots()
        {
            int count = System.Math.Max(1, _ctx.Settings.Robot.Count);
            while (_robots.Count < count)
                _robots.Add(new TransportRobot(_ctx, _dispatcher, _robots));
            if (_robots.Count > count) _robots.RemoveRange(count, _robots.Count - count);

            _parking.Clear();
            for (int i = 0; i < _robots.Count; i++) _robots[i].Park(i, _parking);
        }

        public SimContext Context => _ctx;

        /// <summary>운영 중인가. StartRun ~ EndRun 사이에만 true.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>오늘 운영 시작 후 지난 초.</summary>
        public float Now => _ctx.Clock.Now;

        /// <summary>오늘 운영 길이(초). Day 정보가 아직 없으면 0.</summary>
        public float DayDuration => _ctx.Day?.Settings.DurationSeconds ?? 0f;

        /// <summary>오늘 운영 시간이 다 됐나. RunPhase가 매 틱 확인해서 결과 단계로 넘긴다.</summary>
        public bool IsDayFinished => IsRunning && Now >= DayDuration;

        /// <summary>시스템 등록. GameSession 생성자에서만 부른다.</summary>
        public void AddSystem(ISimSystem system) => _systems.Add(system);

        /// <summary>
        /// 정비 단계 진입 시(그리고 재도전 시): 오늘 정보를 꽂고 시계를 0으로.
        /// 시간은 아직 안 흐른다. 정비 화면에서도 "오늘이 며칠째"는 알아야 해서 운영 전에 미리 꽂는다.
        /// </summary>
        public void PrepareDay(DayContext day)
        {
            _ctx.Day = day;
            _ctx.Clock.Reset();
            RefreshRobots();   // 오늘 열리는 출고구가 바뀔 수 있어서 다시 세운다(닫힌 출고구 옆엔 안 섬)
        }

        /// <summary>운영 시작: 시계·물건 번호 초기화 → 설비·시스템에 "하루 시작" 알림 → 이벤트 발행.</summary>
        public void StartRun()
        {
            _ctx.Clock.Reset();
            _ctx.Items.ResetDay();
            foreach (var f in _ctx.Grid.Facilities) f.OnDayStart();   // 설비 내부 상태 초기화(분배기 순번 등)
            foreach (var s in _systems) s.OnDayStart(_ctx.Day);       // 오늘 입고·주문 일정표 만들기
            ParkRobots();
            IsRunning = true;
            _ctx.Events.RaiseRunStarted(_ctx.Day.Number);
        }

        /// <summary>
        /// 고정 스텝 한 번. 순서: 시간 전진 → 시스템 Tick(입고·주문 생성) → 설비 Tick(물건 이동·처리).
        /// </summary>
        /// <remarks>
        /// 설비는 Grid.Facilities에 "설치된 순서"대로 돈다. 그래서 같은 배치라도 설치 순서가 다르면
        /// 벨트 위 물건 타이밍이 약간 달라진다(알려진 문제, 밸런스 맞추기 전에 고칠 예정).
        /// foreach 대신 for를 쓴 이유: 매 스텝 수천 번 도는 곳이라 열거자 생성 비용까지 아낀다.
        /// </remarks>
        public void Step(float dt)
        {
            if (!IsRunning) return;
            _ctx.Clock.Advance(dt);
            float now = _ctx.Clock.Now;

            foreach (var s in _systems) s.Tick(now, dt);
            var facilities = _ctx.Grid.Facilities; // 운영 중엔 설치/철거가 없으므로 목록이 바뀌지 않는다
            for (int i = 0; i < facilities.Count; i++) facilities[i].Tick(dt);
            _parking.Clear();
            foreach (var robot in _robots)
                if (robot.State != RobotState.Offline) _parking.Add(robot.Position);
            for (int i = 0; i < _robots.Count; i++) _robots[i].RefreshRoute(i, _parking);
            _dispatcher.Dispatch(_robots);
            for (int i = 0; i < _robots.Count; i++) _robots[i].Tick(dt);
        }

        /// <summary>하루 마감: 설비에 남은 물건을 전부 회수(반송)하고 시스템 정리.</summary>
        public void EndRun()
        {
            if (!IsRunning) return;   // 두 번 불려도 안전하게(StartNewGame에서도 부름)
            IsRunning = false;

            _leftovers.Clear();
            foreach (var robot in _robots)
                if (robot.Cargo != null) _leftovers.Add(robot.Cargo);
            ParkRobots();
            foreach (var f in _ctx.Grid.Facilities) f.OnDayEnd(_leftovers);   // 각 설비가 남은 물건을 통에 넣음
            foreach (var s in _systems) s.OnDayEnd();
            if (_leftovers.Count > 0) _ctx.Events.RaiseItemsReturned(_leftovers.Count);
        }
    }
}
