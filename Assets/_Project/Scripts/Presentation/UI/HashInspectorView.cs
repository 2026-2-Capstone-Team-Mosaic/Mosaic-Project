using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>정비 때만 시험 경로를 재생하고 운영 중에는 실제 통과 중인 물품을 그린다.</summary>
    public sealed class HashInspectorView : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private UiTheme theme;
        [SerializeField] private Button closeButton;
        [Tooltip("무채색 상자. 물건 색을 곱해 입힌다")]
        [SerializeField] private Sprite cargo;
        [SerializeField] private Sprite[] frames, gates; // Up, Right, Down, Left

        private static readonly ItemType[] Types = (ItemType[])System.Enum.GetValues(typeof(ItemType));
        private static readonly string[] Names = { "왼쪽", "직진", "오른쪽" };
        private static readonly Vector2[] Axis =
            { new(-70, 40), new(70, 40), new(70, -40), new(-70, -40) };
        private static readonly Vector2 Center = new(190, -206);
        private static readonly Color ControlColor = new(0.21f, 0.26f, 0.32f);
        private static readonly Color Accent = new(0.73f, 0.61f, 1f);
        private readonly Button[] _divisors = new Button[3];
        private readonly Button[] _samples = new Button[3];
        private readonly Image[] _ports = new Image[4];
        private readonly Image[] _dashes = new Image[20];
        private readonly TMP_Text[] _lines = new TMP_Text[4];
        private readonly Image[] _icons = new Image[System.Math.Max(Types.Length, 4)];
        private TMP_Text _status, _formula, _header, _toggle;
        private Image _frame, _gate, _cargo;
        private RectTransform _preview;
        private ViewContext _ctx;
        private HashSorterFacility _hash;
        private bool _details, _dirty;
        private int _sample;
        private float _start;
        private (Direction facing, int divisor, int number, int total, bool edit, bool moving, bool blocked) _last;

        public void Show(ViewContext context, HashSorterFacility hash)
        {
            _ctx = context;
            _hash = hash;
            if (_frame == null) Build();
            gameObject.SetActive(true);
            _details = false;
            _sample = 0;
            _start = Time.unscaledTime;
            _dirty = true;
            OnRectTransformDimensionsChange();
            LateUpdate();
        }

        private void OnRectTransformDimensionsChange()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (!canvas) return;
            float height = ((RectTransform)canvas.rootCanvas.transform).rect.height;
            float scale = Mathf.Clamp01((height - 180f) / 792f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        private bool Editing => _ctx.Session.Flow.CurrentId == GamePhaseId.Build;

        private void Build()
        {
            closeButton.onClick.AddListener(() => _ctx.Selection.Clear());
            Text(transform, "<color=#BB9CFF>#</color>  해시 분류기", 20, 10, 210, 40, 24).fontStyle = FontStyles.Bold;
            _status = Text(transform, "", 224, 10, 94, 40, 16, TextAlignmentOptions.Right);
            Rule(59);
            _frame = Paint(transform, "Sorter", 10, 64, 360, 280, Color.white);
            for (int i = 0; i < _dashes.Length; i++)
                _dashes[i] = Paint(transform, "Path", 0, 0, 6, 2.5f, Color.white);
            _cargo = Paint(transform, "Cargo", 0, 0, 100, 90, Color.white);
            _gate = Paint(transform, "Scanner", 10, 64, 360, 280, Color.white);
            for (int i = 0; i < _ports.Length; i++)
            {
                float w = i == 3 ? 46 : 28;
                _ports[i] = Paint(transform, "Port", 0, 0, w, 28, ControlColor);
                Text(_ports[i].transform, i == 3 ? "입력" : i.ToString(), 0, 0, w, 28, 16, TextAlignmentOptions.Center);
            }
            Rule(345);
            Text(transform, "Hash", 20, 357, 140, 40, 19);
            for (int i = 0; i < 3; i++)
            {
                int value = i + 1;
                _divisors[i] = Control(transform, value.ToString(), 180 + i * 62, 359, 56, 38, () =>
                {
                    if (Editing && _hash.SetDivisor(value)) _start = Time.unscaledTime;
                });
            }
            Paint(transform, "Calculation", 20, 410, 340, 58, theme.panel2);
            _formula = Text(transform, "", 20, 410, 340, 58, 26, TextAlignmentOptions.Center);
            _formula.fontStyle = FontStyles.Bold;
            _header = Text(transform, "", 20, 468, 340, 40, 16);
            _header.color = theme.muted;
            Rule(508);
            for (int i = 0; i < _lines.Length; i++)
            {
                var row = Text(transform, "", 20, 0, 340, 48, 17);
                var rule = Paint(row.transform, "Rule", 0, 0, 340, 1, theme.rule);
                rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = Vector2.zero;
                _lines[i] = row;
            }
            for (int i = 0; i < _icons.Length; i++)
            {
                var icon = Paint(transform, "Item", 0, 0, 60, 58, Color.white);
                icon.preserveAspect = true;
                icon.rectTransform.pivot = new Vector2(.5f, .5f);
                _icons[i] = icon;
            }
            _preview = Rect(transform, "Preview", 20, 664, 340, 40);
            Text(_preview, "시험 번호", 0, 0, 130, 40, 16).color = theme.muted;
            for (int i = 0; i < 3; i++)
            {
                int number = i;
                _samples[i] = Control(_preview, number.ToString(), 160 + 62 * i, 2, 56, 36, () =>
                {
                    _sample = number;
                    _start = Time.unscaledTime;
                });
            }
            _toggle = Control(transform, "", 20, 730, 340, 42, () =>
            {
                _details = !_details;
                _dirty = true;
            }).GetComponentInChildren<TMP_Text>(true);
        }

        private void LateUpdate()
        {
            if (_hash == null) return;
            bool edit = Editing;
            var transit = _hash.Transits.Count == 0 ? null : _hash.Transits[0];
            bool moving = transit != null;
            int number = edit ? _sample : moving ? transit.Item.Number :
                _hash.Total > 0 ? _hash.Recent[0].Number : -1;
            int output = number < 0 ? -1 : _hash.OutputIndex(number);
            var state = (_hash.Facing, _hash.Divisor, number, _hash.Total, edit, moving, _hash.Blocked);
            if (_dirty || !_last.Equals(state))
            {
                _last = state;
                _dirty = false;
                Refresh(number, output, edit, moving);
            }

            float progress = edit ? Mathf.Repeat(Time.unscaledTime - _start, 3f) / 2.6f : transit?.Progress ?? 0f;
            _cargo.enabled = moving || edit && progress <= 1f;
            if (!_cargo.enabled) return;
            const float turn = HashSorterFacility.TurnProgress;
            var point = progress < turn
                ? Vector2.Lerp(Port(3, 1.58f), Center, progress / turn)
                : Vector2.Lerp(Center, Port(output, 1.3f), (progress - turn) / (1f - turn));
            _cargo.rectTransform.anchoredPosition = point + new Vector2(-50, 55);
            bool inFront = progress < 0.28f && Axis[(int)_hash.Facing].y > 0;
            if (inFront != (_cargo.transform.GetSiblingIndex() > _gate.transform.GetSiblingIndex()))
                _cargo.transform.SetSiblingIndex(_gate.transform.GetSiblingIndex());
        }

        private Vector2 Port(int index, float length)
        {
            Direction side = index == 3 ? _hash.Facing.Opposite() : _hash.OutputSide(index);
            return Center + Axis[(int)side] * length;
        }

        private void Refresh(int number, int output, bool edit, bool moving)
        {
            int divisor = _hash.Divisor;
            _frame.sprite = frames[(int)_hash.Facing];
            _gate.sprite = gates[(int)_hash.Facing];
            _status.text = edit ? "미리보기" : _hash.Blocked ? "출력 막힘" : moving ? "분류 중" : "대기 중";
            _status.color = edit ? Accent : _hash.Blocked ? theme.urgent : moving ? theme.good : theme.muted;
            // 물건 번호 = 물건 종류. 상자·선·숫자를 그 물건 색으로.
            var color = number >= 0 ? theme.ItemColor((ItemType)number) : Accent;
            _cargo.sprite = cargo;
            _cargo.color = color;
            for (int i = 0; i < 3; i++)
            {
                _divisors[i].interactable = edit;
                Highlight(_divisors[i].image, i + 1 == divisor);
                Highlight(_samples[i].image, i == number);
            }
            for (int i = 0; i < _ports.Length; i++)
            {
                var rect = _ports[i].rectTransform;
                rect.anchoredPosition = Port(i, i == 3 ? 1.96f : 1.76f) + new Vector2(-rect.sizeDelta.x / 2f, 14);
                Highlight(_ports[i], i == output, i != 3 && i >= divisor);
            }
            for (int i = 0; i < _dashes.Length; i++)
            {
                var dash = _dashes[i];
                dash.enabled = output >= 0;
                if (!dash.enabled) continue;
                var delta = i < 11 ? Port(3, 1.52f) - Center : Port(output, 1.29f) - Center;
                float ratio = i < 11 ? (i + .5f) / 11 : (i - 10.5f) / 9;
                dash.rectTransform.anchoredPosition = Center + delta * ratio + new Vector2(-3, 1.25f);
                dash.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                dash.color = color;
            }
            _formula.text = number < 0 ? $"—  %  {divisor}  =  —" :
                $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{number}</color>  %  {divisor}  =  <color=#F3BF25>{output}</color>";
            _toggle.text = _details ? "요약 보기" : "분류 기록 보기";
            _preview.gameObject.SetActive(edit && !_details);
            _header.text = _details ? "물품<pos=75>계산<pos=278>출력" : "출력<pos=200>해당 품목";
            RefreshRows(output, edit);
        }

        private void RefreshRows(int output, bool edit)
        {
            // 요약은 출력별로 묶고, 기록은 통과 순서대로 같은 상자 이미지를 재사용한다.
            float height = edit || _details ? 49 : 65;
            int used = 0;
            for (int i = 0; i < _lines.Length; i++)
            {
                var row = _lines[i];
                bool visible = _details || i < HashSorterFacility.OutputCount;
                row.gameObject.SetActive(visible);
                if (!visible) continue;
                float y = 509 + height * i;
                row.rectTransform.anchoredPosition = new Vector2(20, -y);
                row.rectTransform.sizeDelta = new Vector2(340, height - 1);
                row.color = theme.ink;
                if (_details)
                {
                    if (i < _hash.Recent.Count)
                    {
                        var pass = _hash.Recent[i];
                        ShowItem(_icons[used++], pass.Type, 36, y + height / 2, 48);
                        row.text = $"<pos=75>{pass.Number} % {pass.Divisor} = {pass.Output}<pos=278>{Names[pass.Output]}";
                    }
                    else row.text = i == 0 ? "아직 통과한 물품이 없어." : "";
                    continue;
                }

                int count = 0;
                foreach (var type in Types)
                    if (_hash.OutputIndex((int)type) == i) count++;

                float width = edit ? 48 : 60;
                float x = 250 - (count - 1) * width / 2;
                foreach (var type in Types)
                {
                    if (_hash.OutputIndex((int)type) != i) continue;
                    ShowItem(_icons[used++], type, x, y + height / 2, width);
                    x += width;
                }
                string placeholder = i >= _hash.Divisor ? "<pos=206>비활성" : count == 0 ? "<pos=221>—" : "";
                row.text = $"{i}   {Names[i]}{placeholder}";
                row.color = i == output ? theme.hazard : i >= _hash.Divisor ? theme.muted : theme.ink;
            }
            for (int i = used; i < _icons.Length; i++) _icons[i].enabled = false;
        }

        private void ShowItem(Image icon, ItemType type, float x, float y, float width)
        {
            icon.enabled = true;
            icon.sprite = cargo;
            icon.color = theme.ItemColor(type);
            icon.rectTransform.sizeDelta = new Vector2(width, width - 2);
            icon.rectTransform.anchoredPosition = new Vector2(x, -y);
        }

        private void Highlight(Image image, bool selected, bool dim = false)
        {
            image.color = selected ? theme.hazard : dim ? theme.panel2 : ControlColor;
            image.GetComponentInChildren<TMP_Text>(true).color = selected ? theme.hazardInk : dim ? theme.muted : theme.ink;
        }

        private void Rule(float y) => Paint(transform, "Rule", 20, y, 340, 1, theme.rule);

        private Button Control(Transform parent, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction click)
        {
            var image = Paint(parent, "Control", x, y, w, h, ControlColor);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Text(image.transform, label, 0, 0, w, h, 18, TextAlignmentOptions.Center);
            return button;
        }

        private TMP_Text Text(Transform parent, string text, float x, float y, float w, float h, float size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = theme.ink;
            label.raycastTarget = false;
            label.alignment = alignment;
            label.text = text;
            return label;
        }

        private static Image Paint(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
