using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>사전 배치된 세 모델 중 연결 상태에 맞는 모델만 표시한다.</summary>
    public sealed class ConveyorTileView : MonoBehaviour
    {
        [SerializeField] private GameObject _straight;
        [SerializeField] private GameObject _curve;
        [SerializeField] private GameObject _end;
        private MeshFilter[] _arrows;
        private Mesh _straightArrow;
        private Mesh _curveForwardArrow;
        private Mesh _curveReverseArrow;
        private Renderer[] _previewRenderers;

        public ConveyorShape Shape { get; private set; }
        public ConveyorConnections Connections { get; private set; }
        public ConveyorFlow Flow { get; private set; }
        public int PlaybackDirection { get; private set; }

        public void Apply(ConveyorConnections connections, Direction fallback)
            => Apply(connections, ConveyorFlow.Straight(fallback));

        public void Apply(ConveyorConnections connections, ConveyorFlow flow)
        {
            Connections = connections;
            Flow = flow;
            Shape = flow.SecondaryInputSide.HasValue ? ConveyorShape.Merge : connections.GetShape();
            _straight.SetActive(Shape == ConveyorShape.Straight || Shape == ConveyorShape.Merge);
            _curve.SetActive(Shape == ConveyorShape.Curve);
            _end.SetActive(Shape == ConveyorShape.End);
            Direction modelFacing = Shape == ConveyorShape.Merge ? flow.OutputSide : connections.GetFacing(flow.OutputSide);
            transform.rotation = Quaternion.Euler(0f, 90f * (int)modelFacing, 0f);
            PlaybackDirection = flow.GetPlaybackDirection(modelFacing, Shape);
            if (_arrows == null) return;

            bool showPorts = Shape == ConveyorShape.Merge
                || Shape == ConveyorShape.End && flow.InputSide != flow.OutputSide.Opposite();
            _arrows[1].gameObject.SetActive(showPorts);
            _arrows[2].gameObject.SetActive(flow.SecondaryInputSide.HasValue);
            if (showPorts)
            {
                ShowPort(_arrows[0], flow.OutputSide, outgoing: true);
                ShowPort(_arrows[1], flow.InputSide, outgoing: false);
                if (flow.SecondaryInputSide is Direction secondary) ShowPort(_arrows[2], secondary, outgoing: false);
            }
            else
            {
                var arrow = _arrows[0].transform;
                arrow.localPosition = Vector3.up * 0.4f;
                arrow.localScale = Vector3.one;
                arrow.localRotation = Shape != ConveyorShape.Curve && PlaybackDirection < 0
                    ? GridView.FacingToRotation(Direction.Down) : Quaternion.identity;
                _arrows[0].sharedMesh = Shape == ConveyorShape.Curve
                    ? (PlaybackDirection > 0 ? _curveForwardArrow : _curveReverseArrow) : _straightArrow;
            }
        }

        public void ConfigureArrows(Mesh straight, Mesh curveForward, Mesh curveReverse, Material material)
        {
            if (straight == null || curveForward == null || curveReverse == null || material == null) return;
            _straightArrow = straight;
            _curveForwardArrow = curveForward;
            _curveReverseArrow = curveReverse;
            _arrows = new MeshFilter[3];
            for (int i = 0; i < _arrows.Length; i++)
            {
                var marker = new GameObject("FlowArrow");
                marker.transform.SetParent(transform, false);
                _arrows[i] = marker.AddComponent<MeshFilter>();
                _arrows[i].sharedMesh = straight;
                var renderer = marker.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        public void ConfigurePreview(Material material)
        {
            _previewRenderers = GetComponentsInChildren<Renderer>(true);
            if (material != null)
                foreach (var renderer in _previewRenderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = material;
                    renderer.sharedMaterials = materials;
                }
            foreach (var collider in GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
        }

        public void Tint(Color color)
        {
            if (_previewRenderers == null) return;
            foreach (var renderer in _previewRenderers) RendererTint.SetColor(renderer, color);
        }

        private void ShowPort(MeshFilter marker, Direction side, bool outgoing)
        {
            marker.sharedMesh = _straightArrow;
            marker.transform.position = transform.TransformPoint(Vector3.up * 0.4f)
                + GridView.ToVector(side) * (transform.lossyScale.x * 0.26f);
            marker.transform.rotation = GridView.FacingToRotation(outgoing ? side : side.Opposite());
            marker.transform.localScale = Vector3.one * 0.42f;
        }
    }
}
