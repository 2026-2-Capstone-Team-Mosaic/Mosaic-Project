using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 이 오브젝트의 Image·글자(Graphic) 색을 테마 역할 색으로 칠한다. 에디터에서도 바로 보인다(ExecuteAlways).
    /// 테두리를 켜면 같은 오브젝트의 Outline 효과를 테마 테두리색으로 칠한다(웹의 1px border). Outline은 미리 붙여 둘 것.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    public sealed class ThemedGraphic : MonoBehaviour
    {
        [SerializeField] private UiTheme theme;
        [SerializeField] private UiColorRole role = UiColorRole.Panel;
        [Tooltip("1보다 작으면 역할 색을 그만큼 투명하게")]
        [SerializeField, Range(0f, 1f)] private float alpha = 1f;
        [Tooltip("테마 테두리색 Outline을 두를지")]
        [SerializeField] private bool border;

        internal UiTheme Theme => theme;
        public UiColorRole Role => role;

        private void OnEnable()
        {
            UiTheme.Changed += Apply;
            Apply();
        }

        private void OnDisable() => UiTheme.Changed -= Apply;

        private void OnValidate() => Apply();

        /// <summary>코드에서 역할을 바꿀 때(예: 경고 글자).</summary>
        public void SetRole(UiColorRole newRole)
        {
            role = newRole;
            Apply();
        }

        public void Apply()
        {
            if (theme == null) return;
            var graphic = GetComponent<Graphic>();
            if (graphic != null)
            {
                var c = theme.Get(role);
                c.a *= alpha;
                graphic.color = c;
            }

            var outline = GetComponent<Outline>();
            if (border && outline != null)
            {
                outline.effectColor = theme.rule;
                outline.effectDistance = new Vector2(theme.borderWidth, -theme.borderWidth);
                outline.enabled = true;
            }
            else if (outline != null) outline.enabled = false;
        }
    }
}
