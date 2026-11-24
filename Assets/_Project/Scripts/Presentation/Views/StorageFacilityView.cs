using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 창고: 채움 기둥(높이로 표시) + "12/30" 글자 + 자료구조 이름.
    /// 안의 물건 하나하나는 그리지 않는다(내용은 클릭하면 InspectorView에 목록으로 나옴).
    /// </summary>
    /// <remarks>
    /// 채움 기둥 만드는 법: 빈 오브젝트 "FillPivot"(창고 바닥에 둠) 아래에 Cube를 y=0.5로 올려 둔다.
    /// 이 스크립트는 FillPivot의 Y 스케일만 바꾸므로 기둥이 바닥에서 위로 자란다.
    /// (Cube를 직접 늘리면 가운데 기준으로 위아래로 같이 늘어나서 바닥을 뚫는다)
    /// </remarks>
    public sealed class StorageFacilityView : FacilityView
    {
        [Tooltip("채움 기둥의 회전축(바닥). 이 오브젝트의 Y 스케일이 채움 비율이 된다")]
        [SerializeField] private Transform fillPivot;
        [Tooltip("꽉 찼을 때 기둥 높이")]
        [SerializeField] private float maxFillHeight = 1f;
        [SerializeField] private TMP_Text countText;   // 월드 공간 TextMeshPro(3D 텍스트)
        [SerializeField] private TMP_Text typeText;    // "queue", "heap" …

        // 자료구조 종류는 안 바뀌니까 한 번만.
        protected override void OnBind()
        {
            if (typeText != null && Model is StorageFacility s) typeText.text = s.Container.TypeKey;
        }

        protected override void Render()
        {
            if (!(Model is StorageFacility storage)) return;
            var c = storage.Container;

            if (countText != null) countText.text = $"{c.Count}/{c.Capacity}";
            if (fillPivot != null)
            {
                float ratio = c.Capacity > 0 ? (float)c.Count / c.Capacity : 0f;
                var scale = fillPivot.localScale;
                scale.y = Mathf.Max(0.001f, ratio * maxFillHeight); // 0이면 기둥이 사라지며 깜빡여서 최소값
                fillPivot.localScale = scale;
            }
        }
    }
}
