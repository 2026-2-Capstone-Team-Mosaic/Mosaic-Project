using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>공방의 여섯 위치에 대한 조건부 비교 순서. 원소나 행동 로그는 저장하지 않는다.</summary>
    public sealed partial class ArraySortProgram
    {
        public const int Width = 6;
        private readonly byte[] _operands;
        public bool Descending { get; }
        public int Comparisons => (_operands?.Length ?? 0) / 2;
        public Algorithm Method { get; }

        public static ArraySortProgram Preset(Algorithm method, bool descending = false)
        {
            if (method == Algorithm.Crafted || !System.Enum.IsDefined(typeof(Algorithm), method))
                throw new System.ArgumentOutOfRangeException(nameof(method));
            return new ArraySortProgram(null, descending, method);
        }

        private ArraySortProgram(byte[] operands, bool descending, Algorithm method = Algorithm.Crafted)
        {
            Descending = descending;
            _operands = operands;
            Method = method;
        }

        // A/D 뒤에 한 비교당 4자리 16진수. 작은 값과 큰 값이 놓일 피연산자 순서다.
        public static bool TryParse(string recipe, out ArraySortProgram program)
        {
            program = null;
            if (string.IsNullOrEmpty(recipe) || recipe.Length < 5 || recipe.Length > 4097 ||
                recipe.Length % 4 != 1 || (recipe[0] != 'A' && recipe[0] != 'D')) return false;
            var operands = new byte[(recipe.Length - 1) / 2];
            for (int i = 0; i < operands.Length; i++)
            {
                if (!byte.TryParse(recipe.Substring(1 + 2 * i, 2), System.Globalization.NumberStyles.AllowHexSpecifier,
                    System.Globalization.CultureInfo.InvariantCulture, out var value)) return false;
                if (value >= Width && (value >= 192 || value < 64 || (value & 63) == 0)) return false;
                if (i % 2 == 1 && operands[i - 1] == value) return false;
                operands[i] = value;
            }
            program = new ArraySortProgram(operands, recipe[0] == 'D');
            return true;
        }

        private static int Resolve(int[] values, int start, byte operand)
        {
            if (operand < Width) return start + operand < values.Length ? start + operand : -1;
            // 아래 여섯 비트는 구간에서 잠그지 않은 위치, 위 두 비트는 최솟값/최댓값 선택.
            int best = -1;
            for (int i = 0; i < Width && start + i < values.Length; i++)
            {
                if ((operand & (1 << i)) == 0) continue;
                int candidate = start + i;
                if (best < 0 || (operand < 128 ? values[candidate] < values[best] : values[candidate] > values[best]))
                    best = candidate;
            }
            return best;
        }

        private static Step Compare(int[] values, int small, int large)
        {
            bool swap = values[small] > values[large];
            if (swap) (values[small], values[large]) = (values[large], values[small]);
            return new Step(swap ? Motion.Exchange : Motion.Compare, small, large);
        }

        // 시연 순서를 6칸 단위로 실행하고, 공방에서 확인한 대로 남은 역순과 묶음 경계를 정리한다.
        // 화면의 시험 재생과 실제 입고 정렬이 같은 단계를 사용한다.
        private IEnumerable<Step> Crafted(int[] values)
        {
            for (int start = 0; start < values.Length; start += Width)
                for (int i = 0; i < _operands.Length; i += 2)
                {
                    int small = Resolve(values, start, _operands[i]);
                    int large = Resolve(values, start, _operands[i + 1]);
                    if (small >= 0 && large >= 0 && small != large)
                        yield return Compare(values, small, large);
                }
            for (int i = 1; i < values.Length; i++)
                for (int j = i; j > 0; j--)
                {
                    int small = Descending ? j : j - 1, large = Descending ? j - 1 : j;
                    if (values[small] <= values[large]) break;
                    yield return Compare(values, small, large);
                }
        }
    }
}
