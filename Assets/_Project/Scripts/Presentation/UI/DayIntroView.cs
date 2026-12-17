using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// Day 시작 카드. 새 날이 시작될 때(DayStarted) 화면 가운데에 뜨고, [정비 시작]을 누르면 닫힌다.
    /// 보여 주는 것: DAY 번호 · 제목 · 설명 → 출고구별 주문 구성 막대 → 유통기한 종류 → 해금 설비·지원금 칩.
    /// </summary>
    /// <remarks>
    /// - 문구(제목·설명)는 DayDefinition 에셋에서 고친다. 숫자(구성 비율·유통기한·해금·지원금)는 그날 DaySettings에서 읽는다.
    /// - 재도전(그날 다시)에는 안 뜬다: GameSession이 DayStarted를 새 날에만 보내기 때문.
    /// - 카드 틀(배경·제목 글상자·버튼)은 씬에 있고, 날마다 개수가 달라지는 줄(구성 막대·칩)은 여기서 만든다.
    /// - 열려 있는 동안 뒤의 배경판(panel의 Image)이 클릭을 막는다.
    /// </remarks>
    public sealed class DayIntroView : MonoBehaviour, ISessionView
    {
        [Header("카드 틀 (씬)")]
        [Tooltip("화면 전체를 덮는 어두운 판. 열고 닫는 대상")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [Tooltip("출고구 A 구성 묶음(제목 + 줄들이 여기 아래 생김)")]
        [SerializeField] private RectTransform mixColumnA;
        [SerializeField] private RectTransform mixColumnB;
        [Tooltip("유통기한 묶음. 유통기한 없는 날은 숨김")]
        [SerializeField] private GameObject lifetimeGroup;
        [SerializeField] private TMP_Text lifetimeText;
        [Tooltip("해금·지원금 칩이 생기는 줄. 칩이 없으면 숨김")]
        [SerializeField] private RectTransform chipRow;
        [SerializeField] private Button startButton;

        [Header("모양")]
        [Tooltip("유통기한 색(물건 테두리와 같은 색)")]
        [SerializeField] private ItemVisualStyle itemStyle;
        [Tooltip("출고구 A/B 색, 막대 바탕, 보조 글자, 지원금 칩 색. 비우면 아래 해금 칩 색만 쓰고 나머지는 흰색 계열")]
        [SerializeField] private UiTheme theme;
        [Tooltip("해금 칩 색(설비 색과 맞춤)")]
        [SerializeField] private Color unlockChipColor = new Color(0.25f, 0.8f, 0.8f);
        [SerializeField] private float rowFontSize = 20f;
        [SerializeField] private float chipFontSize = 18f;
        [SerializeField] private float captionFontSize = 16f;
        [Tooltip("표 머리 칸에 출고구 색을 섞는 정도(0~1)")]
        [SerializeField, Range(0f, 1f)] private float headerTint = 0.18f;

        [Header("문구")]
        [Tooltip("해금 칩에서 뺄 설비 Id (첫날 기본 도구)")]
        [SerializeField] private List<string> hiddenUnlockIds = new List<string> { "belt", "junction", "sorter.type", "stack" };
        [Tooltip("Day 에셋에 제목이 없을 때(Day 8+ 무작위 날 등)")]
        [SerializeField] private string fallbackTitle = "오늘은 주문 구성이 바뀌었어";
        [SerializeField, TextArea] private string fallbackBody = "예보 보고 출고구 옆 창고를 다시 골라 봐. 물량도 조금씩 늘 거야.";

        private ViewContext _ctx;
        // 이번에 만든 줄·칩. 다음 날 카드를 그리기 전에 지운다.
        private readonly List<GameObject> _spawned = new List<GameObject>();

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Events.DayStarted += OnDayStarted;
            if (startButton != null) startButton.onClick.AddListener(Close);
            if (panel != null) panel.SetActive(false);
        }

        public void Unbind()
        {
            if (_ctx != null) _ctx.Events.DayStarted -= OnDayStarted;
            if (startButton != null) startButton.onClick.RemoveListener(Close);
            _ctx = null;
        }

        private void Close()
        {
            if (panel != null) panel.SetActive(false);
        }

        private void OnDayStarted(int day)
        {
            var settings = _ctx.Session.CurrentDaySettings;
            if (settings == null || panel == null) return;
            panel.SetActive(true);
            ClearSpawned();

            var def = _ctx.Database != null ? _ctx.Database.FindDay(day) : null;
            bool hasText = def != null && !string.IsNullOrWhiteSpace(def.IntroTitle);
            if (dayText != null) dayText.text = $"DAY {day}";
            if (titleText != null) titleText.text = hasText ? def.IntroTitle : fallbackTitle;
            if (bodyText != null) bodyText.text = hasText ? def.IntroCard : fallbackBody;

            FillMix(mixColumnA, settings, "A", Role(UiColorRole.TypeA));
            FillMix(mixColumnB, settings, "B", Role(UiColorRole.TypeB));
            FillLifetimes(settings);
            FillChips(settings);

            // 줄 수가 날마다 달라서, 켜자마자 레이아웃을 다시 계산해 카드 크기를 맞춘다.
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)panel.transform);
        }

        // ── 주문 구성 ──────────────────────────────

        // 표 모양: [■ 출고구 A | 주문 구성] 머리 칸 + 비율 큰 순서로 [기호 이름 | 막대 | %] 칸들. 그 출고구 주문이 없으면 묶음째 숨김.
        // 칸 사이 선은 따로 그리지 않는다: 묶음(column) 바탕을 테두리색으로 칠하고, 칸들을 조금씩 띄워 바탕색으로 덮으면
        // 틈으로 테두리색이 비쳐 선이 된다(씬의 MixA/MixB에 Image + Vertical Layout padding·spacing 2).
        private void FillMix(RectTransform column, DaySettings settings, string outboundId, Color color)
        {
            if (column == null) return;
            var plans = settings.Orders.Where(o => o.OutboundId == outboundId).ToList();
            column.gameObject.SetActive(plans.Count > 0);
            if (plans.Count == 0) return;

            // 같은 출고구 계획이 여럿이면 주문 수로 가중해서 합친다.
            var weights = new Dictionary<OrderKind, float>();
            foreach (var plan in plans)
            {
                float sum = plan.Mix.Sum(w => w.Weight);
                if (sum <= 0f) continue;
                foreach (var w in plan.Mix)
                {
                    weights.TryGetValue(w.Kind, out var v);
                    weights[w.Kind] = v + w.Weight / sum * plan.OrderCount;
                }
            }
            float total = weights.Values.Sum();

            // 머리 칸: 출고구 색이 살짝 섞인 바탕
            var head = CreateCell(column, "Header", Color.Lerp(Role(UiColorRole.Panel), color, headerTint));
            var title = CreateText(head, "Title", $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>■</color> <b>출고구 {outboundId}</b>", rowFontSize);
            title.color = Role(UiColorRole.Ink);
            Layout(title.gameObject, flexibleWidth: 1f);
            var caption = CreateText(head, "Caption", "주문 구성", captionFontSize);
            caption.color = Role(UiColorRole.Muted);
            caption.alignment = TextAlignmentOptions.MidlineRight;

            foreach (var pair in weights.OrderByDescending(p => p.Value))
                CreateMixRow(column, pair.Key, total > 0f ? pair.Value / total : 0f, color);
        }

        private void CreateMixRow(RectTransform parent, OrderKind kind, float ratio, Color color)
        {
            var row = CreateCell(parent, "Row_" + kind, Role(UiColorRole.Panel2));

            var label = CreateText(row, "Label", $"{UiText.Symbol(kind)} {UiText.Name(kind)}", rowFontSize);
            label.color = Role(UiColorRole.Ink);
            Layout(label.gameObject, preferredWidth: 160f);

            // 막대: 배경 칸 안에 비율만큼 채운 칸. 채운 칸은 앵커로 폭을 정한다(0 ~ ratio).
            var bar = NewRect("Bar", row);
            bar.gameObject.AddComponent<Image>().color = Role(UiColorRole.Rule);
            Layout(bar.gameObject, flexibleWidth: 1f, preferredHeight: 10f);
            var fill = NewRect("Fill", bar);
            fill.gameObject.AddComponent<Image>().color = color;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;

            var percent = CreateText(row, "Percent", $"<b>{ratio * 100f:0}%</b>", rowFontSize);
            percent.alignment = TextAlignmentOptions.MidlineRight;
            percent.color = Role(UiColorRole.Ink);
            Layout(percent.gameObject, preferredWidth: 55f);
        }

        // 표의 한 칸: 바탕색 + 가로 줄(안쪽 여백).
        private RectTransform CreateCell(RectTransform parent, string name, Color background)
        {
            var cell = NewRect(name, parent);
            cell.gameObject.AddComponent<Image>().color = background;
            var h = cell.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 9, 9);
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            return cell;
        }

        // ── 유통기한 ──────────────────────────────

        // 상하는 물건은 "● 우유 40초 · 75초 · 120초"처럼 물건마다 한 줄.
        // 그날 전체 유통기한(예전 Day)은 종류가 적으면 나열, 많으면(Day 5: 27종류) 범위로 줄여 쓴다.
        private void FillLifetimes(DaySettings settings)
        {
            var items = _ctx.Session.Settings.Items;
            bool any = settings.AnyExpires(items);
            if (lifetimeGroup != null) lifetimeGroup.SetActive(any);
            if (!any || lifetimeText == null) return;

            var sb = new StringBuilder();
            var shown = new HashSet<ItemType>();
            foreach (var plan in settings.Inbound)
            {
                var spec = items?.Find(plan.Type);
                if (spec == null || !spec.IsPerishable || !shown.Add(plan.Type)) continue;
                if (sb.Length > 0) sb.Append('\n');
                string dot = theme != null ? $"<color={theme.ItemHex(plan.Type)}>●</color> " : "";
                sb.Append($"{dot}{items.NameOf(plan.Type)}  ");
                AppendLifetimes(sb, spec.Lifetimes);
            }
            if (settings.HasLifetimes)
            {
                if (sb.Length > 0) sb.Append("\n그 외  ");
                AppendLifetimes(sb, settings.Lifetimes);
            }
            lifetimeText.text = sb.ToString();
        }

        private void AppendLifetimes(StringBuilder sb, List<float> lifetimes)
        {
            var lifes = lifetimes.OrderBy(x => x).ToList();
            if (lifes.Count <= 6)
            {
                for (int i = 0; i < lifes.Count; i++)
                {
                    if (i > 0) sb.Append("  ·  ");
                    sb.Append(Colored($"{lifes[i]:0}초", lifes[i]));
                }
            }
            else
            {
                float step = lifes[1] - lifes[0];
                sb.Append($"{Colored($"{lifes[0]:0}초", lifes[0])} ~ {Colored($"{lifes[lifes.Count - 1]:0}초", lifes[lifes.Count - 1])}");
                sb.Append($"  ({step:0}초 간격, {lifes.Count}종류)");
            }
        }

        private string Colored(string text, float lifetime)
        {
            if (itemStyle == null) return text;
            return $"<color=#{ColorUtility.ToHtmlStringRGB(itemStyle.GetOutlineColor(lifetime))}>{text}</color>";
        }

        // ── 칩 ───────────────────────────────────

        private void FillChips(DaySettings settings)
        {
            if (chipRow == null) return;
            int count = 0;
            foreach (var id in settings.UnlockFacilityIds)
            {
                if (hiddenUnlockIds.Contains(id)) continue;
                var name = _ctx.Database?.FindFacility(id)?.Spec.DisplayName ?? id;
                CreateChip($"{name} 해금", unlockChipColor);
                count++;
            }
            if (settings.Subsidy > 0)
            {
                CreateChip($"본사 지원금 +{settings.Subsidy}원", Role(UiColorRole.Good));
                count++;
            }
            chipRow.gameObject.SetActive(count > 0);
        }

        // 칩 = 테두리만 색 있는 상자 + 같은 색 글자.
        // 바깥 판(칩 색) 위에 안쪽 판(카드 바탕색)을 1.5px 안쪽으로 겹쳐서 테두리만 보이게 한다.
        // (Outline 효과는 판 전체를 한 번 더 그려서, 반투명 판에 쓰면 속까지 칠해져 보인다.)
        private void CreateChip(string label, Color color)
        {
            var chip = NewRect("Chip", chipRow);
            chip.gameObject.AddComponent<Image>().color = color;
            var inner = NewRect("Inner", chip);
            inner.gameObject.AddComponent<Image>().color = Role(UiColorRole.Panel);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = new Vector2(1.5f, 1.5f);
            inner.offsetMax = new Vector2(-1.5f, -1.5f);
            inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var h = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 6, 6);
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var text = CreateText(chip, "Label", $"<b>{label}</b>", chipFontSize);
            text.color = color;
        }

        // ── 만들기 도우미 ───────────────────────────

        private Color Role(UiColorRole role) => theme != null ? theme.Get(role) : Color.white;

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            if (parent == mixColumnA || parent == mixColumnB || parent == chipRow) _spawned.Add(go);
            return (RectTransform)go.transform;
        }

        // 글꼴·색은 본문(bodyText)을 따라간다.
        private TextMeshProUGUI CreateText(Transform parent, string name, string text, float size)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (bodyText != null)
            {
                t.font = bodyText.font;
                t.fontSharedMaterial = bodyText.fontSharedMaterial;
                t.color = bodyText.color;
            }
            t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private static void Layout(GameObject go, float preferredWidth = -1f, float preferredHeight = -1f, float flexibleWidth = -1f)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = preferredWidth;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = flexibleWidth;
        }

        private void ClearSpawned()
        {
            foreach (var go in _spawned)
                if (go != null) { go.SetActive(false); Destroy(go); }   // Destroy는 프레임 끝에 지워서, 그 전에 레이아웃에서 빠지게 끔
            _spawned.Clear();
        }
    }
}
