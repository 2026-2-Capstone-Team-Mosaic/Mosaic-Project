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
        [Tooltip("닫힌 출고구(OpenDay 전) 몸체 밝기 배율")]
        [SerializeField, Range(0f, 1f)] private float closedBrightness = 0.45f;
        private Renderer _body;
        private bool? _shownOpen;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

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
            ShowOpen(outbound.IsOpen);
            if (!outbound.IsOpen) return;
            if (ordersText != null) ordersText.text = outbound.Orders.Count > 0 ? $"주문 {outbound.Orders.Count}" : "";
            // 상태가 바뀔 때만 SetActive (매 프레임 부르면 불필요한 비용)
            if (busyIndicator != null && busyIndicator.activeSelf != outbound.IsBusy) busyIndicator.SetActive(outbound.IsBusy);
        }

        // 닫힌 출고구: 이름·주문 글자를 숨기고 몸체를 어둡게. "닫힘" 같은 글자는 쓰지 않는다(셔터가 내려가 있다).
        private void ShowOpen(bool open)
        {
            if (_shownOpen == open) return;
            _shownOpen = open;
            if (nameText != null) nameText.gameObject.SetActive(open);
            if (ordersText != null) ordersText.gameObject.SetActive(open);
            if (busyIndicator != null && !open) busyIndicator.SetActive(false);
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is MeshRenderer == false && r is SkinnedMeshRenderer == false) continue;
                if (r.GetComponent<TMP_Text>() != null) continue;
                if (open) { r.SetPropertyBlock(null); continue; }
                var mat = r.sharedMaterial;
                if (mat == null) continue;
                var c = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId)
                    : mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
                var dim = new Color(c.r * closedBrightness, c.g * closedBrightness, c.b * closedBrightness, c.a);
                block.Clear();
                block.SetColor(BaseColorId, dim);
                block.SetColor(ColorId, dim);
                r.SetPropertyBlock(block);
            }
        }
    }
}
