using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 개발용 화면 표시 (왼쪽 위 상자). Canvas·폰트 설정 없이 바로 보이는 IMGUI(OnGUI)를 쓴다.
    /// 진짜 UI(HudView 등)가 생기기 전 단계에서 "하루가 도는지"를 확인하는 용도이고, 완성 뒤에도 디버그용으로 둔다.
    ///
    /// 글자를 영어로 둔 이유: IMGUI 기본 폰트는 환경에 따라 한글이 깨질 수 있어서.
    /// 돈·만족도는 이벤트로만 받는다 → 누가 돈을 바꾸는지 몰라도 되고, 돈 시스템이 아직 없으면 "-"로 보인다.
    /// </summary>
    public sealed class DebugHud : MonoBehaviour, ISessionView
    {
        [Tooltip("시작할 때 보일지")]
        [SerializeField] private bool visible = true;
        [SerializeField] private int fontSize = 16;
        [Tooltip("보이기/숨기기 키")]
        [SerializeField] private KeyCode toggleKey = KeyCode.F1;

        // 돈·만족도는 이벤트로 받은 마지막 값을 글자로 들고 있다(매 프레임 서비스에 묻지 않음).

        private ViewContext _ctx;
        private string _money = "-";
        private string _satisfaction = "-";
        private GUIStyle _style;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Events.MoneyChanged += OnMoneyChanged;
            context.Events.SatisfactionChanged += OnSatisfactionChanged;
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                _ctx.Events.MoneyChanged -= OnMoneyChanged;
                _ctx.Events.SatisfactionChanged -= OnSatisfactionChanged;
            }
            _ctx = null;
        }

        private void OnMoneyChanged(float money, float delta, string reason) => _money = money.ToString("0.#");

        private void OnSatisfactionChanged(float value, float delta, SatisfactionReason reason)
        {
            _satisfaction = value.ToString("0");
        }

        // OnGUI는 프레임마다 여러 번 불릴 수 있다(레이아웃·그리기·입력 이벤트마다). 무거운 계산은 넣지 말 것.
        // KeyCode(구 입력 방식)를 쓰는 이유: OnGUI 안의 Event.current는 새 Input System과 상관없이 동작해서.
        private void OnGUI()
        {
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == toggleKey) visible = !visible;
            if (!visible || _ctx == null) return;

            if (_style == null) _style = new GUIStyle(GUI.skin.label) { fontSize = fontSize };

            var session = _ctx.Session;
            var sim = session.Simulation;
            string time = sim.IsRunning ? $"{sim.Now:0.0} / {sim.DayDuration:0}s" : "-";
            string speed = _ctx.Runner.IsPaused ? "PAUSED" : $"x{_ctx.Runner.Speed:0}";

            string text =
                $"Day {session.CurrentDay}  |  {session.Flow.CurrentId}\n" +
                $"Time {time}  ({speed})\n" +
                $"Money {_money}  |  Satisfaction {_satisfaction}\n" +
                "\n" +
                $"[Enter] run  [N] next day  [F5] retry run  [F6] retry build\n" +
                $"[Space] pause  [{toggleKey}] hide";

            float h = fontSize * 8f;
            GUI.Box(new Rect(10, 10, fontSize * 30f, h), GUIContent.none);
            GUI.Label(new Rect(20, 16, fontSize * 29f, h - 10), text, _style);
        }
    }
}
