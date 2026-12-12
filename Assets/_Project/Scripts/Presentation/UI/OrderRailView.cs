using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 오른쪽 주문 레일. 뼈대 단계라 텍스트 한 덩어리로 그린다.
    /// TODO: 주문 블록 프리팹(OrderBlockView)으로 바꾸기 — 그때도 이 클래스의 데이터 읽는 부분은 그대로 쓴다.
    /// </summary>
    public sealed class OrderRailView : MonoBehaviour, ISessionView
    {
        [SerializeField] private TMP_Text text;
        [Tooltip("갱신 간격(초). 남은 시간이 초 단위라 0.2초면 충분")]
        [SerializeField] private float refreshInterval = 0.2f;

        private readonly StringBuilder _sb = new StringBuilder();
        private ViewContext _ctx;
        private float _next;

        // 이벤트를 구독하지 않고 주기적으로 출고구 목록을 직접 읽는다.
        // 남은 시간이 계속 바뀌어서 어차피 주기적 갱신이 필요하기 때문(이벤트로 하면 더 복잡해짐).
        public void Bind(ViewContext context) => _ctx = context;
        public void Unbind() => _ctx = null;

        private void Update()
        {
            if (_ctx == null || text == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + refreshInterval;

            float now = _ctx.Session.Simulation.Now;
            int cap = _ctx.Session.Settings.MaxPendingOrders;
            _sb.Clear();
            foreach (var outbound in _ctx.Session.Grid.OfType<OutboundFacility>())
            {
                // (대기 건수/상한). 꽉 차면 다음 주문은 고객이 돌아간다. ×N은 물건 수라서 건수와 다르다.
                _sb.AppendLine($"<b>출고구 {outbound.OutboundId}</b>  ({outbound.Orders.Count}/{cap})");
                foreach (var order in outbound.Orders)
                {
                    _sb.Append($"  {UiText.Symbol(order.Kind)} {order.ItemType}");
                    if (order.Kind == OrderKind.Shape) _sb.Append($" {order.RequiredShape}");
                    _sb.AppendLine($"  ×{order.Remaining}  {Mathf.Max(0f, order.TimeLeft(now)):0}초");
                }
                _sb.AppendLine();
            }
            text.text = _sb.ToString();
        }
    }
}
