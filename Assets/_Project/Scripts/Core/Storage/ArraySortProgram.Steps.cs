using System.Collections.Generic;

namespace Mosaic.Core
{
    public sealed partial class ArraySortProgram
    {
        public enum Algorithm { Crafted, Bubble, Selection, Insertion, Merge, Quick }
        public enum Motion { Compare, Exchange, Minimum, Pivot, Insert, Split, Merge }

        // 화면은 현재 단계의 시작 위치와 진행률만 읽는다. 실제 참조 이동은 단계 끝에 한 번 일어난다.
        public readonly struct Step
        {
            public readonly Motion Kind;
            public readonly int Left, Right, Marker;
            public bool Swap => Kind == Motion.Exchange;

            public Step(Motion kind, int left, int right, int marker = -1)
            {
                Kind = kind;
                Left = left;
                Right = right;
                Marker = marker;
            }

            public void Apply<T>(T[] slots)
            {
                if (Swap) (slots[Left], slots[Right]) = (slots[Right], slots[Left]);
                else if (Kind == Motion.Insert || Kind == Motion.Merge)
                {
                    var item = slots[Right];
                    for (int i = Right; i > Left; i--) slots[i] = slots[i - 1];
                    slots[Left] = item;
                }
            }

            public const float ExchangeSeconds = .44f;
            public float Duration => Kind switch
            {
                Motion.Compare => .25f,
                Motion.Minimum => .21f,
                Motion.Pivot => .39f,
                Motion.Split => .34f,
                Motion.Exchange => ExchangeSeconds,
                _ => .55f
            };
        }

        private bool Before(int a, int b) => Descending ? a > b : a < b;

        public IEnumerable<Step> Run(int[] values) => Method switch
        {
            Algorithm.Bubble => Bubble(values),
            Algorithm.Selection => Selection(values),
            Algorithm.Insertion => Insertion(values),
            Algorithm.Merge => Merge(values, 0, values.Length),
            Algorithm.Quick => Quick(values, 0, values.Length - 1),
            _ => Crafted(values)
        };

        private IEnumerable<Step> Bubble(int[] a)
        {
            for (int end = a.Length - 1; end > 0; end--)
            {
                bool changed = false;
                for (int i = 0; i < end; i++)
                {
                    yield return new Step(Motion.Compare, i, i + 1);
                    if (!Before(a[i + 1], a[i])) continue;
                    var swap = new Step(Motion.Exchange, i, i + 1);
                    swap.Apply(a);
                    yield return swap;
                    changed = true;
                }
                if (!changed) yield break;
            }
        }

        private IEnumerable<Step> Selection(int[] a)
        {
            for (int i = 0; i < a.Length - 1; i++)
            {
                int best = i;
                for (int j = i + 1; j < a.Length; j++)
                {
                    int previous = best;
                    if (Before(a[j], a[best])) best = j;
                    yield return new Step(Motion.Minimum, previous, j, best);
                }
                if (best == i) continue;
                var swap = new Step(Motion.Exchange, i, best, best);
                swap.Apply(a);
                yield return swap;
            }
        }

        private IEnumerable<Step> Insertion(int[] a)
        {
            for (int i = 1; i < a.Length; i++)
            {
                int j = i;
                while (j > 0)
                {
                    yield return new Step(Motion.Compare, j - 1, i, i);
                    if (!Before(a[i], a[j - 1])) break;
                    j--;
                }
                if (i == j) continue;
                var move = new Step(Motion.Insert, j, i);
                move.Apply(a);
                yield return move;
            }
        }

        // 안정적인 제자리 병합. 오른쪽 묶음의 첫 물품을 앞으로 넣을 때만 중간 물품을 한 칸 민다.
        private IEnumerable<Step> Merge(int[] a, int start, int end)
        {
            if (end - start < 2) yield break;
            int mid = (start + end) / 2;
            yield return new Step(Motion.Split, start, end - 1, mid);
            foreach (var step in Merge(a, start, mid)) yield return step;
            foreach (var step in Merge(a, mid, end)) yield return step;
            for (int i = start; i < mid && mid < end; i++)
            {
                yield return new Step(Motion.Compare, i, mid);
                if (!Before(a[mid], a[i])) continue;
                var move = new Step(Motion.Merge, i, mid);
                move.Apply(a);
                yield return move;
                mid++;
            }
        }

        private IEnumerable<Step> Quick(int[] a, int lo, int hi)
        {
            if (lo >= hi) yield break;
            yield return new Step(Motion.Pivot, lo, hi, hi);
            int boundary = lo;
            for (int j = lo; j < hi; j++)
            {
                yield return new Step(Motion.Compare, j, hi, hi);
                if (Before(a[hi], a[j])) continue;
                if (boundary != j)
                {
                    var move = new Step(Motion.Exchange, boundary, j, hi);
                    move.Apply(a);
                    yield return move;
                }
                boundary++;
            }
            if (boundary != hi)
            {
                var move = new Step(Motion.Exchange, boundary, hi, hi);
                move.Apply(a);
                yield return move;
            }
            foreach (var step in Quick(a, lo, boundary - 1)) yield return step;
            foreach (var step in Quick(a, boundary + 1, hi)) yield return step;
        }
    }
}
