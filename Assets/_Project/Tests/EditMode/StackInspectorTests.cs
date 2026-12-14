using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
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
            _view.Tick(stack, 1.4f);
            Assert.AreEqual(target, Slot(2).rectTransform.anchoredPosition.y);

            stack.Take(second);
            _view.Load(stack, second, 2f);
            Assert.AreSame(first, stack.GetDisplayOrder()[0]);
            Assert.AreEqual("CargoATop", Slot(1).sprite.name);
            Assert.IsFalse(Slot(2).gameObject.activeSelf);
            var exit = _view.transform.Find("Outgoing").GetComponent<Image>();
            _view.Tick(stack, 2.1f);
            Assert.IsTrue(exit.gameObject.activeSelf);
            Assert.Greater(exit.rectTransform.anchoredPosition.y, target);
            Assert.That(exit.color.a, Is.InRange(0.01f, 0.99f));
            _view.Tick(stack, 2.4f);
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
            Assert.AreEqual("CargoB", Slot(1).sprite.name);
            Assert.Greater(Slot(1).rectTransform.anchoredPosition.y, floor);
            _view.Tick(stack, 1.5f);
            Assert.AreEqual(floor, Slot(1).rectTransform.anchoredPosition.y);
            Assert.AreEqual("CargoBTop", Slot(6).sprite.name);

            stack.Take(item);
            _view.Load(stack, item, 2f);
            Assert.AreEqual("CargoATop", Slot(6).sprite.name);
            _view.Render(new StackContainer(30));
            Assert.IsFalse(_view.transform.Find("Outgoing").gameObject.activeSelf);
            for (int i = 1; i <= 6; i++) Assert.IsFalse(Slot(i).gameObject.activeSelf);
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
