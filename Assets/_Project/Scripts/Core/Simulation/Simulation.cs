// ───────────────────────────────────────────────────────────────
// [1단계 버전] 시계와 시스템(ISimSystem)만 돌린다. 격자 위 설비는 아직 없다.
//  2단계: 설비 Tick, 하루 끝 반송 추가(완성본)
// ───────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 하루 운영의 시계태엽. 고정 스텝(Step)으로만 시간이 흐른다.
    /// 프레임 시간(Time.deltaTime)을 직접 쓰지 않는 이유: 배속·프레임 드랍과 상관없이 결과가 같아야
    /// "그날 다시하기"와 밸런스 시뮬레이션이 의미가 있어서.
    /// </summary>
    public sealed class Simulation
    {
        private readonly SimContext _ctx;
        private readonly List<ISimSystem> _systems = new List<ISimSystem>();

        public Simulation(SimContext ctx)
        {
            _ctx = ctx;
        }

        public SimContext Context => _ctx;
        public bool IsRunning { get; private set; }
        public float Now => _ctx.Clock.Now;
        public float DayDuration => _ctx.Day?.Settings.DurationSeconds ?? 0f;
        public bool IsDayFinished => IsRunning && Now >= DayDuration;

        public void AddSystem(ISimSystem system) => _systems.Add(system);

        /// <summary>정비 단계 진입 시: 오늘이 며칠인지만 정한다(시간은 아직 안 흐름).</summary>
        public void PrepareDay(DayContext day)
        {
            _ctx.Day = day;
            _ctx.Clock.Reset();
        }

        public void StartRun()
        {
            _ctx.Clock.Reset();
            foreach (var s in _systems) s.OnDayStart(_ctx.Day);
            IsRunning = true;
            _ctx.Events.RaiseRunStarted(_ctx.Day.Number);
        }

        public void Step(float dt)
        {
            if (!IsRunning) return;
            _ctx.Clock.Advance(dt);
            float now = _ctx.Clock.Now;
            foreach (var s in _systems) s.Tick(now, dt);
        }

        public void EndRun()
        {
            if (!IsRunning) return;
            IsRunning = false;
            foreach (var s in _systems) s.OnDayEnd();
        }
    }
}
