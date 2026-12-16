using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 상단 정보줄: Day, 단계, 돈, 만족도, 남은 시간 + 실패 알림(토스트).
    /// 값은 이벤트로 갱신하고, 남은 시간만 매 프레임 직접 읽는다(매 스텝 바뀌는 값에 이벤트를 쏘면 낭비라서).
    /// </summary>
    public sealed class HudView : MonoBehaviour, ISessionView
    {
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private TMP_Text phaseText;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text satisfactionText;
        [SerializeField] private TMP_Text timeText;
        [Tooltip("잠깐 떴다 사라지는 알림 글자 (\"돈이 모자라요\" 등)")]
        [SerializeField] private TMP_Text toastText;
        [Tooltip("설치 실패 이유를 받아 토스트로 띄우려고 연결. 비워도 됨")]
        [SerializeField] private BuildInputController buildInput;
        [SerializeField] private float toastSeconds = 2f;
        [Tooltip("이름표(DAY·돈 등) 색. 비우면 색 없이")]
        [SerializeField] private UiTheme theme;

        // 토스트를 지울 시각(unscaledTime 기준 → 일시정지 중에도 사라짐).

        private ViewContext _ctx;
        private float _toastUntil;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            if (buildInput != null) buildInput.ActionFailed += ShowCheck;
            if (context.Session.IsPlayground)
            {
                var rect = (RectTransform)transform;
                rect.anchoredPosition = new Vector2(0, rect.anchoredPosition.y);
                SetText(dayText, "<b>플레이그라운드</b>");
                phaseText.gameObject.SetActive(false);
                moneyText.gameObject.SetActive(false);
                satisfactionText.gameObject.SetActive(false);
                timeText.gameObject.SetActive(false);
                return;
            }
            var events = context.Events;
            events.MoneyChanged += OnMoneyChanged;
            events.SatisfactionChanged += OnSatisfactionChanged;
            events.DayStarted += OnDayStarted;
            events.PhaseChanged += OnPhaseChanged;
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                var events = _ctx.Events;
                events.MoneyChanged -= OnMoneyChanged;
                events.SatisfactionChanged -= OnSatisfactionChanged;
                events.DayStarted -= OnDayStarted;
                events.PhaseChanged -= OnPhaseChanged;
            }
            if (buildInput != null) buildInput.ActionFailed -= ShowCheck;
            _ctx = null;
        }

        // 웹 HUD처럼 "작은 회색 이름표 + 흰 값". 만족도는 낮으면 경고색.
        private void OnMoneyChanged(float money, float delta, string reason) => SetText(moneyText, Labeled("돈", $"{money:0.#}원"));
        private void OnSatisfactionChanged(float value, float delta, SatisfactionReason reason)
            => SetText(satisfactionText, Labeled("만족도", value <= 30f && theme != null ? $"<color={theme.HexOf(UiColorRole.Urgent)}>{value:0}</color>" : $"{value:0}"));
        private void OnDayStarted(int day) => SetText(dayText, Labeled("DAY", $"{day}"));
        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to) => SetText(phaseText, Labeled("단계", UiText.Phase(to)));

        private string Labeled(string label, string value)
        {
            string tag = theme != null ? $"<color={theme.HexOf(UiColorRole.Muted)}>" : "<color=#98A1AB>";
            return $"{tag}<size=65%>{label}</size></color> <b>{value}</b>";
        }

        /// <summary>알림 띄우기. 다른 뷰에서도 불러 쓸 수 있다.</summary>
        public void ShowToast(string message)
        {
            SetText(toastText, message);
            _toastUntil = Time.unscaledTime + toastSeconds;
        }

        private void ShowCheck(BuildCheck check) => ShowToast(UiText.Check(check));

        private void Update()
        {
            if (_ctx == null) return;
            var sim = _ctx.Session.Simulation;
            if (timeText != null)
                timeText.text = sim.IsRunning ? Labeled("마감까지", $"{Mathf.Max(0f, sim.DayDuration - sim.Now):0}초") : "";
            if (toastText != null && toastText.text.Length > 0 && Time.unscaledTime > _toastUntil)
                toastText.text = "";
        }

        // 인스펙터에서 비워 둔 글자 칸이 있어도 에러 없이 넘어가게.
        private static void SetText(TMP_Text t, string s)
        {
            if (t != null) t.text = s;
        }
    }
}
