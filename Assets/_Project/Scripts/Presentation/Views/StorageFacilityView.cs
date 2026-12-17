using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 창고: 채움 기둥(높이로 표시) + "12/30" 글자 + 자료구조 이름.
    /// 안의 물건 하나하나는 그리지 않는다(선택한 창고의 내용은 InspectorView가 표시).
    /// </summary>
    /// <remarks>
    /// 채움 기둥 만드는 법: 빈 오브젝트 "FillPivot"(창고 바닥에 둠) 아래에 Cube를 y=0.5로 올려 둔다.
    /// FillPivot의 Y 스케일을 바꾸면 기둥이 바닥에서 위로 자란다.
    /// (Cube를 직접 늘리면 가운데 기준으로 위아래로 같이 늘어나서 바닥을 뚫는다)
    /// </remarks>
    public sealed class StorageFacilityView : FacilityView
    {
        [Tooltip("채움 기둥의 회전축(바닥). 이 오브젝트의 Y 스케일이 채움 비율이 된다")]
        [SerializeField] private Transform fillPivot;
        [Tooltip("꽉 찼을 때 기둥 높이")]
        [SerializeField] private float maxFillHeight = 1f;
        [SerializeField] private bool hideFillWhenEmpty;
        [SerializeField] private TMP_Text countText;   // 월드 공간 TextMeshPro(3D 텍스트)
        [SerializeField] private TMP_Text typeText;    // "queue", "heap" …

        public override Transform PlacementModel => RotatingPart;

        private Renderer[] _modelParts;

        // 높은 창고의 상단을 클릭하면 바닥 평면에서는 뒤쪽 칸이 잡힐 수 있다.
        internal float HitDistance(Ray ray)
        {
            float nearest = float.PositiveInfinity;
            if (_modelParts == null) return nearest;
            foreach (var part in _modelParts)
                if (part.enabled && part.gameObject.activeInHierarchy &&
                    part.bounds.IntersectRay(ray, out float distance))
                    nearest = Mathf.Min(nearest, distance);
            return nearest;
        }

        public override void OnModelChanged()
        {
            base.OnModelChanged();
            PositionFill();
        }

        private void PositionFill()
        {
            if (fillPivot != null)
                fillPivot.localPosition = new Vector3(0f, fillPivot.localPosition.y, -0.5f * Model.Size.Y * Grid.CellSize + 0.008f);
        }

        protected override void OnBind()
        {
            PositionFill();
            if (!(Model is StorageFacility storage)) return;
            if (typeText != null) typeText.text = storage.Container.TypeKey;
            if (PlacementModel != null && (storage.Container is StackContainer || storage.Container is QueueContainer ||
                storage.Container is BasicContainer { Playback: not null }))
                _modelParts = PlacementModel.GetComponentsInChildren<Renderer>();
        }

        protected override void Render()
        {
            if (!(Model is StorageFacility storage)) return;
            var c = storage.Container;

            if (countText != null) countText.text = $"{c.Count}/{c.Capacity}";
            if (fillPivot != null)
            {
                if (hideFillWhenEmpty)
                {
                    bool showFill = c.Count > 0;
                    if (fillPivot.gameObject.activeSelf != showFill)
                        fillPivot.gameObject.SetActive(showFill);
                    if (!showFill) return;
                }

                float ratio = c.Capacity > 0 ? (float)c.Count / c.Capacity : 0f;
                var scale = fillPivot.localScale;
                scale.y = Mathf.Max(0.001f, ratio * maxFillHeight);
                fillPivot.localScale = scale;
            }
        }
    }
}
