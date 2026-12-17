using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>설비 인스펙터에서 선택한 출고구 한 곳의 주문을 표시한다.</summary>
    public sealed class OrderRailView : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private UiTheme theme;
        private readonly StringBuilder _sb = new StringBuilder();

        /// <param name="items">물건 목록(이름). 없으면 종류 글자로 표시.</param>
        public void Render(OutboundFacility outbound, float now, int cap, ItemCatalog items = null)
        {
            int count = outbound.Orders.Count;
            var accent = outbound.OutboundId == "B" ? UiColorRole.TypeB : UiColorRole.TypeA;
            _sb.Clear();
            _sb.Append($"<size=115%>{Paint("■", accent)} <b>출고구 {outbound.OutboundId}</b></size>    ");
            _sb.Append(Paint($"대기 주문 {count}/{cap}", count >= cap ? UiColorRole.Urgent : UiColorRole.Muted));
            if (count == 0)
                _sb.Append("\n\n").Append(Paint("대기 중인 주문이 없습니다.", UiColorRole.Muted));

            foreach (var order in outbound.Orders)
            {
                string name = items != null ? items.NameOf(order.ItemType) : order.ItemType.ToString();
                _sb.Append("\n\n").Append(ItemDot(order.ItemType)).Append($" <b>{name}");
                if (order.Kind == OrderKind.Shape) _sb.Append($" {order.RequiredShape}");
                _sb.Append($"  ×{order.Remaining}</b>    ");
                float left = Mathf.Max(0f, order.TimeLeft(now));
                _sb.Append(Paint($"{left:0}초", left <= 5f ? UiColorRole.Urgent : UiColorRole.Muted));
                _sb.Append("    <size=85%>").Append(UiText.Name(order.Kind)).Append("</size>");
            }

            var violation = outbound.LastViolation;
            if (violation != null)
            {
                _sb.AppendLine($"\n\n<b>마지막 순서 위반</b> ({UiText.Name(violation.Kind)})");
                _sb.AppendLine($"꺼낸 것: {violation.Picked.UnitLabel}  /  정답: {violation.Expected.UnitLabel}");
                _sb.Append(violation.Reason);
            }

            string content = _sb.ToString();
            if (text.text == content) return;
            text.text = content;
            // 텍스트가 패널에 상하로 늘어나므로 sizeDelta는 여백의 음수다.
            var panel = (RectTransform)transform;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, text.preferredHeight - text.rectTransform.sizeDelta.y);
        }

        // 물건 색 점. 같은 물건은 3D 상자·인스펙터와 같은 색.
        private string ItemDot(ItemType type)
            => theme == null ? "●" : $"<color={theme.ItemHex(type)}>●</color>";

        private string Paint(string s, UiColorRole role)
            => theme == null ? s : $"<color={theme.HexOf(role)}>{s}</color>";
    }
}
