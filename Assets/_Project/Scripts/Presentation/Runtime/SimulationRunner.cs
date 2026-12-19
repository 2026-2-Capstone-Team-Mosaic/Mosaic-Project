using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 유니티 프레임 시간 → 시뮬레이션 고정 스텝 변환기. 배속·일시정지는 여기서만 처리한다.
    /// </summary>
    /// <remarks>
    /// 고정 스텝 + 누산기(accumulator) 방식:
    ///  매 프레임 (프레임 시간 × 배속)을 통에 모으고, 통에 TickSeconds(0.05초)가 쌓일 때마다 Step을 한 번 부른다.
    ///  예) 60fps(0.0167초/프레임), 1배속 → 3프레임에 1스텝. 4배속 → 프레임마다 1~2스텝.
    ///
    /// 배속을 "스텝 크기"가 아니라 "프레임당 스텝 수"로 처리하는 이유:
    ///  스텝 크기를 4배(0.2초)로 키우면 벨트 위 물건이 한 번에 크게 점프해서 충돌·간격 계산이 달라진다.
    ///  스텝 크기는 그대로 두고 횟수만 늘리면 4배속도 1배속과 결과가 정확히 같다.
    ///
    /// Unity의 FixedUpdate를 안 쓰는 이유: FixedUpdate는 물리 엔진 설정(Time.fixedDeltaTime)과 묶여 있고,
    ///  배속·일시정지를 게임 시뮬만 따로 걸기 어렵다.
    /// </remarks>
    public sealed class SimulationRunner : MonoBehaviour, ISessionView
    {
        // 배속 순환 목록. CycleSpeed가 1 → 2 → 4 → 1 …
        private static readonly float[] Speeds = { 1f, 2f, 4f };

        [Tooltip("프레임이 크게 밀렸을 때 한 프레임에 처리할 최대 스텝 수(멈춤 방지)")]
        [SerializeField] private int maxStepsPerFrame = 40;

        [Tooltip("개발용 단축키: Enter 운영 시작, N 다음 날, F5 그날 운영 다시, F6 그날 정비부터 다시. UI 버튼이 생기기 전에 테스트할 때 쓴다.")]
        [SerializeField] private bool debugKeys = true;

        private GameSession _session;
        private int _boundFrame;

        // 아직 스텝으로 못 바꾼 남은 시간(초). TickSeconds보다 작게 유지된다.
        private float _accumulator;

        /// <summary>현재 배속(1, 2, 4).</summary>
        public float Speed { get; private set; } = 1f;
        /// <summary>일시정지 중인가. Space 키로 토글.</summary>
        public bool IsPaused { get; private set; }
        public float PreviewDelta => IsPaused ? 0f : Mathf.Min(.1f, Time.unscaledDeltaTime) * Speed;
        public float PreviewTime { get; private set; }
        /// <summary>배속·일시정지가 바뀌면 발생. TimeControlView가 버튼 표시를 갱신한다.</summary>
        public event Action Changed;

        /// <summary>
        /// 다음 스텝까지 얼마나 왔나(0~1). 0 = 방금 스텝, 0.9 = 곧 다음 스텝.
        /// 화면 보간(ItemMotionSmoother)이 "직전 스텝 → 지금 스텝" 사이 어디쯤 그릴지 정할 때 쓴다.
        /// </summary>
        public float StepFraction
            => _session == null ? 0f : Mathf.Clamp01(_accumulator / _session.Settings.TickSeconds);

        public void Bind(ViewContext context)
        {
            _session = context.Session;
            _boundFrame = Time.frameCount;
            PreviewTime = 0;
        }
        public void Unbind() => _session = null;

        /// <summary>배속 지정. 배속을 바꾸면 일시정지도 풀린다.</summary>
        public void SetSpeed(float speed)
        {
            Speed = speed;
            IsPaused = false;
            Changed?.Invoke();
        }

        /// <summary>다음 배속으로(1 → 2 → 4 → 1).</summary>
        public void CycleSpeed()
        {
            int i = Array.IndexOf(Speeds, Speed);
            SetSpeed(Speeds[(i + 1) % Speeds.Length]);
        }

        public void TogglePause()
        {
            IsPaused = !IsPaused;
            Changed?.Invoke();
        }

        private void Update()
        {
            // 메뉴 선택에 사용한 Enter가 운영 시작으로도 처리되지 않도록 한다.
            if (_session == null || Time.frameCount == _boundFrame) return;
            PreviewTime += PreviewDelta;
            if (_session.IsPlayground)
            {
                // 운영 단계나 주문을 시작하지 않고 설치된 배열의 진행 중인 동작만 갱신한다.
                var facilities = _session.Grid.Facilities;
                for (int i = 0; i < facilities.Count; i++)
                    if (facilities[i] is StorageFacility { Container: BasicContainer array })
                        array.Playback?.Advance(PreviewDelta);
                return;
            }
            var kb = Keyboard.current;   // 새 Input System. 키보드가 없으면 null
            if (kb != null && kb.spaceKey.wasPressedThisFrame) TogglePause();
            if (debugKeys && kb != null) HandleDebugKeys(kb);
            if (IsPaused) return;

            float tick = _session.Settings.TickSeconds;
            _accumulator += Time.deltaTime * Speed;

            int steps = 0;
            while (_accumulator >= tick && steps < maxStepsPerFrame)
            {
                _session.Tick(tick);   // 정비·결산 단계에선 아무 일도 안 일어난다(RunPhase만 Tick이 있음)
                _accumulator -= tick;
                steps++;
            }
            // 한 프레임이 너무 길었으면(창 드래그, 디버거 멈춤 등) 남은 시간을 버린다.
            // 안 버리면 다음 프레임들이 따라잡느라 계속 느려지는 "죽음의 나선"이 생긴다.
            if (steps >= maxStepsPerFrame) _accumulator = 0f; // 따라잡기 포기(느린 기기 보호)
        }

        // UI 버튼 없이 흐름을 테스트하는 단축키. 각 명령은 지금 단계에서 불가능하면 그냥 false를 돌려주고 무시된다.
        private void HandleDebugKeys(Keyboard kb)
        {
            if (kb.enterKey.wasPressedThisFrame) _session.StartRun();
            if (kb.nKey.wasPressedThisFrame) _session.NextDay();
            if (kb.f5Key.wasPressedThisFrame) _session.RetryRun();
            if (kb.f6Key.wasPressedThisFrame) _session.RetryBuild();
        }
    }
}
