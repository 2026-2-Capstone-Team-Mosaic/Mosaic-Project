using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace Mosaic.Tests
{
    /// <summary>
    /// 분류 교차로 = 방향마다 보낼 물건(또는 "나머지")을 정한다.
    ///  - 자기 물건 방향이 있으면 그쪽, 없으면 나머지, 나머지도 없으면 받지 않는다
    ///  - 한 대로 3종(입구 1 + 출구 3), 4종 이상은 나머지로 다음 교차로에 넘긴다
    ///  - 예전 저장값(1 = A, 2 = B)은 도서·장난감 그대로
    ///  - 이름표를 읽는 장치라 컨베이어보다 느리다(해시 분류기는 컨베이어 속도)
    /// 흘려보내는 규칙(번갈아 보내기·입구 방향)은 RoutingSorterTests, 해시는 HashSorterTests.
    /// </summary>
    public class TypeSorterTests
    {
        private static TypeSorterFacility Sorter(int up = 0, int right = 0, int down = 0, int left = 0)
        {
            var sorter = new TypeSorterFacility(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter));
            sorter.SetRoute(Direction.Up, up);
            sorter.SetRoute(Direction.Right, right);
            sorter.SetRoute(Direction.Down, down);
            sorter.SetRoute(Direction.Left, left);
            return sorter;
        }

        private static int Classify(TypeSorterFacility sorter, ItemType type)
            => sorter.Classify(TestItems.MakeItem(1, 0f, 100f, type));

        [Test]
        public void OldSavedValues_AreBooksAndToys()
        {
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.A), TypeSorterFacility.RouteA);
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.B), TypeSorterFacility.RouteB);
            Assert.AreEqual(ItemType.A, TypeSorterFacility.TypeOf(1));
            Assert.IsNull(TypeSorterFacility.TypeOf(0));
            Assert.IsNull(TypeSorterFacility.TypeOf(TypeSorterFacility.RouteRest));
        }

        [Test]
        public void OneSorter_SplitsThreeItems()
        {
            // Day 3 정답: 위 도서, 아래 통조림, 직진(오른쪽) 장난감. 왼쪽이 입구.
            var s = Sorter(up: TypeSorterFacility.RouteOf(ItemType.A), down: TypeSorterFacility.RouteOf(ItemType.C),
                right: TypeSorterFacility.RouteOf(ItemType.B));
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.A), Classify(s, ItemType.A));
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.C), Classify(s, ItemType.C));
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.B), Classify(s, ItemType.B));
        }

        [Test]
        public void UnassignedItems_GoToRest()
        {
            var s = Sorter(up: TypeSorterFacility.RouteOf(ItemType.A), right: TypeSorterFacility.RouteRest);
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.A), Classify(s, ItemType.A));
            Assert.AreEqual(TypeSorterFacility.RouteRest, Classify(s, ItemType.D));
            Assert.AreEqual(TypeSorterFacility.RouteRest, Classify(s, ItemType.F));
        }

        [Test]
        public void CycleRoute_SkipsItemsNotAllowed()
        {
            // 오늘 도서·장난감만 들어오는 날: 빈칸 → 도서 → 장난감 → 나머지 → 빈칸
            var s = Sorter();
            System.Predicate<int> today = r => r == TypeSorterFacility.RouteRest
                || TypeSorterFacility.TypeOf(r) == ItemType.A || TypeSorterFacility.TypeOf(r) == ItemType.B;
            s.CycleRoute(Direction.Up, today);
            Assert.AreEqual(TypeSorterFacility.RouteA, s.GetRoute(Direction.Up));
            s.CycleRoute(Direction.Up, today);
            Assert.AreEqual(TypeSorterFacility.RouteB, s.GetRoute(Direction.Up));
            s.CycleRoute(Direction.Up, today);
            Assert.AreEqual(TypeSorterFacility.RouteRest, s.GetRoute(Direction.Up));
            s.CycleRoute(Direction.Up, today);
            Assert.AreEqual(0, s.GetRoute(Direction.Up));
        }

        [Test]
        public void SavedRoutes_RoundTrip()
        {
            var s = Sorter(up: TypeSorterFacility.RouteOf(ItemType.D), right: TypeSorterFacility.RouteRest);
            var saved = new System.Collections.Generic.Dictionary<string, float>();
            s.WriteSettings(saved);
            var restored = Sorter();
            restored.ReadSettings(saved);
            Assert.AreEqual(TypeSorterFacility.RouteOf(ItemType.D), restored.GetRoute(Direction.Up));
            Assert.AreEqual(TypeSorterFacility.RouteRest, restored.GetRoute(Direction.Right));
        }

        [Test]
        public void Config_TypeSorterIsSlowerThanBelt()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/_Project/Data/GameDatabase.asset");
            var belt = db.Balance.Belt;
            Assert.Greater(belt.TypeSorterSecondsPerTile, belt.SecondsPerTile, "분류 교차로는 이름표를 읽느라 느리다");
        }
    }
}
