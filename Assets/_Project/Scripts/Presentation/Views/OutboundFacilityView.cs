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
        private Renderer _body;

        // 이름은 안 바뀌니까 한 번만.
        protected override void OnBind()
        {
            if (RotatingPart != null) _body = RotatingPart.GetComponent<Renderer>();
            if (nameText != null && Model is OutboundFacility o) nameText.text = o.OutboundId;
        }

        // 화면에서 위로 떠 있는 출고구 이름은 바닥의 다른 칸과 겹칠 수 있다.
        internal float HitDistance(Ray ray)
        {
            float nearest = _body != null && _body.bounds.IntersectRay(ray, out float distance)
                ? distance : float.PositiveInfinity;
            nearest = Mathf.Min(nearest, LabelDistance(nameText, ray));
            return Mathf.Min(nearest, LabelDistance(ordersText, ray));
        }

        private static float LabelDistance(TMP_Text label, Ray ray)
        {
            if (label == null || !label.isActiveAndEnabled || string.IsNullOrEmpty(label.text))
                return float.PositiveInfinity;
            var t = label.transform;
            var plane = new Plane(t.forward, t.position);
            if (!plane.Raycast(ray, out float distance)) return float.PositiveInfinity;
            // 이름표의 넓은 빈 여백을 클릭해도 옆 설비를 선택할 수 있도록 실제 글자만 검사한다.
            var point = t.InverseTransformPoint(ray.GetPoint(distance));
            var bounds = label.textBounds;
            point.z = bounds.center.z;
            return bounds.Contains(point) ? distance : float.PositiveInfinity;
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
