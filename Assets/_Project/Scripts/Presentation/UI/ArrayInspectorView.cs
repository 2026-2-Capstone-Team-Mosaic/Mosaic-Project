using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Algorithm = Mosaic.Core.ArraySortProgram.Algorithm;
using Motion = Mosaic.Core.ArraySortProgram.Motion;

namespace Mosaic.Presentation
{
    /// <summary>실제 배열을 여섯 칸씩 표시하고, 빈 플레이그라운드에서만 별도 시연을 재생한다.</summary>
    public sealed class ArrayInspectorView : FacilityInspectorPanel
    {
        [SerializeField] private Sprite rear, front;
        private const int Width = ArraySortProgram.Width;
        private const float ShelfTop = 106f;
        private readonly Image[] _boxes = new Image[Width];
        private readonly TMP_Text[] _indices = new TMP_Text[Width];
        private readonly TMP_Text[] _lifetimes = new TMP_Text[Width];
        private TMP_Text _lifeTitle;
        private BasicContainer _source, _stock;
        private InspectorPreview _preview;
        private TMP_Text _title, _pageText;
        private Button _prev, _next;
        private int _page;
        private readonly Item[] _visible = new Item[Width];
        private readonly float[] _entered = new float[Width];
        private ViewContext _context;
        private TMP_Text _count, _status, _method, _countA, _countB;
        private Image _fill, _partA, _partB;
        private Button _craft;
        private bool _opening;
        private int _lastCount, _lastA;
        private ArraySortProgram _lastProgram;
        private Motion? _lastMotion;
        private bool _lastBusy, _lastComplete;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftOpen(string url);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string MosaicCraftRead();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftCancel();
        private bool _captureKeyboard;
#endif

        public void Show(ViewContext context, BasicContainer array)
        {
            _context = context;
            _source = _stock = array;
            _page = 0;
            _preview = null;
            if (_count == null) Build();
            if (context.Session.IsPlayground && array.Count == 0 && context.Runner != null)
            {
                _preview = new InspectorPreview(array);
                _stock = (BasicContainer)_preview.Container;
                _stock.SetProgram(array.Program);
            }
            _craft.gameObject.SetActive(context.Session.IsPlayground);
            bool pages = !context.Session.IsPlayground;
            bool showLife = pages && context.Session.CurrentDaySettings?.HasLifetimes == true;
            _lifeTitle.gameObject.SetActive(showLife);
            foreach (var label in _lifetimes) label.gameObject.SetActive(showLife);
            _prev.gameObject.SetActive(pages);
            _next.gameObject.SetActive(pages);
            _pageText.gameObject.SetActive(pages);
            _title.text = _preview == null ? "배열 창고" : "배열 창고 <size=15>· 시연</size>";
            gameObject.SetActive(true);
            OnRectTransformDimensionsChange();
            _lastCount = -1;
            Draw();
        }

