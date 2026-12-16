using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 버튼을 테마 모양으로: 주요(노랑) / 보통(짙은 칸 + 테두리). 마우스 올림·누름·비활성 색도 테마에서 계산한다.
    /// 툴바처럼 "고른 버튼"을 표시해야 하면 SetSelected(true) → 불투명한 노란 배경 + 짙은 글자.
    /// </summary>
    /// <remarks>
    /// Button의 색 전환(ColorBlock)은 Image 색에 곱해지는 방식이라, Image는 흰색으로 두고 실제 색은 ColorBlock에 넣는다.
    /// </remarks>
    [ExecuteAlways]
    [RequireComponent(typeof(Button))]
    [RequireComponent(typeof(Outline))]   // 테두리(OnValidate 안에서 AddComponent 하면 경고가 나서 미리 붙임)
    public sealed class ThemedButton : MonoBehaviour
    {
        public enum Style { Secondary, Primary, Toolbar }

        [SerializeField] private UiTheme theme;
        [SerializeField] private Style style = Style.Secondary;

        private bool _selected;

        private void OnEnable()
        {
            UiTheme.Changed += Apply;
            Apply();
        }

        private void OnDisable() => UiTheme.Changed -= Apply;

        private void OnValidate() => Apply();

        /// <summary>주요/보통 바꾸기(예: 게임 오버면 "운영 다시"가 주요 버튼).</summary>
        public void SetStyle(Style newStyle)
        {
            if (style == newStyle) return;
            style = newStyle;
            Apply();
        }

        /// <summary>고른 상태 표시(툴바의 현재 도구 등).</summary>
        public void SetSelected(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            Apply();
        }

        public void Apply()
        {
            if (theme == null) return;
            var button = GetComponent<Button>();
            bool primary = style == Style.Primary || _selected;
            var baseColor = primary ? theme.hazard : theme.panel2;
            bool tool = style == Style.Toolbar;
            if (tool) baseColor = _selected ? new Color(1f, 0.75f, 0.2f, 0.32f) : Color.clear;

            if (button.targetGraphic != null) button.targetGraphic.color = Color.white;
            var colors = button.colors;
            colors.normalColor = baseColor;
            colors.selectedColor = baseColor;
            colors.highlightedColor = Color.Lerp(baseColor, Color.white, primary ? 0.15f : 0.08f);
            colors.pressedColor = Color.Lerp(baseColor, Color.black, 0.2f);
            var disabled = baseColor;
            disabled.a = tool ? 0f : 0.45f;
            colors.disabledColor = disabled;
            colors.colorMultiplier = 1f;
            button.colors = colors;

            // 테두리: 보통 버튼은 테마 테두리, 고르면 노랗고 굵게. 주요 버튼은 테두리 없음.
            var outline = GetComponent<Outline>();
            float w = _selected ? theme.selectedBorderWidth : theme.borderWidth;
            outline.effectColor = _selected ? theme.hazard : theme.rule;
            outline.effectDistance = new Vector2(w, -w);
            outline.enabled = tool ? _selected : !primary || _selected;

            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                label.color = primary && !tool ? theme.hazardInk : theme.ink;
        }
    }
}
