using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 물건 하나의 그림. 풀에서 재사용되므로 Show에서 모든 표시를 다시 세팅한다.
    /// 프리팹 예: 작은 Cube(body) + 살짝 큰 납작 Cylinder(outline, 유통기한 색) +
    ///            위에 눕힌 SpriteRenderer(shapeBadge) + 월드 TextMeshPro(label, "A12").
    /// </summary>
    /// <remarks>
    /// 이 컴포넌트는 Item을 "들고 있지만" 따라다니지는 않는다. 위치는 TransportFacilityView가 매 프레임 정해 준다.
    /// 그래서 창고·출고구로 들어간 물건은 화면에서 사라진다(창고는 개수만 표시).
    /// </remarks>
    public sealed class ItemView : MonoBehaviour
    {
        [Tooltip("몸통. 물건 종류(A/B) 색")]
        [SerializeField] private Renderer body;
        [Tooltip("테두리. 유통기한 길이 색(짧을수록 진한 빨강)")]
        [SerializeField] private Renderer outline;
        [SerializeField] private SpriteRenderer shapeBadge; // 스프라이트는 3D 씬에서도 쓸 수 있다(위를 보게 눕혀 둠)
        [SerializeField] private TMP_Text label;

        /// <summary>지금 그리고 있는 물건. 풀에 들어가 있으면 null.</summary>
        public Item Item { get; private set; }

        /// <summary>
        /// 풀에서 꺼낼 때 부른다. 이전에 다른 물건을 그리던 오브젝트일 수 있으니 색·글자·배지를 전부 다시 세팅.
        /// </summary>
        /// <param name="showShape">모양 배지를 보일지. 그날 설정(DaySettings.ShowShapes)에 따름.</param>
        /// <param name="showLifetime">유통기한 테두리를 보일지. 유통기한 없는 날(DaySettings.HasLifetimes가 false)은 숨김.</param>
        public void Show(Item item, ItemVisualStyle style, bool showShape, bool showLifetime = true)
        {
            Item = item;
            gameObject.SetActive(true);

            if (style != null)
            {
                RendererTint.SetColor(body, style.GetBodyColor(item.Type));
                if (outline != null)
                {
                    outline.enabled = showLifetime;
                    if (showLifetime) RendererTint.SetColor(outline, style.GetOutlineColor(item.Lifetime));
                }
                if (shapeBadge != null)
                {
                    shapeBadge.sprite = style.GetShapeSprite(item.Shape);
                    shapeBadge.enabled = showShape && shapeBadge.sprite != null;
                }
            }
            if (label != null) label.text = item.Label;
        }

        /// <summary>풀에 돌려줄 때. 끄기만 하고 파괴하지 않는다.</summary>
        public void Hide()
        {
            Item = null;
            gameObject.SetActive(false);
        }
    }
}
