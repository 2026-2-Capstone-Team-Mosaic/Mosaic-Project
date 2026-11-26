using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>정적 배치 설정. 점유 상태는 여기에 저장하지 않고 Core의 맵에 보관한다.</summary>
    [CreateAssetMenu(menuName = "Mosaic/Grid Placement Config")]
    public sealed class GridPlacementConfig : ScriptableObject
    {
        [Header("격자 (크기 변경 후 데모 생성 스크립트 재실행)")]
        [SerializeField, Min(1)] private int _width = 12;
        [SerializeField, Min(1)] private int _height = 8;
        [SerializeField, Min(0.1f)] private float _cellSize = 1.2f;
        [SerializeField] private Vector3 _origin = Vector3.zero;
        [SerializeField] private GridTileDefinition[] _tileDefinitions = new GridTileDefinition[0];

        [Header("표시")]
        [SerializeField] private Color _validColor = new Color(0.28f, 1f, 0.68f, 0.5f);
        [SerializeField] private Color _invalidColor = new Color(1f, 0.25f, 0.27f, 0.5f);
        [SerializeField, Min(0f)] private float _previewHeight = 0.04f;
        [SerializeField, Min(1f)] private float _cameraPadding = 1.18f;
        [SerializeField] private Material _previewMaterial;

        public int Width => _width;
        public int Height => _height;
        public float CellSize => _cellSize;
        public Vector3 Origin => _origin;
        public System.Collections.Generic.IReadOnlyList<GridTileDefinition> TileDefinitions => _tileDefinitions;
        public Color ValidColor => _validColor;
        public Color InvalidColor => _invalidColor;
        public float PreviewHeight => _previewHeight;
        public float CameraPadding => _cameraPadding;
        public Material PreviewMaterial => _previewMaterial;
    }
}
