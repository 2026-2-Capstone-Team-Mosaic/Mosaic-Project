using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 오른쪽 인스펙터: 선택한 설비의 속을 보여 준다.
    /// - 창고: 꺼내질 순서대로 물건 목록 (큐=앞부터, 스택=위부터, 힙=배열 순서)
    /// - 출고구: 마지막 순서 위반 이유
    /// - 분류 교차로: 상하좌우 방향 버튼 — 누를 때마다 빈칸 → A → B (정비 단계에서만)
    /// - 조건 분류기: 기준값 슬라이더 + 방향 버튼 — 빈칸 → 기준 미만 → 기준 이상 (정비 단계에서만)
    /// 설비 종류가 늘면 Describe의 분기 대신 "설비별 인스펙터 섹션" 클래스로 나누는 걸 추천.
    /// </summary>
    public sealed class InspectorView : MonoBehaviour, ISessionView
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [Tooltip("분류기 조작 UI 묶음(슬라이더·출구 버튼). 분류기를 골랐을 때만 켜고, 그동안 본문을 그만큼 위로 줄인다")]
        [SerializeField] private RectTransform controlsRoot;
        [SerializeField] private Slider thresholdSlider;
        [SerializeField] private TMP_Text thresholdText;
        [Header("분류기 방향 버튼 (화면 기준)")]
        [SerializeField] private Button upButton;
        [SerializeField] private Button rightButton;
        [SerializeField] private Button downButton;
        [SerializeField] private Button leftButton;
        [Tooltip("내용 갱신 간격(초). 매 프레임 문자열을 만들면 가비지가 많아서 간격을 둔다")]
        [SerializeField] private float refreshInterval = 0.15f;

        // 문자열을 + 로 이어 붙이면 매번 새 문자열이 생겨서 StringBuilder를 재사용한다.

        private readonly StringBuilder _sb = new StringBuilder();
        private ViewContext _ctx;
        private float _next;
        private float _bodyBottom;   // 본문 원래 아래 여백(조작 UI를 숨겼을 때 되돌릴 값)

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Selection.Changed += OnSelectionChanged;
            context.Events.PhaseChanged += OnPhaseChanged;
            if (thresholdSlider != null) thresholdSlider.onValueChanged.AddListener(OnThresholdChanged);
            foreach (var side in DirectionExtensions.All)
            {
                var button = ButtonFor(side);
                var captured = side;   // 람다가 반복 변수를 직접 붙잡지 않게 복사
                if (button != null) button.onClick.AddListener(() => OnRouteClicked(captured));
            }
            if (bodyText != null) _bodyBottom = bodyText.rectTransform.offsetMin.y;
            OnSelectionChanged();
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                _ctx.Selection.Changed -= OnSelectionChanged;
                _ctx.Events.PhaseChanged -= OnPhaseChanged;
            }
            if (thresholdSlider != null) thresholdSlider.onValueChanged.RemoveListener(OnThresholdChanged);
            // 람다로 붙여서 RemoveListener로는 못 뗀다 → 이 버튼들은 이 뷰만 쓰니 전부 뗀다.
            foreach (var side in DirectionExtensions.All) ButtonFor(side)?.onClick.RemoveAllListeners();
            _ctx = null;
        }

        // 선택이 바뀌면: 패널 열기/닫기, 제목, 분류기면 조작 UI 표시. 본문은 Update에서 주기적으로.
        private void OnSelectionChanged()
        {
            var selected = _ctx?.Selection.Selected;
            if (panel != null) panel.SetActive(selected != null);
            if (selected == null) return;

            if (titleText != null) titleText.text = selected.Spec.DisplayName;
            RefreshControls();
            _next = 0f;
        }

        // 정비 ↔ 운영이 바뀌면 버튼·슬라이더를 누를 수 있는지 다시 정한다.
        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to) => RefreshControls();

        private bool CanEdit => _ctx != null && _ctx.Session.Flow.CurrentId == GamePhaseId.Build;

        // 선택한 설비에 맞게 조작 UI를 켜고 끄고, 글자를 현재 값으로 맞춘다.
        private void RefreshControls()
        {
            var selected = _ctx?.Selection.Selected;
            var sorter = selected as RoutingSorterFacility;
            var condSorter = selected as ConditionSorterFacility;
            bool anySorter = sorter != null;

            if (controlsRoot != null) controlsRoot.gameObject.SetActive(anySorter);
            if (anySorter)
            {
                if (thresholdSlider != null)
                {
                    thresholdSlider.gameObject.SetActive(condSorter != null);
                    // SetValueWithoutNotify: 값만 맞추고 onValueChanged는 안 부른다(무한 루프·의도치 않은 변경 방지).
                    if (condSorter != null) thresholdSlider.SetValueWithoutNotify(condSorter.Threshold);
                    thresholdSlider.interactable = CanEdit;
                }
                if (thresholdText != null)
                {
                    thresholdText.gameObject.SetActive(condSorter != null);
                    if (condSorter != null) thresholdText.text = $"기준: 유통기한 {condSorter.Threshold:0}초";
                }

                foreach (var side in DirectionExtensions.All)
                    SetButton(ButtonFor(side), $"{UiText.DirectionName(side)}\n{RouteName(sorter, sorter.GetRoute(side))}");
            }
            FitControlsAndBody(anySorter);
        }

        // 조작 UI 묶음 높이를 보이는 항목에 맞추고(분류 교차로는 슬라이더가 없어 더 낮음),
        // 본문 아래쪽을 그만큼 올려서 겹치지 않게 한다.
        private void FitControlsAndBody(bool controlsVisible)
        {
            float controlsHeight = 0f;
            if (controlsVisible && controlsRoot != null)
            {
                // 세로 레이아웃은 꺼진 항목을 빼고 높이를 계산한다 → 그 값으로 묶음 크기를 맞춤.
                LayoutRebuilder.ForceRebuildLayoutImmediate(controlsRoot);
                controlsHeight = LayoutUtility.GetPreferredHeight(controlsRoot);
                controlsRoot.sizeDelta = new Vector2(controlsRoot.sizeDelta.x, controlsHeight);
            }
            if (bodyText != null)
            {
                var offset = bodyText.rectTransform.offsetMin;
                offset.y = _bodyBottom + controlsHeight;
                bodyText.rectTransform.offsetMin = offset;
            }
        }

        // 방향 버튼에 보일 물류 이름. 빈칸은 물건이 들어오는 입구라 그렇게 적는다.
        private static string RouteName(RoutingSorterFacility sorter, int route)
        {
            if (route == 0) return "빈칸(입구)";
            switch (sorter)
            {
                case TypeSorterFacility _:
                    return route == TypeSorterFacility.RouteA ? "A" : "B";
                case ConditionSorterFacility c:
                    return route == ConditionSorterFacility.RouteBelow ? $"{c.Threshold:0}초 미만" : $"{c.Threshold:0}초 이상";
                default:
                    return route.ToString();
            }
        }

        private Button ButtonFor(Direction side)
        {
            switch (side)
            {
                case Direction.Up: return upButton;
                case Direction.Right: return rightButton;
                case Direction.Down: return downButton;
                default: return leftButton;
            }
        }

        private void SetButton(Button button, string label)
        {
            if (button == null) return;
            button.interactable = CanEdit;
            var text = button.GetComponentInChildren<TMP_Text>();
            if (text != null) text.text = label;
        }

        private void OnThresholdChanged(float value)
        {
            if (!CanEdit || !(_ctx.Selection.Selected is ConditionSorterFacility sorter)) return; // 운영 중엔 못 바꿈
            sorter.Threshold = Mathf.Round(value);
            RefreshControls();
        }

        // 방향 버튼: 누를 때마다 그 방향 물류를 빈칸 → 1 → 2 → 빈칸으로 돌린다.
        private void OnRouteClicked(Direction side)
        {
            if (!CanEdit || !(_ctx.Selection.Selected is RoutingSorterFacility sorter)) return;
            sorter.CycleRoute(side);
            RefreshControls();
        }

        private void Update()
        {
            if (_ctx?.Selection.Selected == null || bodyText == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + refreshInterval;
            bodyText.text = Describe(_ctx.Selection.Selected);
        }

        // 설비 종류별 본문. switch의 "case 타입 변수:" = 타입이 맞으면 그 타입으로 꺼내 쓰는 패턴 매칭.
        private string Describe(Facility facility)
        {
            _sb.Clear();
            float now = _ctx.Session.Simulation.Now;

            switch (facility)
            {
                case StorageFacility storage:
                    var c = storage.Container;
                    _sb.AppendLine($"{c.TypeKey}  {c.Count}/{c.Capacity}");
                    int i = 0;
                    foreach (var item in c.GetDisplayOrder())
                    {
                        if (item == null) continue;
                        _sb.AppendLine($"{++i,2}. {item.Label}  남은 {item.RemainingLife(now):0}초");
                    }
                    break;

                case OutboundFacility outbound:
                    _sb.AppendLine($"대기 주문 {outbound.Orders.Count}");
                    var v = outbound.LastViolation;
                    if (v != null)
                    {
                        _sb.AppendLine($"\n<b>마지막 순서 위반</b> ({UiText.Name(v.Kind)})");
                        _sb.AppendLine($"꺼낸 것: {v.Picked.Label}  /  정답: {v.Expected.Label}");
                        _sb.AppendLine(v.Reason);
                    }
                    break;

                case TransportFacility transport:
                    _sb.AppendLine($"올라간 물건 {transport.Transits.Count}");
                    break;
            }
            return _sb.ToString();
        }
    }
}
