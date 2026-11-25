using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>출고구: 이름(A/B), 대기 주문 수, 꺼내는 중 표시.</summary>
    public sealed class OutboundFacilityView : FacilityView
    {
        [Tooltip("출고구 이름 글자(A/B)")]
        [SerializeField] private TMP_Text nameText;
        [Tooltip("\"주문 3\" 글자")]
        [SerializeField] private TMP_Text ordersText;
        [Tooltip("꺼내는 중일 때만 켜지는 오브젝트 (예: 위에서 빙글 도는 작은 큐브)")]
        [SerializeField] private GameObject busyIndicator;

        // 이름은 안 바뀌니까 한 번만.
        protected override void OnBind()
        {
            if (nameText != null && Model is OutboundFacility o) nameText.text = o.OutboundId;
        }

        protected override void Render()
        {
            if (!(Model is OutboundFacility outbound)) return;
            if (ordersText != null) ordersText.text = outbound.Orders.Count > 0 ? $"주문 {outbound.Orders.Count}" : "";
            // 상태가 바뀔 때만 SetActive (매 프레임 부르면 불필요한 비용)
            if (busyIndicator != null && busyIndicator.activeSelf != outbound.IsBusy) busyIndicator.SetActive(outbound.IsBusy);
        }
    }
}
