using System.Collections.Generic;
using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 설비 인스펙터: 선택한 설비의 속을 보여 준다.
    /// - 스택, 큐, 힙, 배열은 전용 그림, 다른 창고는 물건 목록
    ///         패널 바닥에 닿으면 오른쪽 옆 단으로 넘어가 다시 위에서부터(신문 단처럼). 폭이 모자라면 글자를 줄인다.
    /// - 출고구: 선택한 출고구의 대기 주문과 마지막 순서 위반 이유
    /// - 분류 교차로: 상하좌우 방향 버튼 — 누를 때마다 빈칸 → A → B (정비 단계에서만)
    /// - 조건 분류기: 기준값 슬라이더 + 방향 버튼 — 빈칸 → 기준 미만 → 기준 이상 (정비 단계에서만)
    /// 설비 종류가 늘면 Describe의 분기 대신 "설비별 인스펙터 섹션" 클래스로 나누는 걸 추천.
    /// </summary>
    public sealed class InspectorView : MonoBehaviour, ISessionView
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private OrderRailView orderRail;
        [Tooltip("분류 교차로 방향 버튼의 물건 색 점")]
        [SerializeField] private UiTheme theme;
        [SerializeField] private StackInspectorView stackPrefab;
        [SerializeField] private QueueInspectorView queuePrefab;
        [SerializeField] private HeapInspectorView heapPrefab;
        [SerializeField] private HashInspectorView hashPrefab;
        [SerializeField] private ArrayInspectorView arrayPrefab;
        private ArrayInspectorView _arrayView;
        private HashInspectorView _hashView;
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
        [Tooltip("창고 목록 단 사이 간격(px)")]
        [SerializeField] private float columnGap = 8f;
        [Tooltip("단이 많아 폭이 모자랄 때 줄일 수 있는 최소 글자 크기")]
        [SerializeField] private float minListFontSize = 11f;

        // 문자열을 + 로 이어 붙이면 매번 새 문자열이 생겨서 StringBuilder를 재사용한다.

        private readonly StringBuilder _sb = new StringBuilder();
        private ViewContext _ctx;
        private RobotInspectorView _robotInspector;
        private StackInspectorView _stackView;
        private QueueInspectorView _queueView;
        private HeapInspectorView _heapView;
        private StorageInspectorPanel _activeStorage;
        private InspectorPreview _preview;
        private Direction _facing;
        private float _next;
        private float _bodyBottom;   // 본문 원래 아래 여백(조작 UI를 숨겼을 때 되돌릴 값)

        // 창고 물건 목록을 나눠 담는 단들. 본문(bodyText) 안, 제목 줄 아래에 만든다. 필요한 만큼만 늘리고 재사용.
        private RectTransform _columnsRoot;
        private readonly List<TMP_Text> _columns = new List<TMP_Text>();
        private readonly List<string> _listLines = new List<string>();

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Selection.Changed += OnSelectionChanged;
            context.Events.FacilityRemoved += OnFacilityRemoved;
            context.Events.ItemStored += OnItemStored;
            context.Events.ItemDiscarded += OnItemDiscarded;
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
            _robotInspector?.Dispose();
            _robotInspector = null;
            if (orderRail != null) orderRail.gameObject.SetActive(false);
            if (_ctx != null)
            {
                _ctx.Selection.Changed -= OnSelectionChanged;
                _ctx.Events.FacilityRemoved -= OnFacilityRemoved;
                _ctx.Events.ItemStored -= OnItemStored;
                _ctx.Events.ItemDiscarded -= OnItemDiscarded;
                _ctx.Events.PhaseChanged -= OnPhaseChanged;
            }
            if (thresholdSlider != null) thresholdSlider.onValueChanged.RemoveListener(OnThresholdChanged);
            // 람다로 붙여서 RemoveListener로는 못 뗀다 → 이 버튼들은 이 뷰만 쓰니 전부 뗀다.
            foreach (var side in DirectionExtensions.All) ButtonFor(side)?.onClick.RemoveAllListeners();
            if (_heapView != null) Destroy(_heapView.gameObject);
            _heapView = null;
            _preview = null;
            if (_stackView != null) Destroy(_stackView.gameObject);
            if (_queueView != null) Destroy(_queueView.gameObject);
            if (_hashView != null) Destroy(_hashView.gameObject);
            if (_arrayView != null) Destroy(_arrayView.gameObject);
            _arrayView = null;
            _hashView = null;
            _stackView = null;
            _queueView = null;
            _activeStorage = null;
            _ctx = null;
        }

        private void OnItemStored(Item item, StorageFacility storage)
        {
            if (_activeStorage == null || _ctx.Selection.Selected != storage) return;
            if (_preview != null)
            {
                _preview = null;
                _activeStorage.SetPreview(false);
                _activeStorage.Render(storage.Container, storage.Facing, _ctx.Session.Simulation.Now);
                return;
            }
            _activeStorage.Store(storage.Container, item, _ctx.Session.Simulation.Now);
        }

        private void OnItemDiscarded(Item item, Facility facility)
        {
            if (_activeStorage != null && _ctx.Selection.Selected == facility)
                _activeStorage.Discard(item);
        }

        private void OnFacilityRemoved(Facility facility, float refund)
        {
            if (_ctx.Selection.Selected == facility) _ctx.Selection.Clear();
        }

        private T GetInspector<T>(T prefab, ref T view) where T : StorageInspectorPanel
        {
            if (view == null && prefab != null)
            {
                view = Instantiate(prefab, transform, false);
                view.Bind(_ctx.Selection);
            }
            return view;
        }

        // 선택이 바뀌면: 패널 열기/닫기, 제목, 분류기면 조작 UI 표시. 본문은 Update에서 주기적으로.
        private void OnSelectionChanged()
        {
            var selected = _ctx?.Selection.Selected;
            if (_ctx?.Selection.Robot != null && _robotInspector == null)
                _robotInspector = new RobotInspectorView(_ctx, titleText, stackPrefab);
            _robotInspector?.Select(_ctx?.Selection.Robot);
            var storage = selected as StorageFacility;
            if (_activeStorage != null) _activeStorage.gameObject.SetActive(false);
            _activeStorage = null;
            _preview = null;
            if (storage?.Container is HeapContainer)
                _activeStorage = GetInspector(heapPrefab, ref _heapView);
            else if (storage?.Container is StackContainer)
                _activeStorage = GetInspector(stackPrefab, ref _stackView);
            else if (storage?.Container is QueueContainer)
                _activeStorage = GetInspector(queuePrefab, ref _queueView);

            var array = arrayPrefab != null ? storage?.Container as BasicContainer : null;
            if (_arrayView != null) _arrayView.gameObject.SetActive(false);
            var hash = selected as HashSorterFacility;
            if (_hashView != null) _hashView.gameObject.SetActive(false);
            var outbound = selected as OutboundFacility;
            if (orderRail != null) orderRail.gameObject.SetActive(outbound != null);
            if (panel != null) panel.SetActive(selected != null && _activeStorage == null && outbound == null && hash == null && array == null);
            if (array != null)
            {
                if (_arrayView == null) _arrayView = Instantiate(arrayPrefab, transform, false);
                _arrayView.Show(_ctx, array);
                return;
            }
            if (hash != null)
            {
                if (_hashView == null) _hashView = Instantiate(hashPrefab, transform, false);
                _hashView.Show(_ctx, hash);
                return;
            }
            if (outbound != null)
            {
                RefreshOrders(outbound);
                return;
            }
            if (_activeStorage != null)
            {
                _facing = storage.Facing;
                _activeStorage.ShowsLifetime = _showsLifetime ??= ShowsLifetime;
                _activeStorage.Items = _ctx.Session.Settings.Items;
                if (_ctx.Session.IsPlayground && _ctx.Runner != null && storage.Container.Count == 0)
                    _preview = new InspectorPreview(storage.Container);
                _activeStorage.Render(_preview?.Container ?? storage.Container, _facing,
                    _preview?.Now ?? _ctx.Session.Simulation.Now);
                _activeStorage.SetPreview(_preview != null);
                _activeStorage.gameObject.SetActive(true);
                return;
            }
            if (selected == null) return;

            if (titleText != null) titleText.text = selected.Spec.DisplayName;
            RefreshControls();
            _next = 0f;
        }

        // 정비 ↔ 운영이 바뀌면 버튼·슬라이더를 누를 수 있는지 다시 정한다.
        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to)
        {
            if ((_ctx.Selection.Selected is OutboundFacility || _ctx.Selection.Robot != null) &&
                (to == GamePhaseId.Result || to == GamePhaseId.GameOver))
                _ctx.Selection.Clear();
            RefreshControls();
        }

        private void RefreshOrders(OutboundFacility outbound)
        {
            _next = Time.unscaledTime + refreshInterval;
            if (orderRail != null)
                orderRail.Render(outbound, _ctx.Session.Simulation.Now, _ctx.Session.Settings.MaxPendingOrders,
                    _ctx.Session.Settings.Items);
        }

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
        private System.Predicate<Item> _showsLifetime;

        // 이 물건의 남은 유통기한을 보일지. Day가 없으면(플레이그라운드) 전부 보인다.
        private bool ShowsLifetime(Item item)
        {
            var day = _ctx?.Session.CurrentDaySettings;
            return day == null || day.ItemExpires(item.Type, _ctx.Session.Settings.Items);
        }

        private string RouteName(RoutingSorterFacility sorter, int route)
        {
            if (route == 0) return "빈칸(입구)";
            switch (sorter)
            {
                case TypeSorterFacility _:
                    return ItemRouteName(route);
                case ConditionSorterFacility c:
                    return route == ConditionSorterFacility.RouteBelow ? $"{c.Threshold:0}초 미만" : $"{c.Threshold:0}초 이상";
                default:
                    return route.ToString();
            }
        }

        // 분류 교차로 방향 이름: "● 도서" 또는 "나머지".
        private string ItemRouteName(int route)
        {
            if (!(TypeSorterFacility.TypeOf(route) is ItemType type)) return "나머지";
            string dot = theme == null ? "●" : $"<color={theme.ItemHex(type)}>●</color>";
            return $"{dot} {_ctx.Session.Settings.Items.NameOf(type)}";
        }

        // 분류 교차로에서 고를 수 있는 물류: 나머지, 그리고 오늘 들어오는 물건(Day가 없으면 전부).
        private bool IsSelectableRoute(int route)
        {
            if (!(TypeSorterFacility.TypeOf(route) is ItemType type)) return true;
            var day = _ctx?.Session.CurrentDaySettings;
            return day == null || day.Inbound.Exists(p => p.Type == type);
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
            if (sorter is TypeSorterFacility) sorter.CycleRoute(side, IsSelectableRoute);
            else sorter.CycleRoute(side);
            RefreshControls();
        }

        private void LateUpdate()
        {
            if (_activeStorage == null || !(_ctx.Selection.Selected is StorageFacility storage)) return;
            var simulation = _ctx.Session.Simulation;
            if (_preview != null && storage.Container.Count == 0)
            {
                var item = _preview.Advance(_ctx.Runner.PreviewDelta);
                if (_facing != storage.Facing || _preview.Now == 0)
                {
                    _facing = storage.Facing;
                    _activeStorage.Render(_preview.Container, _facing, _preview.Now);
                }
                else if (item != null) _activeStorage.Store(_preview.Container, item, _preview.Now);
                _activeStorage.Tick(_preview.Container, _preview.Now);
                return;
            }
            if (_preview != null || !simulation.IsRunning || _facing != storage.Facing)
            {
                _facing = storage.Facing;
                _preview = null;
                _activeStorage.SetPreview(false);
                _activeStorage.Render(storage.Container, _facing, simulation.Now);
                return;
            }
            _activeStorage.Tick(storage.Container, simulation.Now + _ctx.Runner.StepFraction * _ctx.Session.Settings.TickSeconds);
        }

        private void Update()
        {
            _robotInspector?.Render();

            if (_activeStorage != null ||
                _ctx?.Selection.Selected is HashSorterFacility ||
                (_arrayView != null && _arrayView.gameObject.activeSelf))
                return;

            if (_ctx?.Selection.Selected == null || Time.unscaledTime < _next) return;

            if (_ctx.Selection.Selected is OutboundFacility outbound)
            {
                RefreshOrders(outbound);
                return;
            }

            if (bodyText == null) return;

            _next = Time.unscaledTime + refreshInterval;
            _listLines.Clear();
            bodyText.text = Describe(_ctx.Selection.Selected);
            LayoutListColumns();
        }

        // ── 창고 목록 단 나누기 ─────────────────────────

        // _listLines를 위→아래로 채우다 바닥에 닿으면 오른쪽 단으로. 단 폭이 모자라면 모든 단 글자를 똑같이 줄인다.
        private void LayoutListColumns()
        {
            if (_listLines.Count == 0)
            {
                if (_columnsRoot != null) _columnsRoot.gameObject.SetActive(false);
                return;
            }
            EnsureColumnsRoot();
            _columnsRoot.gameObject.SetActive(true);

            // 한 줄 높이 = 본문 글자 크기로 한 줄 쓸 때 높이. 제목 줄 한 줄만큼 아래에서 목록을 시작한다.
            float lineHeight = bodyText.GetPreferredValues("A").y;
            _columnsRoot.offsetMax = new Vector2(0f, -lineHeight);
            var area = _columnsRoot.rect;
            int rows = Mathf.Max(1, Mathf.FloorToInt(area.height / lineHeight));
            int columnCount = (_listLines.Count + rows - 1) / rows;
            float columnWidth = (area.width - columnGap * (columnCount - 1)) / columnCount;

            while (_columns.Count < columnCount) _columns.Add(CreateColumn(_columns.Count));

            // 단마다 글을 채우고, 가장 넓은 단 기준으로 줄일 비율을 구한다(단끼리 글자 크기를 맞추려고).
            float widest = 0f;
            for (int c = 0; c < _columns.Count; c++)
            {
                var col = _columns[c];
                bool used = c < columnCount;
                col.gameObject.SetActive(used);
                if (!used) continue;

                _sb.Clear();
                int end = Mathf.Min(_listLines.Count, (c + 1) * rows);
                for (int i = c * rows; i < end; i++)
                {
                    if (i > c * rows) _sb.Append('\n');
                    _sb.Append(_listLines[i]);
                }
                col.fontSize = bodyText.fontSize;
                col.text = _sb.ToString();
                widest = Mathf.Max(widest, col.GetPreferredValues(col.text).x);
            }
            float fontSize = bodyText.fontSize;
            if (widest > columnWidth && widest > 0f)
                fontSize = Mathf.Max(minListFontSize, bodyText.fontSize * columnWidth / widest);

            for (int c = 0; c < columnCount; c++)
            {
                var rt = _columns[c].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(c * (columnWidth + columnGap), 0f);
                rt.sizeDelta = new Vector2(columnWidth, area.height);
                _columns[c].fontSize = fontSize;
            }
        }

        // 단들을 담을 칸: 본문에 꽉 차게 붙여서 본문 크기가 바뀌면 같이 바뀐다.
        private void EnsureColumnsRoot()
        {
            if (_columnsRoot != null) return;
            var go = new GameObject("ItemColumns", typeof(RectTransform));
            _columnsRoot = (RectTransform)go.transform;
            _columnsRoot.SetParent(bodyText.transform, false);
            _columnsRoot.anchorMin = Vector2.zero;
            _columnsRoot.anchorMax = Vector2.one;
            _columnsRoot.offsetMin = Vector2.zero;
            _columnsRoot.offsetMax = Vector2.zero;
        }

        // 단 하나 = 본문과 같은 글꼴·색의 글상자. 줄바꿈 없이, 넘치면 위의 계산으로 글자를 줄인다.
        private TMP_Text CreateColumn(int index)
        {
            var go = new GameObject($"Column{index + 1}", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_columnsRoot, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = bodyText.font;
            text.fontSharedMaterial = bodyText.fontSharedMaterial;
            text.color = bodyText.color;
            text.fontStyle = bodyText.fontStyle;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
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
                    // 본문엔 제목 줄만. 물건 줄은 _listLines에 모아 LayoutListColumns가 단으로 나눠 그린다.
                    _sb.AppendLine($"{c.TypeKey}  {c.Count}/{c.Capacity}");
                    int i = 0;
                    // 유통기한 없는 물건은 남은 시간을 안 적는다(9999초라 의미 없음).
                    foreach (var item in c.GetDisplayOrder())
                    {
                        if (item == null) continue;
                        _listLines.Add(ShowsLifetime(item)
                            ? $"{++i}. {item.Label} {item.RemainingLife(now):0}초"
                            : $"{++i}. {item.Label}");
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