        private void Build()
        {
            closeButton.onClick.AddListener(() => _context.Selection.Clear());
            _title = Text(transform, "배열 창고", 20, 10, 170, 40, 24);
            _title.fontStyle = FontStyles.Bold;
            _method = HeaderValue(theme.muted);
            Rule(59);
            Paint(transform, "Rear", 10, ShelfTop, 360, 232, Color.white).sprite = rear;
            Paint(transform, "Front", 10, ShelfTop, 360, 232, Color.white).sprite = front;
            for (int i = Width - 1; i >= 0; i--)
            {
                var box = Paint(transform, "Cargo", 0, 0, 77, 69, Color.white);
                box.rectTransform.pivot = new Vector2(.5f, .5f);
                _boxes[i] = box;
                _indices[i] = Text(transform, i.ToString(), 201 + (i - 2.5f) * 47,
                    ShelfTop + 168 - (i - 2.5f) * 19, 38, 22, 15, TextAlignmentOptions.Center);
            }
            Rule(388);
            _count = Detail("수용량", 399);
            Bar(transform, "CapacityTrack", 445, theme.rule);
            _fill = Bar(transform, "CapacityFill", 445, theme.good);
            _status = Detail("진행 상태", 474);
            Rule(519);
            Text(transform, "물품 구성", 20, 525, 340, 36, 19).color = theme.muted;
            Bar(transform, "MixTrack", 570, theme.rule);
            _partA = Bar(transform, "MixA", 570, theme.typeA);
            _partB = Bar(transform, "MixB", 570, theme.typeB);
            _countA = Text(transform, "", 20, 585, 155, 36, 19);
            _countB = Text(transform, "", 205, 585, 155, 36, 19, TextAlignmentOptions.Right);
            _countA.color = theme.typeA;
            _countB.color = theme.typeB;

            _lifeTitle = Text(transform, "칸별 남은 유통기한", 20, 624, 340, 34, 18);
            _lifeTitle.color = theme.muted;
            for (int i = 0; i < Width; i++)
                _lifetimes[i] = Text(transform, "", 20 + i % 3 * 115, 659 + i / 3 * 28, 110, 28, 16);

            _prev = Control(transform, "이전", 20, 730, 90, 42, () => { _page--; _lastCount = -1; Draw(); });
            _next = Control(transform, "다음", 270, 730, 90, 42, () => { _page++; _lastCount = -1; Draw(); });
            _pageText = Text(transform, "", 110, 730, 160, 42, 17, TextAlignmentOptions.Center);
            _craft = Control(transform, "정렬 크래프팅", 20, 730, 340, 42, OpenWorkshop);
        }

        private void Draw()
        {
            var clock = _stock.Playback;
            var step = clock?.Current;
            int offset = Width * _page;
            float now = _context.Session.Simulation.Now;
            if (_context.Runner != null && _context.Session.Simulation.IsRunning)
                now += _context.Runner.StepFraction * _context.Session.Settings.TickSeconds;
            var items = _stock.GetDisplayOrder();
            // 제자리의 물품을 먼저 그리고 이동하는 물품이 그 위로 지나가도록 한다.
            int top = -1, countA = 0;
            for (int j = 0; j < items.Count; j++)
                if (items[j]?.Type == ItemType.A) countA++;
            for (int i = Width - 1; i >= 0; i--)
            {
                int index = offset + i;
                var item = index < items.Count ? items[index] : null;
                if (_lastCount < 0) _indices[i].text = index < items.Count ? index.ToString() : "";
                if (_lifeTitle.gameObject.activeSelf)
                {
                    var label = _lifetimes[i];
                    bool finite = item != null && !float.IsInfinity(item.Lifetime);
                    if (finite) label.SetText("[{0}]  {1}초", index, Mathf.Max(0, Mathf.CeilToInt(item.RemainingLife(now))));
                    else if (index < items.Count) label.SetText("[{0}]  -", index);
                    else label.text = "";
                    label.color = finite && item.RemainingLife(now) <= 10 ? theme.urgent : theme.muted;
                }
                if (_visible[i] != item || _lastCount < 0)
                {
                    _visible[i] = item;
                    _entered[i] = _lastCount < 0 ? float.NegativeInfinity : now;
                }
                float arrival = clock?.Arrival(i) ?? Mathf.Clamp01((now - _entered[i]) / ArrayPlayback.ArrivalSeconds);
                var pose = ArrayMotion.Pose(i, arrival, step, clock?.Progress ?? 0);
                _indices[i].color = pose.Marker ? theme.good : pose.Active ? theme.hazard : theme.muted;
                var box = _boxes[i];
                box.enabled = item != null;
                if (!box.enabled) continue;
                box.sprite = item.Type == ItemType.A ? topA : topB;
                box.rectTransform.anchoredPosition = new Vector2(10 + pose.X, -ShelfTop - pose.Y);
                box.color = new Color(1, 1, 1, pose.Alpha);
                if (pose.Layer == 3) top = i;
            }
            if (top >= 0 && _boxes[top].transform.GetSiblingIndex() != transform.childCount - 1)
                _boxes[top].transform.SetAsLastSibling();

            var program = _stock.Program;
            bool busy = clock?.Busy == true, complete = clock?.Complete == true;
            if (_lastCount == _stock.Count && _lastA == countA && _lastMotion == step?.Kind && _lastProgram == program &&
                _lastComplete == complete && _lastBusy == busy) return;
            _lastCount = _stock.Count;
            _lastA = countA;
            _lastProgram = program;
            _lastMotion = step?.Kind;
            _lastComplete = complete;
            _lastBusy = busy;
            int pages = (_stock.Capacity + Width - 1) / Width;
            _prev.interactable = _page > 0;
            _next.interactable = _page + 1 < pages;
            _pageText.text = $"{_page + 1} / {pages}";
            _count.text = $"{_stock.Count} / {_stock.Capacity}";
            _fill.color = _stock.IsFull ? theme.urgent : _stock.Count >= _stock.Capacity * .8f ? theme.hazard : theme.good;
            Segment(_fill, _stock.Count, _stock.Capacity);
            Segment(_partA, countA, _stock.Count);
            Segment(_partB, _stock.Count - countA, _stock.Count, countA);
            _countA.text = $"A   {countA}개";
            _countB.text = $"B   {_stock.Count - countA}개";
            _method.text = program?.DisplayMethod switch
            {
                Algorithm.Bubble => "버블 정렬",
                Algorithm.Selection => "선택 정렬",
                Algorithm.Insertion => "삽입 정렬",
                Algorithm.Merge => "병합 정렬",
                Algorithm.Quick => "퀵 정렬",
                Algorithm.Crafted => "사용자 정의",
                _ => "미적용"
            };
            _method.color = program == null ? theme.muted : theme.good;
            _status.text = clock == null ? (_stock.IsFull ? "가득 참" : "입고 대기") : Status(clock, program);
            _status.color = complete ? theme.good : busy ? theme.hazard : theme.muted;
            _craft.interactable = _preview != null || !busy;
        }

