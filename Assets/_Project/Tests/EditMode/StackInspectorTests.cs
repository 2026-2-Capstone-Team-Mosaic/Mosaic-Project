using System.Linq;
using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Tests
{
    public class StackInspectorTests
    {
        private StackInspectorView _view;

        [SetUp]
        public void Create()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/StackInspector.prefab");
            Assert.IsNotNull(prefab);
            _view = Object.Instantiate(prefab).GetComponent<StackInspectorView>();
            Assert.IsNotNull(_view);
        }

        [TearDown]
        public void Dispose()
        {
            if (_view != null) Object.DestroyImmediate(_view.gameObject);
        }

        private Image Slot(int n) => _view.transform.Find($"Slot {n}").GetComponent<Image>();

        private string Read(string path) => _view.transform.Find(path).GetComponent<TMP_Text>().text;
        private void Click(string path) => _view.transform.Find(path).GetComponent<Button>().onClick.Invoke();

        [Test]
        public void Summary_UsesFullStockAndSimulationTime()
        {
            var stack = new StackContainer(30);
            _view.Render(stack);
            Assert.AreEqual("0 / 30", Read("Capacity"));
            Assert.AreEqual("-", Read("Summary/Top"));
            Assert.IsFalse(_view.transform.Find("TopMarker").gameObject.activeSelf);
            for (int i = 1; i <= 30; i++)
                stack.TryInsert(TestItems.MakeItem(i, 1f, 100f, i <= 20 ? ItemType.A : ItemType.B));
            _view.Render(stack, now: 4f);
            Assert.AreEqual("30 / 30", Read("Capacity"));
            Assert.AreEqual("B1", Read("Summary/Top"));
            Assert.AreEqual("3초", Read("Summary/Age"));
            Assert.AreEqual("97초", Read("Summary/Life"));
            Assert.AreEqual("A   20개", Read("Summary/CountA"));
            Assert.AreEqual("B   10개", Read("Summary/CountB"));
            Assert.AreEqual("아래에 24개 더 있음", Read("Hidden"));
            Assert.IsTrue(_view.transform.Find("TopMarker").gameObject.activeSelf);
        }

        [Test]
        public void Inventory_ShowsTopFirstAndClampsPageAfterPickup()
        {
            var stack = new StackContainer(30);
            for (int i = 1; i <= 7; i++) stack.TryInsert(TestItems.MakeItem(i, 0, 9999, i == 7 ? ItemType.B : ItemType.A));
            _view.ShowLifetimes = false;
            _view.Render(stack);
            Assert.AreEqual("없음", Read("Summary/Life"));
            Click("ToggleInventory");
            StringAssert.Contains("B1", Read("Inventory/Row0"));
            Click("Inventory/Next");
            Assert.AreEqual("2 / 2", Read("Inventory/Page"));
            StringAssert.Contains("A0", Read("Inventory/Row0"));
            Assert.AreEqual(7, stack.Count);
            stack.Take(stack.GetDisplayOrder()[0]);
            _view.Tick(stack, 1f);
            Assert.AreEqual("1 / 1", Read("Inventory/Page"));
            StringAssert.Contains("A0", Read("Inventory/Row0"));
            Click("ToggleInventory");
            Assert.AreEqual("A0", Read("Summary/Top"));
        }

        [Test]
        public void Feedback_DistinguishesTopPickupFromDiscardAndMiddleRemoval()
        {
            var stack = new StackContainer(30);
            var first = TestItems.MakeItem(1, 0, 100);
            var second = TestItems.MakeItem(2, 0, 100);
            var third = TestItems.MakeItem(3, 1, 100);
            stack.TryInsert(first);
            stack.TryInsert(second);
            _view.Render(stack);
            stack.TryInsert(third);
            _view.Store(stack, third, 1f);
            Assert.AreEqual("PUSH", Read("Operation"));
            stack.Take(first);
            _view.Tick(stack, 2f);
            Assert.AreEqual("", Read("Operation"));
            stack.Take(third);
            _view.Discard(third);
            _view.Tick(stack, 3f);
            Assert.AreEqual("", Read("Operation"));
            stack.Take(second);
            _view.Tick(stack, 4f);
            Assert.AreEqual("POP", Read("Operation"));
            _view.Tick(stack, 5f);
            Assert.AreEqual("", Read("Operation"));
        }

        [Test]
        public void EmptyThenFull_ShowsOnlyNewestSix_WithoutChangingInventory()
        {
            var stack = new StackContainer(30);
            _view.Render(stack);
            for (int i = 1; i <= 6; i++) Assert.IsFalse(Slot(i).gameObject.activeSelf);

            for (int i = 1; i <= 30; i++)
                stack.TryInsert(TestItems.MakeItem(i, i, 100, i == 25 || i == 30 ? ItemType.B : ItemType.A));

            _view.Render(stack);
            Assert.AreEqual(30, stack.Count);
            for (int i = 1; i <= 6; i++) Assert.IsTrue(Slot(i).gameObject.activeSelf);
            Assert.AreEqual("CargoB", Slot(1).sprite.name);
            Assert.AreEqual("CargoA", Slot(5).sprite.name);
            Assert.AreEqual("CargoBTop", Slot(6).sprite.name);
            stack.Take(stack.GetDisplayOrder()[0]);
            _view.Render(stack);
            Assert.AreEqual("CargoA", Slot(1).sprite.name);
            Assert.AreEqual("CargoB", Slot(2).sprite.name);
            Assert.AreEqual("CargoATop", Slot(6).sprite.name);
        }

        [Test]
        public void SameColorArrivalAndPickup_FollowSimulationTimeAndRevealNextTop()
        {
            var stack = new StackContainer(30);
            var first = TestItems.MakeItem(1, 0, 100);
            var second = TestItems.MakeItem(2, 0, 100);
            stack.TryInsert(first);
            _view.Render(stack);
            float target = Slot(2).rectTransform.anchoredPosition.y;
            stack.TryInsert(second);
            _view.Store(stack, second, 1f);
            Assert.AreEqual("CargoA", Slot(1).sprite.name);
            _view.Tick(stack, 1.1f);
            float middle = Slot(2).rectTransform.anchoredPosition.y;
            Assert.Greater(middle, target);
            _view.Tick(stack, 1.1f);
            Assert.AreEqual(middle, Slot(2).rectTransform.anchoredPosition.y);
            _view.Tick(stack, 1f + ArrayPlayback.ArrivalSeconds + .01f);
            Assert.AreEqual(target, Slot(2).rectTransform.anchoredPosition.y);

            stack.Take(second);
            _view.Tick(stack, 2f);
            Assert.AreSame(first, stack.GetDisplayOrder()[0]);
            Assert.AreEqual("CargoATop", Slot(1).sprite.name);
            Assert.IsFalse(Slot(2).gameObject.activeSelf);
            var exit = _view.transform.Find("Outgoing").GetComponent<Image>();
            _view.Tick(stack, 2.1f);
            Assert.IsTrue(exit.gameObject.activeSelf);
            Assert.Greater(exit.rectTransform.anchoredPosition.y, target);
            Assert.That(exit.color.a, Is.InRange(0.01f, 0.99f));
            _view.Tick(stack, 2f + ArrayPlayback.ArrivalSeconds + .01f);
            Assert.IsFalse(exit.gameObject.activeSelf);
        }

        [Test]
        public void SeventhArrival_ShiftsVisibleItems_AndSwitchingCancelsExit()
        {
            var stack = new StackContainer(30);
            for (int i = 1; i <= 6; i++)
                stack.TryInsert(TestItems.MakeItem(i, 0, 100, i == 2 ? ItemType.B : ItemType.A));
            _view.Render(stack);
            float floor = Slot(1).rectTransform.anchoredPosition.y;
            var item = TestItems.MakeItem(7, 1, 100, ItemType.B);
            stack.TryInsert(item);
            _view.Store(stack, item, 1f);
            Assert.IsNull(_view.transform.Find("Outgoing"));
            Assert.AreEqual("CargoB", Slot(1).sprite.name);
            Assert.Greater(Slot(1).rectTransform.anchoredPosition.y, floor);
            _view.Tick(stack, 1f + ArrayPlayback.ArrivalSeconds + .01f);
            Assert.AreEqual(floor, Slot(1).rectTransform.anchoredPosition.y);
            Assert.AreEqual("CargoBTop", Slot(6).sprite.name);

            stack.Take(item);
            _view.Tick(stack, 2f);
            Assert.AreEqual("CargoATop", Slot(6).sprite.name);
            _view.Render(new StackContainer(30));
            Assert.IsFalse(_view.transform.Find("Outgoing").gameObject.activeSelf);
            for (int i = 1; i <= 6; i++) Assert.IsFalse(Slot(i).gameObject.activeSelf);
        }

        [Test]
        public void OverlappingPickups_KeepBothExitsUntilTheirOwnEnd()
        {
            var stack = new StackContainer(30);
            var lower = TestItems.MakeItem(1, 0, 100, ItemType.A);
            var upper = TestItems.MakeItem(2, 0, 100, ItemType.B);
            stack.TryInsert(lower);
            stack.TryInsert(upper);
            _view.Render(stack);

            stack.Take(upper);
            _view.Tick(stack, 1f);
            stack.Take(lower);
            _view.Tick(stack, 1.1f);
            var exits = _view.GetComponentsInChildren<Image>().Where(i => i.name == "Outgoing").ToArray();
            Assert.AreEqual(2, exits.Length);
            Assert.IsFalse(Slot(1).gameObject.activeSelf);
            var first = exits.Single(i => i.sprite.name == "CargoBTop");
            var second = exits.Single(i => i.sprite.name == "CargoATop");
            _view.Tick(stack, 1f + ArrayPlayback.ArrivalSeconds + .05f);
            Assert.IsFalse(first.gameObject.activeSelf);
            Assert.IsTrue(second.gameObject.activeSelf);
            _view.Tick(stack, 1.1f + ArrayPlayback.ArrivalSeconds + .05f);
            Assert.IsFalse(second.gameObject.activeSelf);
        }

        [Test]
        public void TwoPickupsInOneFrame_ExcludeDiscardsAndHiddenStock()
        {
            var stack = new StackContainer(30);
            var items = Enumerable.Range(1, 8).Select(i => TestItems.MakeItem(i, 0, 100)).ToArray();
            foreach (var item in items) stack.TryInsert(item);
            _view.Render(stack);
            stack.Take(items[4]);
            _view.Discard(items[4]);
            stack.Take(items[7]);
            stack.Take(items[6]);
            _view.Tick(stack, 1f);
            Assert.AreEqual(2, _view.GetComponentsInChildren<Image>().Count(i => i.name == "Outgoing"));
            Assert.AreEqual(5, stack.Count);
            Assert.AreEqual("CargoATop", Slot(5).sprite.name);
            Assert.IsFalse(Slot(6).gameObject.activeSelf);
        }

        [Test]
        public void SwitchingStacks_ClearsUnusedSlots_AndCloseClearsSelection()
        {
            var stack = new StackContainer(30);
            stack.TryInsert(TestItems.MakeItem(1, 0, 100));
            var storage = new StorageFacility(TestWorld.Spec("stack", FacilityTypeKeys.StorageStack), stack);
            var selection = new SelectionModel();
            _view.Bind(selection);
            selection.Select(storage);
            _view.Render(stack);
            Assert.AreEqual("CargoATop", Slot(1).sprite.name);
            for (int i = 2; i <= 6; i++) Assert.IsFalse(Slot(i).gameObject.activeSelf);
            _view.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsNull(selection.Selected);
        }
    }
}
