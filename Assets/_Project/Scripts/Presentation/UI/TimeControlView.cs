using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 운영 시작 버튼, 일시정지, 배속 1·2·4×.
    /// 운영 시작 버튼은 정비 단계에서만 보인다. 배속·일시정지는 SimulationRunner가 실제로 처리하고 여기선 버튼만.
    /// </summary>
    public sealed class TimeControlView : MonoBehaviour, ISessionView
    {
        [SerializeField] private Button startRunButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private TMP_Text pauseText;

        private ViewContext _ctx;

        public void Bind(ViewContext context)
        {
            // 자유 배치 모드에서도 상태 바의 형태는 유지하고 시간 조작은 연결하지 않는다.
            if (context.Session.IsPlayground)
            {
                if (startRunButton != null) startRunButton.interactable = false;
                if (pauseButton != null) pauseButton.interactable = false;
                if (speedButton != null) speedButton.interactable = false;
                if (speedText != null) speedText.text = "—";
                return;
            }
            _ctx = context;
            // 주의: 유니티 오브젝트에는 ?. 대신 != null 을 쓴다(인스펙터에서 비운 필드는 '가짜 null'이라 ?. 가 통과함).
            if (startRunButton != null) startRunButton.onClick.AddListener(() => _ctx.Session.StartRun());
            if (pauseButton != null) pauseButton.onClick.AddListener(() => _ctx.Runner.TogglePause());
            if (speedButton != null) speedButton.onClick.AddListener(() => _ctx.Runner.CycleSpeed());
            _ctx.Runner.Changed += Refresh;
            context.Events.PhaseChanged += OnPhaseChanged;
            Refresh();
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                _ctx.Events.PhaseChanged -= OnPhaseChanged;
                _ctx.Runner.Changed -= Refresh;
            }
            if (startRunButton != null) startRunButton.onClick.RemoveAllListeners();
            if (pauseButton != null) pauseButton.onClick.RemoveAllListeners();
            if (speedButton != null) speedButton.onClick.RemoveAllListeners();
            _ctx = null;
        }

        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to) => Refresh();

        // 단계가 바뀌거나 배속·일시정지가 바뀔 때마다 버튼 표시를 다시 맞춘다.
        private void Refresh()
        {
            if (_ctx == null) return;
            bool building = _ctx.Session.Flow.CurrentId == GamePhaseId.Build;
            if (startRunButton != null) startRunButton.gameObject.SetActive(building);
            if (speedText != null) speedText.text = $"{_ctx.Runner.Speed:0}×";
            if (pauseText != null) pauseText.text = _ctx.Runner.IsPaused ? "▶" : "||";
        }
    }
}
