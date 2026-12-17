using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>정비 중 물품별 번호를 선택한다. 적용하기 전까지 변경은 이 창에만 남는다.</summary>
    public sealed class ItemNumberPanel : MonoBehaviour
    {
        private const string KeyA = "Mosaic.ItemNumber.A";
        private const string KeyB = "Mosaic.ItemNumber.B";
        private readonly int[] _draft = new int[2];
        private readonly Button[] _tabs = new Button[2];
        private readonly TMP_Text[] _values = new TMP_Text[2];
        private readonly Button[] _cells = new Button[Item.MaxNumber];
        private readonly TMP_Text[] _digits = new TMP_Text[Item.MaxNumber];
        private ViewContext _context;
        private UiTheme _theme;
        private TMP_FontAsset _font;
        private RectTransform _panel;
        private int _active;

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

            _panel = Rect(root, "Panel", 0, 0, 712, 786);
            _panel.gameObject.AddComponent<Image>().color = theme.panel;
            Label(_panel, "물품 번호 설정", 0, 346, 640, 30, theme.ink).fontStyle = FontStyles.Bold;
            Label(_panel, "물품을 선택하고 1~100 중 번호를 지정하세요.", 0, 304, 640, 20, theme.muted);
            Tab(0, "물품 A", cargoA, -163);
            Tab(1, "물품 B", cargoB, 163);
            for (int i = 0; i < _cells.Length; i++)
            {
                int number = i + 1;
                var cell = Control(number.ToString(), (i % 10 - 4.5f) * 64, 145 - i / 10 * 46, 58, 40,
                    () => { _draft[_active] = number; Refresh(); });
                _cells[i] = cell;
                _digits[i] = Label(cell.transform, number.ToString(), 0, 0, 58, 21, theme.ink);
            }

            var cancel = Control("Cancel", -163, -339, 314, 54, Close);
            Label(cancel.transform, "취소", 0, 0, 280, 22, theme.ink);
            var apply = Control("Apply", 163, -339, 314, 54, Apply);
            Tint(apply, theme.hazard);
            Label(apply.transform, "적용", 0, 0, 280, 22, theme.hazardInk).fontStyle = FontStyles.Bold;
        }

        private void Tab(int index, string name, Sprite cargo, int x)
        {
            var tab = Control(name, x, 233, 314, 82, () => { _active = index; Refresh(); });
            _tabs[index] = tab;
            var image = Rect(tab.transform, "Cargo", -109, 0, 98, 88).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.sprite = cargo;
            Label(tab.transform, name, -22, 0, 96, 22, _theme.ink);
            _values[index] = Label(tab.transform, "", 91, 0, 106, 30, _theme.ink);
            _values[index].fontStyle = FontStyles.Bold;
        }

        private void OnEnable()
        {
            _context.SetDialogOpen(true);
            EventSystem.current?.SetSelectedGameObject(null);
            var items = _context.Session.Context.Items;
            _draft[0] = items.NumberA;
            _draft[1] = items.NumberB;
            _active = 0;
            OnRectTransformDimensionsChange();
            Refresh();
        }

        private void OnDisable() => _context?.SetDialogOpen(false);

        private void OnRectTransformDimensionsChange()
        {
            if (!_panel) return;
            var bounds = ((RectTransform)transform).rect;
            float scale = Mathf.Min(1f, bounds.width / 750f, bounds.height / 820f);
            _panel.localScale = new Vector3(scale, scale, 1f);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }

        private void Close() => gameObject.SetActive(false);

        private void Apply()
        {
            if (!_context.Session.Context.Items.TrySetNumbers(_draft[0], _draft[1])) return;
            PlayerPrefs.SetInt(KeyA, _draft[0]);
            PlayerPrefs.SetInt(KeyB, _draft[1]);
            PlayerPrefs.Save();
            Close();
        }

        private void Refresh()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool active = i == _active;
                Tint(_tabs[i], active ? Color.Lerp(_theme.panel, _theme.hazard, 0.18f) : _theme.panel2);
                _values[i].text = "#" + _draft[i];
                _values[i].color = active ? _theme.hazard : _theme.ink;
            }
            for (int i = 0; i < _cells.Length; i++)
            {
                bool selected = i + 1 == _draft[_active];
                Tint(_cells[i], selected ? _theme.hazard : _theme.panel2);
                _digits[i].color = selected ? _theme.hazardInk : _theme.ink;
            }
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
