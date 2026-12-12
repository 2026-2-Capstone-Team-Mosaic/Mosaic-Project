using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 하루 결산 / 게임 오버 창. 다음 날, 그날 운영 다시, 그날 정비부터 다시.
    /// 단계가 Result나 GameOver로 바뀌면 열리고, 다른 단계로 바뀌면 닫힌다(PhaseChanged 하나로 처리).
    /// 내용은 DayStats(이벤트로 센 통계)를 글자로 바꿔 보여 준다. 게임 오버면 "다음 날" 버튼을 숨긴다.
    /// 버튼은 GameSession 명령을 부르기만 한다. 지금 단계에서 안 되는 명령이면 GameSession이 알아서 무시한다.
    /// </summary>
    public sealed class DayResultView : MonoBehaviour, ISessionView
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button nextDayButton;
        [SerializeField] private Button retryRunButton;
        [SerializeField] private Button retryBuildButton;

        private ViewContext _ctx;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Events.PhaseChanged += OnPhaseChanged;
            if (nextDayButton != null) nextDayButton.onClick.AddListener(() => _ctx.Session.NextDay());
            if (retryRunButton != null) retryRunButton.onClick.AddListener(() => _ctx.Session.RetryRun());
            if (retryBuildButton != null) retryBuildButton.onClick.AddListener(() => _ctx.Session.RetryBuild());
            if (panel != null) panel.SetActive(false);
        }

        public void Unbind()
        {
            if (_ctx != null) _ctx.Events.PhaseChanged -= OnPhaseChanged;
            if (nextDayButton != null) nextDayButton.onClick.RemoveAllListeners();
            if (retryRunButton != null) retryRunButton.onClick.RemoveAllListeners();
            if (retryBuildButton != null) retryBuildButton.onClick.RemoveAllListeners();
            _ctx = null;
        }

        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to)
        {
            bool show = to == GamePhaseId.Result || to == GamePhaseId.GameOver;
            if (panel != null) panel.SetActive(show);
            if (!show) return;

            bool gameOver = to == GamePhaseId.GameOver;
            if (titleText != null) titleText.text = gameOver ? "게임 오버" : $"Day {_ctx.Session.CurrentDay} 마감";
            if (nextDayButton != null) nextDayButton.gameObject.SetActive(!gameOver);
            if (bodyText != null) bodyText.text = BuildReport(_ctx.Session.Stats);
        }

        // 결산 본문. 항목을 늘리려면 DayStats에 숫자를 추가하고 여기 한 줄 추가.
        private static string BuildReport(DayStats s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"주문 완료 {s.OrdersCompleted}   실패 {s.OrdersFailed}   순서 위반 {s.Violations}");
            if (s.OrdersDropped > 0)
            {
                sb.Append($"고객이 돌아감 {s.OrdersDropped}");
                foreach (var pair in s.DroppedByOutbound) sb.Append($"   (출고구 {pair.Key}: {pair.Value})");
                sb.AppendLine();
            }
            sb.AppendLine($"입고 {s.ItemsIn}   거부 {s.Rejected}   폐기 {s.Discarded}   반송 {s.Returned}");
            sb.AppendLine($"하나씩 뒤지느라 쓴 시간 {s.ScanSeconds:0.0}초");
            foreach (var pair in s.PickMethodCounts) sb.AppendLine($"  {UiText.Method(pair.Key)}: {pair.Value}회");
            sb.AppendLine($"만족도 변화 {s.SatisfactionDelta:+0.#;-0.#;0}");
            return sb.ToString();
        }
    }
}
