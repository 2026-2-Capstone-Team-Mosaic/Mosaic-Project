using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 시드 고정 난수. "같은 날은 같은 물건·주문이 재현"되게 하려고 UnityEngine.Random 대신 쓴다.
    /// 용도별로 스트림을 나눠서(입고용, 주문용…) 한쪽 난수 사용량이 바뀌어도 다른 쪽 결과가 밀리지 않게 한다.
    /// </summary>
    public sealed class SeededRandom
    {
        private readonly Random _random;

        public SeededRandom(int seed)
        {
            _random = new Random(seed);
        }

        /// <summary>
        /// (기본 시드, Day, 스트림 이름)으로 시드를 만든다.
        /// string.GetHashCode()는 .NET에서 실행마다 달라질 수 있어서 직접 해시한다.
        /// </summary>
        public static SeededRandom ForStream(int baseSeed, int day, string stream)
        {
            unchecked
            {
                int h = baseSeed;
                h = h * 31 + day;
                foreach (char c in stream) h = h * 31 + c;
                return new SeededRandom(h);
            }
        }

        public float Value() => (float)_random.NextDouble();
        public float Range(float min, float max) => min + (max - min) * Value();
        public int Range(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
        public T Pick<T>(IReadOnlyList<T> list) => list[_random.Next(list.Count)];

        /// <summary>가중치 목록에서 인덱스를 하나 뽑는다. 합이 0이면 0을 돌려준다.</summary>
        public int PickWeighted(IReadOnlyList<float> weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++) total += Math.Max(0f, weights[i]);
            if (total <= 0f) return 0;

            float roll = Value() * total;
            for (int i = 0; i < weights.Count; i++)
            {
                roll -= Math.Max(0f, weights[i]);
                if (roll < 0f) return i;
            }
            return weights.Count - 1;
        }
    }
}
