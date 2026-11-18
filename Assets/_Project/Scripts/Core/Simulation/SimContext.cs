// ───────────────────────────────────────────────────────────────
// [1단계 버전] 버스·설정·시계·오늘 정보만 있다.
//  2단계: 격자(Grid)·물건 공장(Items) 추가 / 3단계: 주문 규칙·꺼내기 정책·심판 추가(완성본)
// ───────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>시뮬레이션 시간(하루 시작 기준 초). 운영 단계에서만 흐른다.</summary>
    public sealed class SimClock
    {
        public float Now { get; private set; }
        internal void Advance(float dt) => Now += dt;
        internal void Reset() => Now = 0f;
    }

    /// <summary>하루 단위 정보 + 용도별 난수 스트림.</summary>
    public sealed class DayContext
    {
        private readonly Dictionary<string, SeededRandom> _streams = new Dictionary<string, SeededRandom>();
        private readonly int _baseSeed;

        public DayContext(int number, DaySettings settings, int baseSeed)
        {
            Number = number;
            Settings = settings;
            _baseSeed = baseSeed;
        }

        public int Number { get; }
        public DaySettings Settings { get; }

        /// <summary>이름별 난수. 같은 (시드, Day, 이름)이면 항상 같은 수열.</summary>
        public SeededRandom Stream(string name)
        {
            if (!_streams.TryGetValue(name, out var rng))
            {
                rng = SeededRandom.ForStream(_baseSeed, Number, name);
                _streams[name] = rng;
            }
            return rng;
        }
    }

    /// <summary>
    /// 설비·시스템이 공통으로 필요로 하는 것들의 묶음.
    /// 싱글턴(XxxManager.Instance) 대신 이걸 넘겨주는 이유:
    /// 의존성이 눈에 보이고, 테스트에서 가짜 정책·설정을 끼워 넣기 쉽다.
    /// </summary>
    public sealed class SimContext
    {
        public SimContext(GameEvents events, BalanceSettings settings)
        {
            Events = events;
            Settings = settings;
        }

        public GameEvents Events { get; }
        public BalanceSettings Settings { get; }
        public SimClock Clock { get; } = new SimClock();
        public DayContext Day { get; internal set; }

        public float Now => Clock.Now;
    }
}
