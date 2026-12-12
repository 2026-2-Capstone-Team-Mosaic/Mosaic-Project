using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 입고·주문 일정표의 "몇 초에 나올까"를 뽑는다. InboundScheduler와 OrderScheduler가 같이 쓴다.
    /// </summary>
    /// <remarks>
    /// 사인파는 기각 샘플링(rejection sampling)으로 뽑는다:
    ///  1) 구간 [Start, End] 안에서 시각 t를 고르게 하나 뽑는다.
    ///  2) 그 시각의 밀도 ÷ 최대 밀도 확률로 채택한다(난수 하나 더 굴려서 비교).
    ///  3) 떨어지면 1)부터 다시.
    /// 밀도가 높은 시각일수록 자주 채택되니 결과가 밀도 모양을 따라간다.
    ///
    /// 재현성: 다시 뽑는 횟수도 SeededRandom이 정하므로 같은 시드면 항상 같은 결과다.
    /// 균등(Uniform)은 예전과 똑같이 난수 한 번만 쓴다 → 균등으로 둔 데이터는 결과가 안 바뀐다.
    /// </remarks>
    public static class ScheduleTiming
    {
        /// <summary>
        /// 이 횟수 안에 채택이 안 되면 마지막 후보를 그대로 쓴다(무한 루프 방지).
        /// 진폭 1이면 평균 2번 안에 채택되므로 정상 데이터에선 닿지 않는다.
        /// 구간 전체가 밀도 0인 이상한 데이터(예: 진폭 1에 구간이 밀도 0인 한 점)일 때만 쓰인다.
        /// </summary>
        private const int MaxAttempts = 1000;

        /// <summary>시각(초)을 하나 뽑는다.</summary>
        /// <param name="startFraction">구간 시작(하루 길이 대비 비율).</param>
        /// <param name="endFraction">구간 끝(하루 길이 대비 비율).</param>
        /// <param name="phase">사인파 위상(하루 길이 대비 비율). Sine일 때만 씀.</param>
        /// <param name="amplitude">사인파 진폭. Sine일 때만 씀.</param>
        /// <param name="durationSeconds">하루 길이(초). 사인파 주기이기도 하다.</param>
        public static float Sample(SeededRandom rng, ScheduleDistribution distribution,
            float startFraction, float endFraction, float phase, float amplitude, float durationSeconds)
        {
            if (distribution == ScheduleDistribution.Uniform)
                return rng.Range(startFraction, endFraction) * durationSeconds;

            float a = Math.Abs(amplitude);
            float maxDensity = 1f + a;
            float fraction = startFraction;
            for (int i = 0; i < MaxAttempts; i++)
            {
                fraction = rng.Range(startFraction, endFraction);
                if (rng.Value() * maxDensity < SineDensity(fraction, phase, amplitude)) break;
            }
            return fraction * durationSeconds;
        }

        /// <summary>
        /// 사인파 밀도. fraction = 하루 중 위치(0~1). 진폭이 1보다 크면 음수가 나올 수 있어 0으로 자른다.
        /// </summary>
        public static float SineDensity(float fraction, float phase, float amplitude)
            => Math.Max(0f, 1f + amplitude * (float)Math.Sin(2.0 * Math.PI * (fraction - phase)));
    }
}
