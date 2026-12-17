using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 설비 한 종류의 에셋. 기획 데이터(Spec)와 화면 자원(프리팹·아이콘)을 함께 들고 있다.
    /// Core는 Spec만 받고, 프리팹·아이콘은 화면 쪽(GridView, 툴바)만 쓴다.
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Facility Definition. 만든 뒤 GameDatabase의 Facilities에 넣을 것.
    /// </summary>
    /// <remarks>
    /// 새 설비 추가 체크리스트:
    ///  1) 이 에셋 만들기 → Spec의 TypeKey를 FacilityTypeKeys 값 중 하나로
    ///  2) 프리팹 만들기(+Z가 앞쪽이 되게) → FacilityView 계열 컴포넌트 붙이기 → 여기 prefab에 연결
    ///  3) GameDatabase.Facilities에 추가
    ///  4) 어느 Day에 열릴지 DayDefinition.UnlockFacilityIds에 Id 추가
    ///  새 "동작"이 필요하면(새 TypeKey) Core에 클래스 추가 + FacilityFactory 등록까지.
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Facility Definition", fileName = "Facility_")]
    public sealed class FacilityDefinition : ScriptableObject
    {
        [SerializeField] private FacilitySpec spec = new FacilitySpec();
        [Tooltip("설치했을 때 생성할 3D 모델. FacilityView(또는 자식 클래스) 컴포넌트가 붙어 있어야 함")]
        [SerializeField] private FacilityView prefab;
        [Tooltip("툴바 버튼 아이콘")]
        [SerializeField] private Sprite icon;
        [Tooltip("툴바·인스펙터 설명 문구")]
        [SerializeField, TextArea] private string description;
        [Tooltip("툴바 정렬 순서 (작을수록 왼쪽)")]
        [SerializeField] private int sortOrder;
        [Tooltip("플레이그라운드 설치 도구에서 제외")]
        [SerializeField] private bool hideInPlayground;
        [Header("컨베이어 배치 시각화")]
        [SerializeField] private ConveyorTileView conveyorVisual;
        [SerializeField] private Mesh straightArrow;
        [SerializeField] private Mesh curveForwardArrow;
        [SerializeField] private Mesh curveReverseArrow;
        [SerializeField] private Material arrowMaterial;
        [SerializeField] private Material previewMaterial;

        public FacilitySpec Spec => spec;
        public FacilityView Prefab => prefab;
        public Sprite Icon => icon;
        public string Description => description;
        public int SortOrder => sortOrder;
        public bool ShowInToolbar(bool playground) => spec.PlayerBuildable && !(playground && hideInPlayground);
        public ConveyorTileView ConveyorVisual => conveyorVisual;

        public ConveyorTileView CreateConveyorVisual(Transform parent, float cellSize, bool preview = false)
        {
            var view = Instantiate(conveyorVisual, parent);
            view.FitToGrid(cellSize);
            if (preview) view.ConfigurePreview(previewMaterial);
            view.ConfigureArrows(straightArrow, curveForwardArrow, curveReverseArrow, arrowMaterial);
            return view;
        }

        // 에디터에서 값이 바뀔 때마다 Unity가 부른다. Id를 비워 두면 파일 이름으로 채운다.
        // 예) "Facility_Queue" 에셋 → Id "queue"
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(spec.Id)) spec.Id = name.Replace("Facility_", "").ToLowerInvariant();
        }
    }
}
