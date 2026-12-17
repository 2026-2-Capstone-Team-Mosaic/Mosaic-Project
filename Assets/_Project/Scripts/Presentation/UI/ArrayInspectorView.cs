using System.Collections;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>플레이그라운드의 배열 창고. 시험 물품은 창고 재고와 분리한다.</summary>
    public sealed class ArrayInspectorView : FacilityInspectorPanel
    {
        [SerializeField] private Sprite rear, front;
        private const int Width = ArraySortProgram.Width;
        private const int SlotCount = 30;
        private readonly Image[] _boxes = new Image[Width];
        private readonly TMP_Text[] _indices = new TMP_Text[Width];
        private readonly Button[] _tiles = new Button[SlotCount];
        private readonly TMP_Text[] _numbers = new TMP_Text[SlotCount];
        private readonly Item[] _shown = new Item[SlotCount];
        private BasicContainer _stock;
        private ViewContext _context;
        private TMP_Text _count, _range, _info, _edit;
        private Button _prev, _next, _trial, _live, _clear;
        private int _page;
        private int[] _sample;
        private Coroutine _run;
        private bool _opening;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftOpen(string url);
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string MosaicCraftRead();
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void MosaicCraftCancel();
        private bool _captureKeyboard;
#endif

        public void Show(ViewContext context, BasicContainer array)
        {
            if (!context.Session.IsPlayground) return;
            _context = context;
            _stock = array;
            if (_count == null) Build();
            gameObject.SetActive(true);
            OnRectTransformDimensionsChange();
            ShowStock();
        }

        private void Build()
        {
            closeButton.onClick.AddListener(() => _context.Selection.Clear());
            Text(transform, "<color=#7FD7CF>[ ]</color>  배열 창고", 20, 10, 200, 40, 24).fontStyle = FontStyles.Bold;
            _count = Text(transform, "", 218, 10, 100, 40, 16, TextAlignmentOptions.Right);
            _count.color = theme.muted;
            Rule(59);
            Paint(transform, "Rear", 10, 68, 360, 232, Color.white).sprite = rear;
            // 선반과 같은 투영 간격. 뒤에 있는 칸부터 그린다.
            for (int i = Width - 1; i >= 0; i--)
            {
                float x = 190 + (i - 2.5f) * 47, y = 210 - (i - 2.5f) * 19;
                _boxes[i] = Paint(transform, "Cargo", x - 43, y - 57.5f, 86, 77, Color.white);
                _indices[i] = Text(transform, "", x + 11, y + 26, 38, 22, 15, TextAlignmentOptions.Center);
            }
            Paint(transform, "Front", 10, 68, 360, 232, Color.white).sprite = front;
            Rule(309);
            _prev = Control(transform, "<", 20, 319, 41, 34, () => Page(_page - 1));
            _next = Control(transform, ">", 319, 319, 41, 34, () => Page(_page + 1));
            _range = Text(transform, "", 65, 316, 250, 40, 18, TextAlignmentOptions.Center);
            for (int i = 0; i < SlotCount; i++)
            {
                int group = i / Width;
                var tile = Control(transform, i.ToString(), 20 + i % Width * 57.5f, 363 + group * 46,
                    52.5f, 40, () => Page(group));
                _tiles[i] = tile;
                _numbers[i] = tile.GetComponentInChildren<TMP_Text>(true);
                _numbers[i].fontSize = 16;
            }
            Rule(609);
            var craft = Control(transform, "정렬 알고리즘", 20, 628, 340, 50, OpenWorkshop);
            craft.image.color = theme.hazard;
            var label = craft.GetComponentInChildren<TMP_Text>(true);
            label.color = theme.hazardInk;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Left;
            label.margin = new Vector4(16, 0, 0, 0);
            _edit = Text(craft.transform, "+", 284, 0, 56, 50, 24, TextAlignmentOptions.Center);
            _edit.color = theme.hazardInk;
            _info = Text(transform, "", 20, 678, 340, 48, 16);
            _info.color = theme.muted;
            _trial = Control(transform, "", 20, 727, 108, 44, StartTrial);
            _live = Control(transform, "재고 보기", 136, 727, 108, 44, ShowStock);
            _clear = Control(transform, "해제", 252, 727, 108, 44, () => { _stock.SetProgram(null); ShowStock(); });
        }

        private void Page(int page)
        {
            StopTrial();
            _page = Mathf.Clamp(page, 0, (SlotCount - 1) / Width);
            Draw();
        }

        private void ShowStock()
        {
            _sample = null;
            Page(0);
        }

        private void StopTrial()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
        }

        private void StartTrial()
        {
            StopTrial();
            _sample = _sample != null && _sample[0] == 1 && _stock.Program == null
                ? new[] { 0, 1, 1, 0, 0, 1 } : new[] { 1, 0, 1, 1, 0, 0 };
            _page = 0;
            if (_stock.Program != null) _run = StartCoroutine(Replay(_stock.Program));
            Draw();
        }

        private IEnumerator Replay(ArraySortProgram program)
        {
            yield return new WaitForSecondsRealtime(.45f);
            var wait = new WaitForSecondsRealtime(Mathf.Min(.43f, 9f / program.Comparisons));
            foreach (var step in program.Run(_sample))
            {
                Draw(step.Left, step.Right);
                yield return wait;
            }
            _run = null;
            Draw();
        }

        private void Draw(int left = -1, int right = -1)
        {
            var items = _stock.GetDisplayOrder();
            bool trial = _sample != null;
            _count.text = trial ? "시험 물품" : $"{_stock.Count} / {_stock.Capacity}";
            _range.text = $"인덱스   <color=#F3BF25>{_page * Width} - {_page * Width + Width - 1}</color>";
            _prev.interactable = _page > 0;
            _next.interactable = (_page + 1) * Width < SlotCount;
            for (int i = 0; i < SlotCount; i++)
            {
                _shown[i] = i < items.Count ? items[i] : null;
                int number = trial ? (i < Width ? _sample[i] : -1) : (_shown[i]?.Number ?? -1);
                bool selected = i / Width == _page, comparing = i == left || i == right;
                _tiles[i].image.color = comparing ? theme.hazard :
                    number == 0 ? new Color(.10f, .18f, .31f) : number == 1 ? new Color(.27f, .17f, .10f) :
                    selected ? ControlColor : theme.panel2;
                _numbers[i].color = comparing ? theme.hazardInk :
                    number == 0 ? new Color(.53f, .73f, 1) : number == 1 ? new Color(1, .71f, .45f) :
                    selected ? theme.ink : theme.muted;
                if (!selected) continue;
                int k = i % Width;
                _indices[k].text = i.ToString();
                _indices[k].color = comparing ? theme.hazard : theme.muted;
                _boxes[k].enabled = number >= 0;
                _boxes[k].sprite = number == 0 ? topA : topB;
            }
            var program = _stock.Program;
            _edit.text = program == null ? "+" : ">";
            _info.text = program == null ? "설정된 알고리즘이 없어." :
                $"{(program.Descending ? "내림차순" : "오름차순")}  ·  비교 {program.Comparisons}개" +
                (_run != null ? "  ·  시험 중" : "");
            _live.gameObject.SetActive(trial);
            _clear.gameObject.SetActive(program != null);
            float width = trial && program != null ? 108 : trial || program != null ? 166 : 340;
            FitButton(_trial, 20, width).text = program != null ? "시험 정렬" : trial ? "물품 바꾸기" : "시험 물품 보기";
            if (trial) FitButton(_live, 28 + width, width);
            if (program != null) FitButton(_clear, 360 - width, width);
        }

        private static TMP_Text FitButton(Button button, float x, float width)
        {
            var rect = button.image.rectTransform;
            rect.anchoredPosition = new Vector2(x, -727);
            rect.sizeDelta = new Vector2(width, 44);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.rectTransform.sizeDelta = rect.sizeDelta;
            return label;
        }

        private void OpenWorkshop()
        {
            if (_opening || !_context.Session.IsPlayground) return;
            StopTrial();
            Draw();
#if UNITY_WEBGL && !UNITY_EDITOR
            _captureKeyboard = WebGLInput.captureAllKeyboardInput;
            WebGLInput.captureAllKeyboardInput = false;
            _opening = true;
            MosaicCraftOpen(Application.streamingAssetsPath + "/ArrayCraft/index.html");
#else
            _info.text = "정렬 공방은 웹 플레이그라운드에서 열 수 있어.";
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
                    _info.text = "공방을 다시 열어 줘.";
                    return;
                }
                _stock.SetProgram(program);
                StartTrial();
                return;
            }
#endif
            if (_sample != null) return;
            var items = _stock.GetDisplayOrder();
            for (int i = 0; i < items.Count && i < SlotCount; i++)
                if (_shown[i] != items[i]) { Draw(); break; }
        }

        private void OnDisable()
        {
            StopTrial();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_opening) return;
            MosaicCraftCancel();
            WebGLInput.captureAllKeyboardInput = _captureKeyboard;
            _opening = false;
#endif
        }
    }
}
