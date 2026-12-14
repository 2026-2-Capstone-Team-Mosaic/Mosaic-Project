using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 하루 결산 / 게임 오버 창 = 창고 "마감 전표".
    /// 위에서부터: 제목 + 도장(무사고/사고 N건/영업 중지) → 큰 숫자 3개 → 생긴 문제만 한 문장씩 → (펼치면) 전체 기록 → 버튼.
    /// 단계가 Result나 GameOver로 바뀌면 열리고, 다른 단계로 바뀌면 닫힌다(PhaseChanged 하나로 처리).
    /// 버튼은 GameSession 명령을 부르기만 한다. 지금 단계에서 안 되는 명령이면 GameSession이 알아서 무시한다.
    /// </summary>
    /// <remarks>
    /// 한눈에 볼 것(잘했나 / 뭐가 문제였나 / 다음에 뭘 하나)만 크게, 나머지 숫자는 "기록 전체 보기"로 접어 둔다.
    /// 문제·기록 줄은 코드로 만든다. 항목을 늘리려면 DayStats에 숫자를 추가하고 FillIssues 또는 FillDetails에 한 줄.
    /// 오늘 번 돈은 Core에 따로 세지 않고, 운영 시작 때 잔액을 기억해 두었다가 마감 잔액과 빼서 구한다.
    /// </remarks>
    public sealed class DayResultView : MonoBehaviour, ISessionView
    {
        [Tooltip("열고 닫을 판(어두운 덮개 + 전표)")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;

        [Header("도장")]
        [Tooltip("도장 테두리(바깥 판). 안쪽에 짙은 판을 겹쳐서 테두리만 보이게 한다")]
        [SerializeField] private Image stampImage;
        [SerializeField] private TMP_Text stampText;

        [Header("큰 숫자")]
        [SerializeField] private TMP_Text completedText;
        [SerializeField] private TMP_Text earnedText;
        [SerializeField] private TMP_Text satisfactionText;

        [Header("문제 / 안내")]
        [Tooltip("생긴 문제를 한 줄씩 넣을 부모(Vertical Layout Group)")]
        [SerializeField] private RectTransform issuesRoot;
        [SerializeField] private TMP_Text noteText;

        [Header("기록 전체 보기")]
        [SerializeField] private Button detailsToggle;
        [SerializeField] private TMP_Text detailsToggleText;
        [Tooltip("전체 기록 줄을 넣을 부모(Vertical Layout Group). 처음엔 접혀 있음")]
        [SerializeField] private RectTransform detailsRoot;

        [Header("버튼")]
        [SerializeField] private Button nextDayButton;
        [SerializeField] private Button retryRunButton;
        [SerializeField] private Button retryBuildButton;
        [Tooltip("큰 노란 버튼 자리")]
        [SerializeField] private RectTransform primarySlot;
        [Tooltip("작은 버튼 줄")]
        [SerializeField] private RectTransform secondaryRow;

        [Header("모양")]
        [SerializeField] private UiTheme theme;
        [SerializeField] private float issueFontSize = 20f;
        [SerializeField] private float detailFontSize = 17f;
        [Tooltip("하나씩 뒤지느라 쓴 시간이 이 초 이상이면 문제로 보여 줌 (웹 기준 5초)")]
        [SerializeField] private float scanWarnSeconds = 5f;

        [Header("문구")]
        [SerializeField] private string cleanLine = "오늘은 사고 없이 마쳤어요.";
        [SerializeField, TextArea] private string gameOverNote = "만족도가 바닥났어요. 같은 날을 다시 하면 똑같은 물건과 주문이 들어오니, 배치만 바꿔서 비교해 보세요.";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private ViewContext _ctx;
        private float _moneyAtRunStart;
        private bool _detailsOpen;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Events.PhaseChanged += OnPhaseChanged;
            context.Events.RunStarted += OnRunStarted;
            if (nextDayButton != null) nextDayButton.onClick.AddListener(() => _ctx.Session.NextDay());
            if (retryRunButton != null) retryRunButton.onClick.AddListener(() => _ctx.Session.RetryRun());
            if (retryBuildButton != null) retryBuildButton.onClick.AddListener(() => _ctx.Session.RetryBuild());
            if (detailsToggle != null) detailsToggle.onClick.AddListener(() => SetDetailsOpen(!_detailsOpen));
            _moneyAtRunStart = context.Session.Economy.Money;
            if (panel != null) panel.SetActive(false);
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                _ctx.Events.PhaseChanged -= OnPhaseChanged;
                _ctx.Events.RunStarted -= OnRunStarted;
            }
            if (nextDayButton != null) nextDayButton.onClick.RemoveAllListeners();
            if (retryRunButton != null) retryRunButton.onClick.RemoveAllListeners();
            if (retryBuildButton != null) retryBuildButton.onClick.RemoveAllListeners();
            if (detailsToggle != null) detailsToggle.onClick.RemoveAllListeners();
            _ctx = null;
        }

        // "운영 다시"로 다시 시작해도 그때 잔액으로 다시 기억(DayStats 초기화와 같은 기준).
        private void OnRunStarted(int day) => _moneyAtRunStart = _ctx.Session.Economy.Money;

        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to)
        {
            bool show = to == GamePhaseId.Result || to == GamePhaseId.GameOver;
            if (panel != null) panel.SetActive(show);
            if (!show) return;

            var session = _ctx.Session;
            var s = session.Stats;
            int day = session.CurrentDay;
            bool gameOver = to == GamePhaseId.GameOver;

            ClearSpawned();
            SetText(titleText, $"DAY {day} 마감");
            int accidents = s.OrdersFailed + s.LateDeliveries + s.Violations + s.OrdersDropped + s.Rejected + s.Discarded;
            if (gameOver) SetStamp("영업 중지", UiColorRole.Urgent);
            else if (accidents == 0) SetStamp("무사고", UiColorRole.Good);
            else SetStamp($"사고 {accidents}건", UiColorRole.Urgent);

            FillNumbers(s);
            FillIssues(s, gameOver);
            if (noteText != null)
            {
                noteText.gameObject.SetActive(gameOver);
                noteText.text = gameOverNote;
            }
            FillDetails(s);
            SetDetailsOpen(false);
            ArrangeButtons(day, gameOver);
        }

        // ---------- 도장 ----------
        private void SetStamp(string text, UiColorRole role)
        {
            var c = Color(role);
            SetText(stampText, text);
            if (stampText != null) stampText.color = c;
            if (stampImage != null) stampImage.color = c;
        }

        // ---------- 큰 숫자 3개 ----------
        private void FillNumbers(DayStats s)
        {
            var session = _ctx.Session;
            SetText(completedText, $"{s.OrdersCompleted}");

            float earned = session.Economy.Money - _moneyAtRunStart;
            SetText(earnedText, $"{earned:+0.#;-0.#;0}원");
            if (earnedText != null) earnedText.color = Color(earned < 0f ? UiColorRole.Urgent : UiColorRole.Ink);

            // 만족도: 지금 값 + 변화(▲/▼, 작게)
            float sat = session.Satisfaction.Value;
            float d = s.SatisfactionDelta;
            string change = Mathf.Abs(d) < 0.5f ? ""
                : Paint($" <size=50%>{(d > 0 ? "▲" : "▼")}{Mathf.Abs(d):0}</size>", d > 0 ? UiColorRole.Good : UiColorRole.Urgent);
            SetText(satisfactionText, $"{sat:0}{change}");
        }

        // ---------- 생긴 문제만 한 문장씩(심한 것부터) ----------
        private void FillIssues(DayStats s, bool gameOver)
        {
            var lines = new List<string>();
            if (s.OrdersFailed > 0) lines.Add($"주문 {s.OrdersFailed}건을 시간 안에 못 맞췄어요");
            if (s.LateDeliveries > 0) lines.Add($"주문 {s.LateDeliveries}건을 늦게 보냈어요");
            if (s.OrdersDropped > 0)
            {
                var where = string.Join(", ", s.DroppedByOutbound.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"));
                lines.Add($"손님 {s.OrdersDropped}명이 기다리다 돌아갔어요 <size=85%>(출고구 {where})</size>");
            }
            if (s.Violations > 0) lines.Add($"순서를 어긴 출고가 {s.Violations}번 있었어요");
            if (s.Discarded > 0) lines.Add($"유통기한이 지나 {s.Discarded}개를 버렸어요");
            if (s.Rejected > 0) lines.Add($"입고구가 막혀 물건 {s.Rejected}개를 못 받았어요");
            if (s.ScanSeconds >= scanWarnSeconds) lines.Add($"하나씩 뒤지느라 {s.ScanSeconds:0.0}초를 썼어요");

            if (lines.Count == 0)
            {
                if (gameOver) return; // 영업 중지인데 "사고 없음"은 앞뒤가 안 맞음(아래 안내 글이 대신 설명)
                AddLine(issuesRoot, Paint("●", UiColorRole.Good) + "  " + cleanLine, issueFontSize);
                return;
            }
            foreach (var line in lines)
                AddLine(issuesRoot, Paint("▲", UiColorRole.Urgent) + "  " + line, issueFontSize);
        }

        // ---------- 전체 기록(접어 둠) ----------
        private void FillDetails(DayStats s)
        {
            var session = _ctx.Session;
            AddRow("주문 완료", $"{s.OrdersCompleted}건 · 물건 {s.ItemsPicked}개");
            AddRow("늦은 배송", $"{s.LateDeliveries}");
            AddRow("주문 실패", $"{s.OrdersFailed}");
            AddRow("순서 위반", $"{s.Violations}");
            AddRow("손님 돌아감", $"{s.OrdersDropped}");
            if (s.PickMethodCounts.Count > 0)
                AddRow("꺼내기 방식", string.Join(" · ", s.PickMethodCounts.OrderBy(p => (int)p.Key).Select(p => $"{UiText.Method(p.Key)} {p.Value}")));
            AddRow("하나씩 뒤지느라 쓴 시간", $"{s.ScanSeconds:0.0}초");
            AddRow("입고", $"{s.ItemsIn}");
            AddRow("입고 거부", $"{s.Rejected}");
            AddRow("유통기한 폐기", $"{s.Discarded}");
            AddRow("반송", $"{s.Returned}");
            AddRow("잔액", $"{session.Economy.Money:0.#}원");
        }

        private void SetDetailsOpen(bool open)
        {
            _detailsOpen = open;
            if (detailsRoot != null) detailsRoot.gameObject.SetActive(open);
            // ▾▴는 폰트에 없어서 ▼▲를 작게 쓴다.
            SetText(detailsToggleText, open ? "기록 접기 <size=70%>▲</size>" : "기록 전체 보기 <size=70%>▼</size>");
        }

        // ---------- 버튼 ----------
        // 평소: [DAY n+1 시작] 크게 + [운영 다시][정비부터 다시] 작게.
        // 게임 오버: 다음 날이 없으니 [운영 다시]가 큰 자리로 올라간다.
        private void ArrangeButtons(int day, bool gameOver)
        {
            if (nextDayButton != null)
            {
                nextDayButton.gameObject.SetActive(!gameOver);
                SetButton(nextDayButton, $"DAY {day + 1} 시작", ThemedButton.Style.Primary);
            }
            if (retryRunButton != null)
            {
                var parent = gameOver ? primarySlot : secondaryRow;
                if (parent != null && retryRunButton.transform.parent != parent)
                {
                    retryRunButton.transform.SetParent(parent, false);
                    if (!gameOver) retryRunButton.transform.SetAsFirstSibling();
                }
                SetButton(retryRunButton, "운영 다시", gameOver ? ThemedButton.Style.Primary : ThemedButton.Style.Secondary);
            }
            SetButton(retryBuildButton, "정비부터 다시", ThemedButton.Style.Secondary);
        }

        private static void SetButton(Button button, string label, ThemedButton.Style style)
        {
            if (button == null) return;
            var themed = button.GetComponent<ThemedButton>();
            if (themed != null) themed.SetStyle(style);
            var text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;
        }

        // ---------- 줄 만들기 ----------
        private void AddLine(RectTransform parent, string text, float size)
        {
            if (parent == null) return;
            var t = CreateText(parent, "Line", text, size, TextAlignmentOptions.Left);
            t.color = Color(UiColorRole.Ink);
            t.textWrappingMode = TextWrappingModes.Normal;
            _spawned.Add(t.gameObject);
        }

        // 기록 한 줄: 왼쪽 회색 이름, 오른쪽 값.
        private void AddRow(string label, string value)
        {
            if (detailsRoot == null) return;
            var row = new GameObject(label, typeof(RectTransform));
            row.transform.SetParent(detailsRoot, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.spacing = 16f;
            _spawned.Add(row);

            var name = CreateText(row.transform, "Label", label, detailFontSize, TextAlignmentOptions.Left);
            name.color = Color(UiColorRole.Muted);
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var val = CreateText(row.transform, "Value", value, detailFontSize, TextAlignmentOptions.Right);
            val.color = Color(UiColorRole.Ink);
        }

        private TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (titleText != null)
            {
                t.font = titleText.font;
                t.fontSharedMaterial = titleText.fontSharedMaterial;
            }
            t.fontSize = size;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private void ClearSpawned()
        {
            foreach (var go in _spawned)
            {
                if (go == null) continue;
                go.SetActive(false); // Destroy는 프레임 끝에 일어나서, 그 전에 레이아웃에서 빠지게
                Destroy(go);
            }
            _spawned.Clear();
        }

        private Color Color(UiColorRole role) => theme != null ? theme.Get(role) : UnityEngine.Color.white;

        private string Paint(string s, UiColorRole role)
            => theme == null ? s : $"<color={theme.HexOf(role)}>{s}</color>";

        private static void SetText(TMP_Text t, string s)
        {
            if (t != null) t.text = s;
        }
    }
}
