using System;
using System.Linq;
using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 1단계: 물건 종류 6개와 물건 목록.
    ///  - 물건 번호(ItemType 값)가 0~5로 고정인가 — 해시 분류기(번호 % N)가 이 값을 쓴다
    ///  - 실제 BalanceConfig 에셋의 물건 목록이 설계표(도서·장난감·통조림·우유·계란·생수)와 같은가
    /// </summary>
    public class ItemCatalogTests
    {
        private const string DatabasePath = "Assets/_Project/Data/GameDatabase.asset";

        [Test]
        public void ItemNumbers_AreFixedZeroToFive()
        {
            var types = (ItemType[])Enum.GetValues(typeof(ItemType));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, types.Select(t => (int)t).ToArray());
        }

        [Test]
        public void Find_ReturnsSpec_AndNameFallsBackToLetter()
        {
            var catalog = new ItemCatalog();
            Assert.AreEqual(3, catalog.Find(ItemType.D).Number);

            catalog.Items.RemoveAll(s => s.Type == ItemType.F);
            Assert.IsNull(catalog.Find(ItemType.F));
            Assert.AreEqual("F", catalog.NameOf(ItemType.F));
        }

        [Test]
        public void RealData_CatalogMatchesDesign()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            Assert.IsNotNull(db, DatabasePath + " 없음");
            var catalog = db.Balance.Items;

            var types = (ItemType[])Enum.GetValues(typeof(ItemType));
            Assert.AreEqual(types.Length, catalog.Items.Count, "종류마다 한 줄");
            foreach (var t in types)
                Assert.IsNotNull(catalog.Find(t), t + " 없음");

            void Check(ItemType t, string name, OrderKind kind, bool perishable)
            {
                var s = catalog.Find(t);
                Assert.AreEqual(name, s.DisplayName, t + " 이름");
                Assert.AreEqual(kind, s.OrderKind, t + " 주문 방식");
                Assert.AreEqual(perishable, s.IsPerishable, t + " 유통기한");
            }

            Check(ItemType.A, "도서", OrderKind.Lifo, false);
            Check(ItemType.B, "장난감", OrderKind.Any, false);
            Check(ItemType.C, "통조림", OrderKind.Fifo, false);
            Check(ItemType.D, "우유", OrderKind.Expiry, true);
            Check(ItemType.E, "계란", OrderKind.Expiry, true);
            Check(ItemType.F, "생수", OrderKind.Fifo, false);

            // 임박순 물건은 유통기한이 여러 종류여야 한다. 하나뿐이면 임박순 = 선입선출이라 힙이 필요 없다.
            Assert.Greater(catalog.Find(ItemType.D).Lifetimes.Distinct().Count(), 1, "우유 유통기한 종류");
        }
    }
}
