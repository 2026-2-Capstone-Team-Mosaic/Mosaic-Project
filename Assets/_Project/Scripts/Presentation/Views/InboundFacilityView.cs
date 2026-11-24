using Mosaic.Core;
using TMPro;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>입고구: 대기 중인 물건 수 표시("대기 2/3"). 대기가 없으면 글자를 비운다.</summary>
    public sealed class InboundFacilityView : FacilityView
    {
        [Tooltip("월드 공간 TextMeshPro. rotatingPart 밖에 두면 입고구 방향과 상관없이 똑바로 보인다")]
        [SerializeField] private TMP_Text waitingText;

        protected override void Render()
        {
            if (waitingText == null || !(Model is InboundFacility inbound)) return;
            waitingText.text = inbound.WaitingCount > 0 ? $"대기 {inbound.WaitingCount}/{inbound.MaxWaiting}" : "";
        }
    }
}
