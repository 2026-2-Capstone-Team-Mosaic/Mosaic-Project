using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 힙(최소 힙): 우선순위가 가장 높은 것(기본: 가장 먼저 상하는 것)이 루트. 루트만 내놓는다.
    /// 꺼낼 때 sift-down 비용 O(log n)이 게임 시간으로 붙는다(PickCostModel.HeapSiftSeconds).
    /// </summary>
    /// <remarks>
    /// 배열로 표현한 완전 이진 트리: i번 노드의 부모 = (i-1)/2, 왼쪽 자식 = 2i+1, 오른쪽 자식 = 2i+2.
    /// 우선순위 기준을 생성자로 받게 한 이유: "최신순 힙", "무게순 힙" 같은 변형을 코드 수정 없이 만들 수 있게.
    /// </remarks>
    public sealed class HeapContainer : ItemContainerBase
    {
        // [0] = 루트(가장 우선). 배열 순서 = 트리의 레벨 순서.
        private readonly List<Item> _heap = new List<Item>();

        // a가 b보다 우선이면 음수를 돌려주는 비교 함수.
        private readonly Comparison<Item> _priority;

        /// <param name="priority">우선순위 비교 함수. 안 주면 ByDeadline(유통기한 임박순).</param>
        public HeapContainer(int capacity, Comparison<Item> priority = null) : base(capacity)
        {
            _priority = priority ?? ByDeadline;
        }

        /// <summary>기본 기준: 상하는 시각이 빠른 것 우선. 같으면 Id 작은 것(결과 재현용 동점 처리).</summary>
        public static int ByDeadline(Item a, Item b)
        {
            int c = a.Deadline.CompareTo(b.Deadline);
            return c != 0 ? c : a.Id.CompareTo(b.Id);
        }

        public int ComparePriority(Item a, Item b) => _priority(a, b);

        public override string TypeKey => "heap";
        public override int Count => _heap.Count;
        public override bool ExposesFrontOnly => true;
        public override IEnumerable<Item> Items => _heap;

        /// <summary>배열 순서 그대로(= 트리의 레벨 순서). 인스펙터에서 트리로 그릴 때 쓴다.</summary>
        public override IReadOnlyList<Item> GetDisplayOrder() => _heap;

        protected override Item PeekFront() => _heap.Count > 0 ? _heap[0] : null;

        // 꺼내는 시간 = 기본 꺼내기 + 트리 높이만큼의 재정렬 시간.
        protected override float GetTakeSeconds(PickCostModel cost)
            => cost.TakeSeconds + cost.HeapSiftSeconds(_heap.Count);

        // 맨 끝에 넣고 위로 올린다(sift-up).
        protected override void Insert(Item item)
        {
            _heap.Add(item);
            SiftUp(_heap.Count - 1);
        }

        /// <summary>
        /// 임의 위치 삭제(루트가 아니어도 됨. 유통기한 폐기 때 중간 물건이 빠질 수 있어서).
        /// 방법: 지울 칸과 맨 끝을 바꾸고 끝을 지운 뒤, 옮겨 온 물건을 아래로도 위로도 정리.
        /// (중간 삭제면 옮겨 온 물건이 부모보다 우선일 수도 있어서 SiftUp도 필요)
        /// </summary>
        protected override bool Remove(Item item)
        {
            int index = _heap.IndexOf(item);
            if (index < 0) return false;

            int last = _heap.Count - 1;
            Swap(index, last);
            _heap.RemoveAt(last);
            if (index < _heap.Count)
            {
                SiftDown(index);
                SiftUp(index);
            }
            return true;
        }

        // 부모보다 우선이면 부모와 자리 바꾸기를 반복.
        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (_priority(_heap[i], _heap[parent]) >= 0) break;
                Swap(i, parent);
                i = parent;
            }
        }

        // 두 자식 중 더 우선인 쪽이 나보다 우선이면 자리 바꾸기를 반복.
        private void SiftDown(int i)
        {
            int n = _heap.Count;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < n && _priority(_heap[left], _heap[smallest]) < 0) smallest = left;
                if (right < n && _priority(_heap[right], _heap[smallest]) < 0) smallest = right;
                if (smallest == i) return;
                Swap(i, smallest);
                i = smallest;
            }
        }

        private void Swap(int a, int b)
        {
            var t = _heap[a];
            _heap[a] = _heap[b];
            _heap[b] = t;
        }
    }
}
