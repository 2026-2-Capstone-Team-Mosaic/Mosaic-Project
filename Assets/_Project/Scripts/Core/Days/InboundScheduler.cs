using System.Collections.Generic;
using System.Linq;

namespace Mosaic.Core
{
    /// <summary>
    /// 그날 들어올 물건 일정을 하루 시작 때 "미리 전부" 정해 두고(타임라인), 시간이 되면 입고구에 넣는다.
    /// </summary>
    /// <remarks>
    /// 미리 정하는 이유: 플레이어 배치가 달라도 같은 Day면 같은 물건이 같은 시각에 들어온다(재현성).
    ///  매 스텝 "지금 물건 나올까?" 하고 난수를 굴리면, 스텝 수나 배치에 따라 난수 소비가 달라져 결과가 바뀐다.
    /// 난수는 DayContext.Stream("inbound") 전용 스트림을 쓴다 → 주문 쪽 난수와 서로 안 섞임.
    ///
    /// 동작: OnDayStart에서 (시각, 종류, 모양, 유통기한) 목록을 만들고 시각순 정렬
    ///       → Tick마다 커서를 앞으로 옮기며 시각이 된 것들을 입고구에 Deliver.
    /// </remarks>
    public sealed class InboundScheduler : ISimSystem
    {
        // 타임라인 한 줄 = 물건 하나의 입고 예정.
        private struct Entry
        {
            public float Time;        // 입고 시각(초)
            public ItemType Type;
            public ItemShape Shape;
            public float Lifetime;    // 유통기한(초)
        }

        private readonly SimContext _ctx;

        // 오늘 입고 예정 전부. 시각순 정렬됨.
        private readonly List<Entry> _timeline = new List<Entry>();

        /// <summary>
        /// 입고구 목록. 운영 중엔 설치·철거가 없으니 하루 시작에 한 번만 모은다.
        /// (예전엔 물건 하나마다 맵 전체를 훑어서, 설비 1만 개 규모에서 가장 큰 병목이었음)
        /// </summary>
        private readonly List<InboundFacility> _inbounds = new List<InboundFacility>();

        // 다음에 처리할 타임라인 위치. 앞의 것은 이미 처리됨.
        private int _cursor;

        // 입고구가 여러 개일 때 번갈아 넣기 위한 카운터.
        private int _roundRobin;

        public InboundScheduler(SimContext ctx)
        {
            _ctx = ctx;
        }

        /// <summary>오늘 아직 안 들어온 물건 수. 지금은 쓰는 곳 없음(디버그·UI 확장용).</summary>
        public int Remaining => _timeline.Count - _cursor;

        public void OnDayStart(DayContext day)
        {
            _timeline.Clear();
            _cursor = 0;
            _roundRobin = 0;
            _inbounds.Clear();
            _inbounds.AddRange(_ctx.Grid.OfType<InboundFacility>());

            var s = day.Settings;
            var rng = day.Stream("inbound");
            foreach (var plan in s.Inbound)
            {
                for (int i = 0; i < plan.Count; i++)
                {
                    // 주의: 아래 난수 뽑는 "순서와 횟수"를 바꾸면 같은 시드라도 모든 날의 물건이 달라진다.
                    // 모양은 ShowShapes와 상관없이 항상 뽑는다(DaySettings.ShowShapes 설명 참고).
                    _timeline.Add(new Entry
                    {
                        Time = ScheduleTiming.Sample(rng, plan.Distribution, plan.StartFraction, plan.EndFraction,
                            plan.SinePhase, plan.SineAmplitude, s.DurationSeconds),
                        Type = plan.Type,
                        Shape = s.Shapes.Count > 0 ? rng.Pick(s.Shapes) : ItemShape.None,
                        Lifetime = PickLifetime(rng, s, plan.Type),
                    });
                }
            }
            // 시각순 정렬. 같은 시각이면 원래 순서 유지(LINQ OrderBy는 안정 정렬, List.Sort는 아님 → 그래서 OrderBy).
            var sorted = _timeline.OrderBy(e => e.Time).ToList();
            _timeline.Clear();
            _timeline.AddRange(sorted);
        }

        /// <summary>
        /// 유통기한 뽑기. 물건 목록에 유통기한이 있는 물건(우유 등)은 그 목록에서,
        /// 아니면 그날 설정(Lifetimes)에서 뽑는다. 둘 다 없으면 사실상 안 상함.
        /// </summary>
        private float PickLifetime(SeededRandom rng, DaySettings s, ItemType type)
        {
            var spec = _ctx.Settings.Items?.Find(type);
            if (spec != null && spec.IsPerishable) return rng.Pick(spec.Lifetimes);
            return s.Lifetimes.Count > 0 ? rng.Pick(s.Lifetimes) : 9999f;
        }

        public void Tick(float now, float dt)
        {
            // 한 스텝에 여러 개가 시각이 될 수 있어서 while.
            while (_cursor < _timeline.Count && _timeline[_cursor].Time <= now)
            {
                var e = _timeline[_cursor++];
                var inbound = PickInbound();
                if (inbound == null) continue;   // 입고구가 없는 맵(테스트 등)이면 그냥 버림
                // 입고 시각(BornAt)은 예정 시각이 아니라 실제 지금 시각(now). 스텝 단위로 약간 늦을 수 있음.
                inbound.Deliver(_ctx.Items.Create(e.Type, e.Shape, e.Lifetime, now,
                    _ctx.Settings.Items?.Find(e.Type)?.DisplayName));
            }
        }

        public void OnDayEnd() { }

        /// <summary>입고구가 여러 개면 번갈아 넣는다. TODO: 입고구별로 종류를 정하는 기획이면 Tag로 구분.</summary>
        private InboundFacility PickInbound()
        {
            if (_inbounds.Count == 0) return null;
            return _inbounds[_roundRobin++ % _inbounds.Count];
        }
    }
}