        private static string Status(ArrayPlayback clock, ArraySortProgram program)
        {
            if (clock.Arriving) return "입고 중";
            if (program == null) return "정렬 미적용";
            return clock.Current?.Kind switch
            {
                Motion.Exchange => "두 칸 교환",
                Motion.Minimum => "최솟값 탐색",
                Motion.Insert => "자리 삽입",
                Motion.Split => "구간 분할",
                Motion.Merge => "구간 병합",
                Motion.Pivot => "피벗 선택",
                Motion.Compare => "비교 중",
                _ => clock.Complete ? "정렬 완료" : "입고 대기"
            };
        }

        private void OpenWorkshop()
        {
            if (_opening || !_context.Session.IsPlayground) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            _captureKeyboard = WebGLInput.captureAllKeyboardInput;
            WebGLInput.captureAllKeyboardInput = false;
            _opening = true;
            MosaicCraftOpen(Application.streamingAssetsPath + "/ArrayCraft/index.html");
#else
            _status.text = "웹에서만 사용 가능";
#endif
        }

        private void Update()
        {
            if (_stock == null) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_opening)
            {
                var result = MosaicCraftRead();
                if (string.IsNullOrEmpty(result)) return;
                _opening = false;
                WebGLInput.captureAllKeyboardInput = _captureKeyboard;
                if (result == "cancel") return;
                if (_context.Selection.Selected is not StorageFacility selected || selected.Container != _source) return;
                if (!ArraySortProgram.TryParse(result, out var program))
                {
                    _status.text = "공방 다시 열기";
                    return;
                }
                _source.SetProgram(program);
                if (_preview != null) _stock.SetProgram(program);
                Draw();
                return;
            }
#endif
            if (_preview != null)
            {
                if (_source.Count > 0)
                {
                    _stock = _source;
                    _preview = null;
                    _title.text = "배열 창고";
                    _lastCount = -1;
                }
                else _preview.Advance(_context.Runner.PreviewDelta);
            }
            Draw();
        }

        private void OnDisable()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_opening) return;
            MosaicCraftCancel();
            WebGLInput.captureAllKeyboardInput = _captureKeyboard;
            _opening = false;
#endif
        }
    }
}
