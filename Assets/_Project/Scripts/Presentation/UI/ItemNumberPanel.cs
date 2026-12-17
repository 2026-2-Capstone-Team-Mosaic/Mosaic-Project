using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>정비 중 물품별 번호를 직접 입력한다. 적용하기 전까지 변경은 이 창에만 남는다.</summary>
    public sealed class ItemNumberPanel : MonoBehaviour
    {
        private const string KeyA = "Mosaic.ItemNumber.A";
        private const string KeyB = "Mosaic.ItemNumber.B";
        private TMP_InputField _inputA, _inputB;
        private TMP_Text _hint;
        private Button _apply;
        private ViewContext _context;
        private UiTheme _theme;
        private TMP_FontAsset _font;
        private RectTransform _panel;
        private bool _focusPending;

        public static void Load(ItemFactory factory)
        {
            factory.TrySetNumbers(PlayerPrefs.GetInt(KeyA, factory.NumberA),
                PlayerPrefs.GetInt(KeyB, factory.NumberB));
        }

        public void Initialize(ViewContext context, UiTheme theme, TMP_FontAsset font, Sprite cargoA, Sprite cargoB)
        {
            _context = context;
            _theme = theme;
            _font = font;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var backdrop = Rect(root, "Backdrop", 0, 0, 0, 0);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            var shade = backdrop.gameObject.AddComponent<Image>();
            shade.color = theme.overlay;
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = shade;
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(Close);

            _panel = Rect(root, "Panel", 0, 0, 560, 412);
            _panel.gameObject.AddComponent<Image>().color = theme.panel;
            Label(_panel, "물품 번호 설정", 0, 157, 500, 30, theme.ink).fontStyle = FontStyles.Bold;
            _hint = Label(_panel, "물품별로 1~100 사이의 정수를 입력하세요.", 0, 113, 504, 20, theme.muted);
            _inputA = NumberField("물품 A", cargoA, 44);
            _inputB = NumberField("물품 B", cargoB, -44);

            var cancel = Control("Cancel", -124, -144, 236, 54, Close);
            Label(cancel.transform, "취소", 0, 0, 220, 22, theme.ink);
            _apply = Control("Apply", 124, -144, 236, 54, Apply);
            Tint(_apply, theme.hazard);
            Label(_apply.transform, "적용", 0, 0, 220, 22, theme.hazardInk).fontStyle = FontStyles.Bold;
        }

        private TMP_InputField NumberField(string caption, Sprite cargo, int y)
        {
            var image = Rect(_panel, "Cargo", -204, y, 98, 88).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.sprite = cargo;
            Label(_panel, caption, -98, y, 120, 23, _theme.ink);

            var box = Rect(_panel, caption, 124, y, 236, 62);
            var background = box.gameObject.AddComponent<Image>();
            background.color = _theme.panel2;
            var line = Rect(box, "Focus", 0, -30, 236, 2).gameObject.AddComponent<Image>();
            line.raycastTarget = false;
            line.color = _theme.rule;
            var viewport = Rect(box, "Viewport", 0, 0, 212, 52);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Label(viewport, "", 0, 0, 212, 30, _theme.ink);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = background;
            field.textViewport = viewport;
            field.textComponent = text;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.keyboardType = TouchScreenKeyboardType.NumberPad;
            field.characterValidation = TMP_InputField.CharacterValidation.Digit;
            field.characterLimit = 3;
            field.richText = false;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.customCaretColor = true;
            field.caretColor = _theme.hazard;
            field.selectionColor = new Color(0.27f, 0.55f, 1f, 0.5f);
            field.onSelect.AddListener(_ => line.color = _theme.hazard);
            field.onDeselect.AddListener(_ => line.color = _theme.rule);
            field.onValueChanged.AddListener(_ => Refresh());
            return field;
        }

        private void OnEnable()
        {
            _context.SetDialogOpen(true);
            var items = _context.Session.Context.Items;
            _inputA.SetTextWithoutNotify(items.NumberA.ToString());
            _inputB.SetTextWithoutNotify(items.NumberB.ToString());
            OnRectTransformDimensionsChange();
            Refresh();
            _focusPending = true;
        }

        private void OnDisable() => _context?.SetDialogOpen(false);

        private void OnRectTransformDimensionsChange()
        {
            if (!_panel) return;
            var bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Min(1f, bounds.width / 600f, bounds.height / 452f);
            _panel.localScale = new Vector3(scale, scale, 1f);
        }

        private void Update()
        {
            // 자식 입력칸이 활성화된 뒤 포커스를 주고, 창을 연 Enter는 적용에 쓰지 않는다.
            if (_focusPending)
            {
                _focusPending = false;
                _inputA.Select();
                _inputA.ActivateInputField();
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame) Close();
            else if (keyboard.tabKey.wasPressedThisFrame)
            {
                var next = _inputA.isFocused ? _inputB : _inputA;
                next.Select();
                next.ActivateInputField();
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                Apply();
        }

        private void Close() => gameObject.SetActive(false);

        private static bool Read(TMP_InputField field, out int number)
            => int.TryParse(field.text, out number) && Item.IsValidNumber(number);

        private void Apply()
        {
            if (!Read(_inputA, out int a) || !Read(_inputB, out int b)) return;
            if (!_context.Session.Context.Items.TrySetNumbers(a, b)) return;
            PlayerPrefs.SetInt(KeyA, a);
            PlayerPrefs.SetInt(KeyB, b);
            PlayerPrefs.Save();
            Close();
        }

        private void Refresh()
        {
            bool a = Read(_inputA, out _);
            bool b = Read(_inputB, out _);
            _apply.interactable = a && b;
            _hint.color = a && b ? _theme.muted : _theme.urgent;
            _inputA.textComponent.color = a ? _theme.ink : _theme.urgent;
            _inputB.textComponent.color = b ? _theme.ink : _theme.urgent;
        }

        private static void Tint(Button button, Color color)
        {
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            colors.fadeDuration = 0.06f;
            button.colors = colors;
        }

        private Button Control(string name, float x, float y, float width, float height,
            UnityEngine.Events.UnityAction click)
        {
            var rect = Rect(_panel, name, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            Tint(button, _theme.panel2);
            return button;
        }

        private TMP_Text Label(Transform parent, string value, float x, float y, float width, int size, Color color)
        {
            var text = Rect(parent, "Label", x, y, width, size * 1.5f).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
