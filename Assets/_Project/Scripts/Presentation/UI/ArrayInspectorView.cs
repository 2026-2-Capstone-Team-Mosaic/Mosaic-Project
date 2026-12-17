using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Algorithm = Mosaic.Core.ArraySortProgram.Algorithm;
using Motion = Mosaic.Core.ArraySortProgram.Motion;

namespace Mosaic.Presentation
{
    /// <summary>플레이그라운드의 실제 6칸 재고를 표시한다. 화면은 정렬을 별도로 실행하지 않는다.</summary>
    public sealed class ArrayInspectorView : FacilityInspectorPanel
    {
        [SerializeField] private Sprite rear, front;
        private const int Width = ArraySortProgram.Width;
        private static readonly string[] Methods = { "공방", "버블", "선택", "삽입", "머지", "퀵" };
        private readonly Image[] _boxes = new Image[Width];
        private readonly TMP_Text[] _indices = new TMP_Text[Width];
        private readonly Button[] _choices = new Button[Methods.Length];
        private readonly ItemType[] _batch = new ItemType[Width];
        private readonly System.Random _random = new System.Random();
        private BasicContainer _stock;
        private StorageFacility _warehouse;
        private ViewContext _context;
        private TMP_Text _count, _status, _feedLabel;
        private Button _addA, _addB, _feed, _craft;
        private bool _opening, _auto;
        private int _nextId, _lastCount;
        private float _delay;
        private ArraySortProgram _lastProgram;
        private Motion? _lastMotion;
        private bool _lastBusy, _lastComplete, _lastAuto;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftOpen(string url);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string MosaicCraftRead();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftCancel();
        private bool _captureKeyboard;
#endif

        public void Show(ViewContext context, BasicContainer array)
        {
            if (!context.Session.IsPlayground || array.Playback == null) return;
            _context = context;
            _warehouse = (StorageFacility)context.Selection.Selected;
            _stock = array;
            if (_count == null) Build();
            gameObject.SetActive(true);
            OnRectTransformDimensionsChange();
            _lastCount = -1;
            Draw();
        }

        private void Build()
        {
            closeButton.onClick.AddListener(() => _context.Selection.Clear());
            Text(transform, "<color=#7FD7CF>[ ]</color>  배열 창고", 20, 10, 200, 40, 24).fontStyle = FontStyles.Bold;
            _count = Text(transform, "", 215, 10, 103, 40, 16, TextAlignmentOptions.Right);
            _count.color = theme.muted;
            Rule(59);
            Paint(transform, "Rear", 10, 68, 360, 232, Color.white).sprite = rear;
            Paint(transform, "Front", 10, 68, 360, 232, Color.white).sprite = front;
            for (int i = Width - 1; i >= 0; i--)
            {
                var box = Paint(transform, "Cargo", 0, 0, 77, 69, Color.white);
                box.rectTransform.pivot = new Vector2(.5f, .5f);
                _boxes[i] = box;
                _indices[i] = Text(transform, i.ToString(), 201 + (i - 2.5f) * 47,
                    236 - (i - 2.5f) * 19, 38, 22, 15, TextAlignmentOptions.Center);
            }
            Rule(309);
            _status = Text(transform, "", 20, 313, 340, 38, 17, TextAlignmentOptions.Center);
            _craft = Control(transform, "정렬 알고리즘", 20, 361, 340, 46, OpenWorkshop);
            _craft.image.color = theme.hazard;
            var label = _craft.GetComponentInChildren<TMP_Text>(true);
            label.color = theme.hazardInk;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Left;
            label.margin = new Vector4(14, 0, 0, 0);
            Text(_craft.transform, "공방 열기  >", 190, 0, 135, 46, 16, TextAlignmentOptions.Right).color = theme.hazardInk;
            for (int i = 0; i < Methods.Length; i++)
            {
                int method = (i + 1) % Methods.Length;
                var button = Control(transform, Methods[method], 20 + i * 57.5f, 417, 52.5f, 38, () =>
                {
                    if (method == 0 && _stock.Crafted == null) OpenWorkshop();
                    else _stock.SetProgram(method == 0 ? _stock.Crafted : ArraySortProgram.Preset((Algorithm)method));
                });
                button.GetComponentInChildren<TMP_Text>(true).fontSize = 16;
                _choices[method] = button;
            }
            Rule(473);
            _addA = Entry(20, topA, "A  ·  0", ItemType.A);
            _addB = Entry(194, topB, "B  ·  1", ItemType.B);
            _feed = Control(transform, "", 20, 537, 224, 42, Feed);
            _feedLabel = _feed.GetComponentInChildren<TMP_Text>(true);
            Control(transform, "비우기", 252, 537, 108, 42, ResetStock);
        }

        private Button Entry(float x, Sprite sprite, string label, ItemType type)
        {
            var button = Control(transform, label, x, 486, 166, 42, () => Receive(type));
            button.GetComponentInChildren<TMP_Text>(true).margin = new Vector4(39, 0, 0, 0);
            Paint(button.transform, "Item", 16, -2, 51, 46, Color.white).sprite = sprite;
            return button;
        }

