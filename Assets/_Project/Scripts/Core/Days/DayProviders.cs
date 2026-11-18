using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// "N일차 설정을 달라"는 인터페이스. 스크립트된 Day(1~6)와 무작위 Day(7+)를 같은 방식으로 다룬다.
    /// 나중에 "난이도 조절 AI"가 Day를 만들게 된다면 이걸 구현하는 클래스를 하나 더 만들면 된다.
    /// </summary>
    public interface IDayProvider
    {
        DaySettings GetDay(int day);
    }

    /// <summary>기획자가 만든 Day 목록. 목록에 없는 날은 fallback에 맡긴다.</summary>
    public sealed class ScriptedDayProvider : IDayProvider
    {
        private readonly Dictionary<int, DaySettings> _days = new Dictionary<int, DaySettings>();
        private readonly IDayProvider _fallback;

        public ScriptedDayProvider(IEnumerable<DaySettings> days, IDayProvider fallback = null)
        {
            foreach (var d in days) _days[d.Day] = d;
            _fallback = fallback;
        }

        public DaySettings GetDay(int day)
        {
            if (_days.TryGetValue(day, out var settings)) return settings;
            if (_fallback != null) return _fallback.GetDay(day);
            return null;
        }
    }

    /// <summary>
    /// Day 7+ : 템플릿을 복사한 뒤 주문 종류 비율만 날마다 무작위로 바꾼다.
    /// 시드는 (기본 시드, Day)로 정해지므로 같은 날은 항상 같은 구성.
    /// </summary>
    public sealed class RandomDayProvider : IDayProvider
    {
        private static readonly OrderKind[] Kinds =
            { OrderKind.Any, OrderKind.Fifo, OrderKind.Expiry, OrderKind.Shape, OrderKind.Lifo };

        private readonly DaySettings _template;
        private readonly int _baseSeed;

        public RandomDayProvider(DaySettings template, int baseSeed)
        {
            _template = template;
            _baseSeed = baseSeed;
        }

        public DaySettings GetDay(int day)
        {
            var rng = SeededRandom.ForStream(_baseSeed, day, "day-mix");
            var settings = _template.Clone();
            settings.Day = day;
            settings.Subsidy = 0;
            settings.UnlockFacilityIds.Clear();

            foreach (var plan in settings.Orders)
            {
                plan.Mix.Clear();
                foreach (var kind in Kinds)
                    plan.Mix.Add(new OrderWeight { Kind = kind, Weight = rng.Range(0f, 1f) });
            }
            return settings;
        }
    }
}
