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
        [SerializeField] private GameObject _merge;
        [SerializeField] private GameObject _cross;
        private GameObject _junctionFallback;
        private GameObject[] _junctionArms;
        private MeshFilter[] _arrows;
        private Mesh _straightArrow;
        private Mesh _curveForwardArrow;
        private Mesh _curveReverseArrow;
        private Renderer[] _previewRenderers;

        public ConveyorShape Shape { get; private set; }
        public ConveyorConnections Connections { get; private set; }
        public ConveyorFlow Flow { get; private set; }
        public int PlaybackDirection { get; private set; }

        internal void FitToGrid(float cellSize)
        {
            // The shared prefab scales the unit-length FBX models for the demo grid.
            float modelScale = _straight.transform.localScale.x;
            _straight.transform.localScale /= modelScale;
            _curve.transform.localScale /= modelScale;
            _end.transform.localScale /= modelScale;
            if (_merge != null) _merge.transform.localScale /= modelScale;
            if (_cross != null) _cross.transform.localScale /= modelScale;
            transform.localScale = Vector3.one * cellSize;
        }

        public void Apply(ConveyorConnections connections, Direction fallback)
            => Apply(connections, ConveyorFlow.Straight(fallback));

        public void Apply(ConveyorConnections connections, ConveyorFlow flow)
        {
            if (_merge != null) _merge.SetActive(false);
            if (_cross != null) _cross.SetActive(false);
            if (_junctionFallback != null) _junctionFallback.SetActive(false);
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
            _arrows[0].gameObject.SetActive(true);
            _arrows[3].gameObject.SetActive(false);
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
            if (_arrows != null || straight == null || curveForward == null || curveReverse == null || material == null) return;
            _straightArrow = straight;
            _curveForwardArrow = curveForward;
            _curveReverseArrow = curveReverse;
            _arrows = new MeshFilter[4];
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

        internal void ApplyConnections(ConveyorConnections connections, ConveyorFlow flow,
            ConveyorFlow? crossing, bool showDirection = false)
        {
            Apply(connections, flow);
            if (crossing is ConveyorFlow second)
            {
                Shape = ConveyorShape.Cross;
                ApplyJunction(_cross, ConveyorConnections.Up | ConveyorConnections.Right
                    | ConveyorConnections.Down | ConveyorConnections.Left);
                if (_arrows == null) return;
                foreach (var arrow in _arrows) arrow.gameObject.SetActive(true);
                ShowPort(_arrows[0], flow.OutputSide, outgoing: true);
                ShowPort(_arrows[1], flow.InputSide, outgoing: false);
                ShowPort(_arrows[2], second.OutputSide, outgoing: true);
                ShowPort(_arrows[3], second.InputSide, outgoing: false);
            }
            else if (flow.SecondaryInputSide is Direction secondary)
                ApplyJunction(_merge, flow.InputSide.ToConnection() | secondary.ToConnection() | flow.OutputSide.ToConnection());
            else if (!showDirection && _arrows != null)
                foreach (var arrow in _arrows) arrow.gameObject.SetActive(false);
        }

        private void ApplyJunction(GameObject model, ConveyorConnections ports)
        {
            _straight.SetActive(false);
            _curve.SetActive(false);
            _end.SetActive(false);
            if (model != null)
            {
                // The T mesh has its closed side facing local -Z.
                if (model == _merge)
                {
                    for (int side = 0; side < 4; side++)
                    {
                        var direction = (Direction)side;
                        if ((ports & direction.ToConnection()) != 0) continue;
                        model.transform.rotation = GridView.FacingToRotation(direction.Opposite());
                        break;
                    }
                }
                model.SetActive(true);
                return;
            }

            if (_junctionFallback == null)
            {
                _junctionFallback = new GameObject("Junction fallback");
                _junctionFallback.transform.SetParent(transform, false);
                var material = _straight.GetComponentInChildren<Renderer>(true).sharedMaterial;
                var center = CreateJunctionPart("Center", material);
                center.transform.localScale = new Vector3(0.7f, 0.17f, 0.7f);
                center.transform.localPosition = Vector3.up * 0.085f;
                _junctionArms = new GameObject[4];
                for (int side = 0; side < _junctionArms.Length; side++)
                {
                    var arm = CreateJunctionPart(((Direction)side).ToString(), material);
                    arm.transform.localScale = new Vector3(0.7f, 0.17f, 0.15f);
                    _junctionArms[side] = arm;
                }
            }

            _junctionFallback.SetActive(true);
            for (int side = 0; side < _junctionArms.Length; side++)
            {
                var direction = (Direction)side;
                var arm = _junctionArms[side];
                arm.transform.rotation = GridView.FacingToRotation(direction);
                arm.transform.position = transform.TransformPoint(Vector3.up * 0.085f)
                    + GridView.ToVector(direction) * (transform.lossyScale.x * 0.425f);
                arm.SetActive((ports & direction.ToConnection()) != 0);
            }
        }

        private GameObject CreateJunctionPart(string name, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(_junctionFallback.transform, false);
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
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
