using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 3단계: 분류기 = 물건 번호 % N.
    ///  - N = 2는 예전 A/B 분류와 같다
    ///  - N = 3이면 도서·우유, 장난감·계란, 통조림·생수가 같은 출구(해시 충돌)
    ///  - N은 2~3, 줄이면 없어진 물류 방향은 빈칸, 저장·복원에 N이 남는다
    /// 실제로 흘려보내는 규칙(입구·번갈아 보내기·막힘)은 RoutingSorterTests.
    /// </summary>
    public class TypeSorterModuloTests
    {
        private static TypeSorterFacility NewSorter()
            => new TypeSorterFacility(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter));

        private static int RouteOf(TypeSorterFacility sorter, ItemType type)
            => sorter.Classify(TestItems.MakeItem(1, 0f, 100f, type));

        [Test]
        public void ModuloTwo_MatchesOldTypeSorting()
        {
            var sorter = NewSorter();
            Assert.AreEqual(2, sorter.Modulo, "기본 N = 2");
            Assert.AreEqual(TypeSorterFacility.RouteA, RouteOf(sorter, ItemType.A));
            Assert.AreEqual(TypeSorterFacility.RouteB, RouteOf(sorter, ItemType.B));
        }

        [Test]
        public void ModuloThree_GroupsItemsByRemainder()
        {
            var sorter = NewSorter();
            sorter.SetModulo(3);
            Assert.AreEqual(3, sorter.RouteCount);

            Assert.AreEqual(1, RouteOf(sorter, ItemType.A));   // 도서 0
            Assert.AreEqual(1, RouteOf(sorter, ItemType.D));   // 우유 3
            Assert.AreEqual(2, RouteOf(sorter, ItemType.B));   // 장난감 1
            Assert.AreEqual(2, RouteOf(sorter, ItemType.E));   // 계란 4
            Assert.AreEqual(3, RouteOf(sorter, ItemType.C));   // 통조림 2
            Assert.AreEqual(3, RouteOf(sorter, ItemType.F));   // 생수 5
        }

        [Test]
        public void SetModulo_ClampsToTwoAndThree()
        {
            var sorter = NewSorter();
            sorter.SetModulo(1);
            Assert.AreEqual(2, sorter.Modulo);
            sorter.SetModulo(9);
            Assert.AreEqual(3, sorter.Modulo, "출구는 방향 4개 − 입구 1 = 최대 3");
        }

        [Test]
        public void Shrinking_ClearsRoutesThatNoLongerExist()
        {
            var sorter = NewSorter();
            sorter.SetModulo(3);
            sorter.SetRoute(Direction.Up, 1);
            sorter.SetRoute(Direction.Right, 3);

            sorter.SetModulo(2);
            Assert.AreEqual(1, sorter.GetRoute(Direction.Up), "남는 물류는 그대로");
            Assert.AreEqual(0, sorter.GetRoute(Direction.Right), "3번 물류는 빈칸으로");
        }

        [Test]
        public void Settings_KeepModuloAndThirdRoute()
        {
            var sorter = NewSorter();
            sorter.SetModulo(3);
            sorter.SetRoute(Direction.Down, 3);
            var saved = new Dictionary<string, float>();
            sorter.WriteSettings(saved);

            var restored = NewSorter();
            restored.ReadSettings(saved);
            Assert.AreEqual(3, restored.Modulo);
            Assert.AreEqual(3, restored.GetRoute(Direction.Down), "N을 먼저 읽어야 3번 물류가 살아남는다");
        }
    }
}