        private void ResetStock()
        {
            _auto = false;
            _stock.Clear(null);
            Draw();
        }

        private void Receive(ItemType type)
        {
            if (_stock.IsFull || _stock.Playback.Busy) return;
            int id = ++_nextId;
            var item = new Item(-id, type, ItemShape.None, id, _context.Session.Simulation.Now, float.PositiveInfinity);
            _warehouse.TryAccept(item, _warehouse.Facing.Opposite());
        }

        private void Feed()
        {
            if (_auto) { _auto = false; return; }
            if (_stock.IsFull) ResetStock();
            for (int i = 0; i < Width; i++) _batch[i] = i % 2 == 0 ? ItemType.A : ItemType.B;
            for (int i = Width - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (_batch[i], _batch[j]) = (_batch[j], _batch[i]);
            }
            _delay = 0;
            _auto = true;
        }

        private void Draw()
        {
            var clock = _stock.Playback;
            var step = clock.Current;
            var items = _stock.GetDisplayOrder();
            // 제자리의 물품을 먼저 그리고 이동하는 물품이 그 위로 지나가도록 한다.
            int top = -1;
            for (int i = Width - 1; i >= 0; i--)
            {
                var pose = ArrayMotion.Pose(i, clock.Arrival(i), step, clock.Progress);
                _indices[i].color = pose.Marker ? theme.good : pose.Active ? theme.hazard : theme.muted;
                var box = _boxes[i];
                box.enabled = items[i] != null;
                if (!box.enabled) continue;
                box.sprite = items[i].Type == ItemType.A ? topA : topB;
                box.rectTransform.anchoredPosition = new Vector2(10 + pose.X, -68 - pose.Y);
                box.color = new Color(1, 1, 1, pose.Alpha);
                if (pose.Layer == 3) top = i;
            }
            if (top >= 0 && _boxes[top].transform.GetSiblingIndex() != transform.childCount - 1)
                _boxes[top].transform.SetAsLastSibling();

            var program = _stock.Program;
            if (_lastCount == _stock.Count && _lastMotion == step?.Kind && _lastProgram == program &&
                _lastComplete == clock.Complete && _lastBusy == clock.Busy && _lastAuto == _auto) return;
            _lastCount = _stock.Count;
            _lastProgram = program;
            _lastMotion = step?.Kind;
            _lastComplete = clock.Complete;
            _lastBusy = clock.Busy;
            _lastAuto = _auto;
            _count.text = $"{_stock.Count} / {Width}";
            _status.text = Status(clock, program);
            _status.color = clock.Complete ? theme.good : clock.Busy ? theme.hazard : theme.muted;
            bool sorting = step.HasValue;
            _craft.interactable = !clock.Busy && !_auto;
            for (int i = 0; i < _choices.Length; i++)
            {
                _choices[i].interactable = !clock.Busy && !_auto;
                Highlight(_choices[i].image, program != null && (int)program.Method == i);
            }
            _addA.interactable = _addB.interactable = !_auto && !_stock.IsFull && !clock.Busy;
            _feed.interactable = !sorting && !(_stock.IsFull && clock.Arriving);
            _feedLabel.text = _auto ? "입고 중지" : _stock.IsFull ? "다시 입고" : "연속 입고";
        }

        private static string Status(ArrayPlayback clock, ArraySortProgram program)
        {
            if (clock.Arriving) return "입고 중";
            if (program == null) return "정렬 알고리즘을 선택해 줘.";
            string name = Methods[(int)program.Method];
            string action = clock.Current?.Kind switch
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
            return $"{name}  ·  {action}";
        }

        private void OpenWorkshop()
        {
            if (_opening || !_context.Session.IsPlayground) return;
            _auto = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            _captureKeyboard = WebGLInput.captureAllKeyboardInput;
            WebGLInput.captureAllKeyboardInput = false;
            _opening = true;
            MosaicCraftOpen(Application.streamingAssetsPath + "/ArrayCraft/index.html");
#else
            _status.text = "정렬 공방은 웹 플레이그라운드에서 열 수 있어.";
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
                if (_context.Selection.Selected is not StorageFacility selected || selected.Container != _stock) return;
                if (!ArraySortProgram.TryParse(result, out var program))
                {
                    _status.text = "공방을 다시 열어 줘.";
                    return;
                }
                _stock.SetProgram(program);
                Draw();
                return;
            }
#endif
            if (_auto)
            {
                _delay -= Time.unscaledDeltaTime;
                if (_stock.IsFull) _auto = false;
                else if (!_stock.Playback.Busy && _delay <= 0)
                {
                    Receive(_batch[_stock.Count]);
                    _delay = ArrayPlayback.ArrivalSeconds + .10f;
                    if (_stock.IsFull) _auto = false;
                }
            }
            Draw();
        }

        private void OnDisable()
        {
            _auto = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_opening) return;
            MosaicCraftCancel();
            WebGLInput.captureAllKeyboardInput = _captureKeyboard;
            _opening = false;
#endif
        }
    }
}
