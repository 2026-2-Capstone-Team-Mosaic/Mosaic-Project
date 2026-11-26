using UnityEngine;

namespace Mosaic.Presentation
{
    public enum GridTileIconShape
    {
        None = 0,
        Stack = 1,
        Queue = 2,
        Conveyor = 3,
    }

    /// <summary>타일 종류의 정적 표시 정보. 실행 중 점유나 선택 상태를 저장하지 않는다.</summary>
    [CreateAssetMenu(menuName = "Mosaic/Grid Tile Definition")]
    public sealed class GridTileDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private Color _displayColor = Color.white;
        [SerializeField] private GameObject _prefab;
        [SerializeField] private GridTileIconShape _iconShape;

        public string Id => _id;
        public string DisplayName => _displayName;
        public Color DisplayColor => _displayColor;
        public GameObject Prefab => _prefab;
        public GridTileIconShape IconShape => _iconShape;
    }
}
