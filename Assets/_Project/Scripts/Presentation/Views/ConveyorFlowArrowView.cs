using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>컨베이어 미리보기의 방향 데이터만 읽어 사전 제작된 화살표 메시를 표시한다.</summary>
    public sealed class ConveyorFlowArrowView : MonoBehaviour
    {
        [SerializeField] private MeshFilter _meshFilter;
        [SerializeField] private MeshRenderer _renderer;
        [SerializeField] private Mesh _straight;
        [SerializeField] private Mesh _curveForward;
        [SerializeField] private Mesh _curveReverse;

        public Renderer Renderer => _renderer;
        public ConveyorFlow Flow { get; private set; }
        public bool IsCurved { get; private set; }

        internal void ConfigureArrows(ConveyorTileView tile)
            => tile.ConfigureArrows(_straight, _curveForward, _curveReverse, _renderer.sharedMaterial);

        public void Apply(ConveyorConnections connections, ConveyorFlow flow)
        {
            Flow = flow;
            IsCurved = connections.GetShape() == ConveyorShape.Curve;
            Direction modelFacing = connections.GetFacing(flow.OutputSide);
            int sign = flow.GetPlaybackDirection(modelFacing, connections.GetShape());
            Mesh mesh = IsCurved ? (sign > 0 ? _curveForward : _curveReverse) : _straight;
            if (_meshFilter.sharedMesh != mesh) _meshFilter.sharedMesh = mesh;
            transform.localRotation = IsCurved || sign > 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
        }
    }
}
