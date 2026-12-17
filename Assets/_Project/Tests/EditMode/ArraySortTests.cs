using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class ArraySortTests
    {
        [TestCase("A000301040204", false)]
        [TestCase("D05000100", true)]
        public void RecordedComparisonsRunBeforeCleanupAndStayLocal(string recipe, bool descending)
        {
            Assert.IsTrue(ArraySortProgram.TryParse(recipe, out var program));
            Assert.AreEqual(descending, program.Descending);
            int[] sample = { 38, 27, 43, 3, 9, 82 };
            var steps = program.Run(sample).ToList();
            Assert.AreEqual(recipe[2] - '0', steps[0].Left);
            Assert.AreEqual(recipe[4] - '0', steps[0].Right);
            Assert.IsTrue(steps[0].Swap);
            CollectionAssert.AreEqual(descending ? new[] {82,43,38,27,9,3} : new[] {3,9,27,38,43,82}, sample);

            var array = new BasicContainer(30);
            var other = new BasicContainer(30);
            var stock = Enumerable.Range(0, 30).Select(i =>
                TestItems.MakeItem(i + 1, i, 100, i % 2 == 0 ? ItemType.B : ItemType.A)).ToArray();
            foreach (var item in stock)
            {
                Assert.IsTrue(array.TryInsert(item));
                other.TryInsert(item);
            }
            array.Take(stock[2]);
            array.Take(stock[15]);
            array.SetProgram(program);
            Assert.IsNull(array.GetDisplayOrder()[2]);
            Assert.IsNull(array.GetDisplayOrder()[15]);
            Assert.IsTrue(array.TryInsert(stock[2]));
            Assert.IsNull(array.GetDisplayOrder()[15]);
            Assert.IsTrue(array.TryInsert(stock[15]));
            Assert.IsFalse(array.TryInsert(stock[0]));
            CollectionAssert.AreEquivalent(stock, array.Items);
            CollectionAssert.AreEqual(stock.Select(item => item.Number).OrderBy(n => descending ? -n : n),
                array.Items.Select(item => item.Number));
            Assert.IsNull(other.Program);
            CollectionAssert.AreEqual(stock, other.GetDisplayOrder());
            array.SetProgram(null);
            var first = array.GetDisplayOrder()[0];
            array.Take(first);
            array.Take(stock[15]);
            Assert.IsTrue(array.TryInsert(stock[15]));
            Assert.AreSame(stock[15], array.GetDisplayOrder()[0]);
        }

        [Test]
        public void MinMaxAreResolvedAgainstNewInputAndRespectLocks()
        {
            // 공방에서 맨 왼쪽과 전체 최솟값 비교 후 첫 칸을 잠그고 두 번째 칸과 남은 최솟값 비교.
            Assert.IsTrue(ArraySortProgram.TryParse("A007f017e", out var program));
            var values = new[] { 3, 8, 2, 9, 4, 1 };
            var steps = program.Run(values).ToList();
            Assert.AreEqual(5, steps[0].Right);
            Assert.AreEqual(2, steps[1].Right);
            Assert.IsTrue(ArraySortProgram.TryParse("D00bf", out var largest));
            Assert.AreEqual(5, largest.Run(values).First().Right);
        }

        [TestCase(null), TestCase(""), TestCase("A"), TestCase("D0"), TestCase("A00"),
         TestCase("X0001"), TestCase("A0006"), TestCase("A00ff"), TestCase("A0040"), TestCase("A00-1"), TestCase("A0000")]
        public void InvalidRecipesCannotBeInstalled(string input)
        {
            Assert.IsFalse(ArraySortProgram.TryParse(input, out _));
        }
    }
}
