using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 출고구가 한 번 꺼내기로 결정한 결과. 무엇을, 어디서, 어떤 방식으로, 몇 초에.
    /// 통계(DayStats)·화면에서 "왜 이렇게 오래 걸렸나"를 보여 줄 때도 쓴다.
    /// </summary>
    public sealed class PickResult
    {
        /// <summary>꺼낼 물건. null이면 실패(꺼낼 게 없음).</summary>
        public Item Item;
        /// <summary>꺼낼 창고.</summary>
        public IItemContainer Source;
        /// <summary>찾은 방식(맨 앞 / 뒤지기 / 바로 찾기).</summary>
        public PickMethod Method;
        /// <summary>확인 + 꺼내기 총 시간(출고구가 이만큼 바쁨).</summary>
        public float Seconds;
        /// <summary>그중 "하나씩 뒤지느라" 쓴 시간. 하루 결산의 "뒤지는 데 쓴 시간" 표시용.</summary>
        public float ScanSeconds;
        /// <summary>확인한 창고들의 제안 전부(디버그·설명용). 매 꺼내기마다 새로 만들어진다.</summary>
        public readonly List<ContainerProposal> Considered = new List<ContainerProposal>();

        public bool Success => Item != null;
    }
}
