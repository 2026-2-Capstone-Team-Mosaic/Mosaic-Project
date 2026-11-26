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
            Shape = connections.GetShape();
            _straight.SetActive(Shape == ConveyorShape.Straight);
            _curve.SetActive(Shape == ConveyorShape.Curve);
            _end.SetActive(Shape == ConveyorShape.End);
            Direction modelFacing = connections.GetFacing(flow.OutputSide);
            transform.rotation = Quaternion.Euler(0f, 90f * (int)modelFacing, 0f);
            PlaybackDirection = flow.GetPlaybackDirection(modelFacing, Shape);
        }
    }
}
