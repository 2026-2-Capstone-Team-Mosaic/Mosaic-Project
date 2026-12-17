using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 분류 교차로 = 물건 번호 % 2.
    ///  - A/B만 있으면 예전 "A면 1, B면 2"와 같다
    ///  - 6종이면 짝수 번호(도서·통조림·계란) → 1, 홀수 번호(장난감·우유·생수) → 2
    /// 나누는 수를 바꾸는 해시 분류기는 HashSorterTests, 흘려보내는 규칙은 RoutingSorterTests.
    /// </summary>
    public class TypeSorterTests
    {
        private static int RouteOf(ItemType type)
        {
            var sorter = new TypeSorterFacility(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter));
            return sorter.Classify(TestItems.MakeItem(1, 0f, 100f, type));
        }

        [Test]
        public void AB_MatchesOldTypeSorting()
        {
            Assert.AreEqual(TypeSorterFacility.RouteA, RouteOf(ItemType.A));
            Assert.AreEqual(TypeSorterFacility.RouteB, RouteOf(ItemType.B));
        }

        [Test]
        public void SixTypes_SplitByEvenAndOddNumber()
        {
            Assert.AreEqual(1, RouteOf(ItemType.A));   // 도서 0
            Assert.AreEqual(1, RouteOf(ItemType.C));   // 통조림 2
            Assert.AreEqual(1, RouteOf(ItemType.E));   // 계란 4
            Assert.AreEqual(2, RouteOf(ItemType.B));   // 장난감 1
            Assert.AreEqual(2, RouteOf(ItemType.D));   // 우유 3
            Assert.AreEqual(2, RouteOf(ItemType.F));   // 생수 5
        }
    }
}
