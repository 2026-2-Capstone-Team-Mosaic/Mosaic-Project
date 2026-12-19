using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Mosaic.Tests
{
    public class FacilityInspectorPanelTests
    {
        private GameObject _panel;

        private T Open<T>(string name) where T : MonoBehaviour
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{name}Inspector.prefab");
            _panel = Object.Instantiate(prefab);
            Assert.AreEqual(new Vector2(380, 792), ((RectTransform)_panel.transform).sizeDelta);
            return _panel.GetComponent<T>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_panel != null) Object.DestroyImmediate(_panel);
        }

        private string Header => _panel.transform.Find("HeaderValue").GetComponent<TMP_Text>().text;

        private float Width(string path) => ((RectTransform)_panel.transform.Find(path)).sizeDelta.x;

        [Test]
        public void Heap_ShowsDeadlineOrderAndTracksSifting()
        {
            var view = Open<HeapInspectorView>("Heap");
            var heap = new HeapContainer(30);
            foreach (int life in new[] { 8, 17, 12, 32, 21, 26 })
                heap.TryInsert(TestItems.MakeItem(life, 0, life));
            string Read(string path) => _panel.transform.Find(path).GetComponent<TMP_Text>().text;
            view.Render(heap);
            Assert.AreEqual("A0", Read("Summary/Top"));
            Assert.AreEqual("1개", Read("Summary/Life"));
            var item = TestItems.MakeItem(7, 1, 4, ItemType.B);
            heap.TryInsert(item);
            view.Store(heap, item, 1);
            Assert.AreEqual("입고", Read("Operation"));
            Assert.AreEqual("B1", Read("Summary/Top"));
            Assert.AreEqual("2개", Read("Summary/Life"));
            Assert.AreEqual(340f * 7 / 30, Width("CapacityFill"), .01f);
            view.Tick(heap, 1.6f);
            Assert.AreEqual("SIFT UP", Read("Operation"));
            var toggle = _panel.transform.Find("ToggleInventory").GetComponent<UnityEngine.UI.Button>();
            toggle.onClick.Invoke();
            StringAssert.Contains("B1", Read("Inventory/Row0"));
            Assert.AreEqual("1 / 2", Read("Inventory/Page"));
            view.Tick(heap, 2.5f);
            heap.Take(item);
            view.Tick(heap, 3);
            Assert.AreEqual("출고", Read("Operation"));
            Assert.AreEqual("1 / 1", Read("Inventory/Page"));
            toggle.onClick.Invoke();
            Assert.AreEqual("A0", Read("Summary/Top"));
        }

        [Test]
        public void Array_MetersFollowOccupancyAndChangesAtSameCount()
        {
            var spec = TestWorld.Spec("basic", FacilityTypeKeys.StorageBasic);
            var catalog = TestWorld.Catalog();
            catalog.Add(spec);
            var session = new GameSession(new GameSessionSetup
            {
                IsPlayground = true, Catalog = catalog, Map = new MapLayout { Width = 8, Height = 6 },
                Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>())
            });
            session.StartNewGame();
            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(spec, new GridPos(3, 2), Direction.Right, out var facility));
            var stock = (BasicContainer)((StorageFacility)facility).Container;
            var selection = new SelectionModel();
            selection.Select(facility);
            var view = Open<ArrayInspectorView>("Array");
            view.Show(new ViewContext(session, null, null, null, selection), stock);
            Assert.IsNull(stock.Program);
            Assert.AreEqual("미적용", Header);
            Assert.AreEqual(-445f, ((RectTransform)_panel.transform.Find("CapacityTrack")).anchoredPosition.y);
            Assert.AreEqual(0, Width("MixA"));
            Assert.AreEqual(0, Width("MixB"));
            var a = TestItems.MakeItem(1, 0, 100);
            stock.TryInsert(a);
            stock.TryInsert(TestItems.MakeItem(2, 0, 100, ItemType.B));
            view.SendMessage("Update");
            Assert.AreEqual(340f / 3, Width("CapacityFill"), .01f);
            Assert.AreEqual(170, Width("MixA"));
            stock.Take(a);
            var b = TestItems.MakeItem(3, 0, 100, ItemType.B);
            stock.TryInsert(b);
            view.SendMessage("Update");
            Assert.AreEqual(0, Width("MixA"));
            Assert.AreEqual(340, Width("MixB"));
            stock.Take(b);
            stock.TryInsert(TestItems.MakeItem(4, 0, 100, ItemType.F));
            view.SendMessage("Update");
            Assert.AreEqual(170, Width("MixB"));
            Assert.AreEqual(170, Width("MixF"));
            Assert.IsTrue(ArraySortProgram.TryParse("A007f017e027c", out var program));
            stock.SetProgram(program);
            view.SendMessage("Update");
            Assert.AreEqual("선택 정렬", Header);
        }

        [Test]
        public void Hash_OnlyCompletedPassagesFillTheOutputBar()
        {
            var spec = TestWorld.Spec("hash", FacilityTypeKeys.HashSorter);
            spec.FootprintDepth = 2;
            spec.Capacity = 1;
            var catalog = TestWorld.Catalog();
            catalog.Add(spec);
            var day = TestWorld.Day1();
            day.UnlockFacilityIds.Add("hash");
            day.Orders.Clear();
            day.Inbound.Clear();
            var session = new GameSession(new GameSessionSetup
            {
                Catalog = catalog, Map = new MapLayout { Width = 8, Height = 6 },
                Days = new ScriptedDayProvider(new[] { day })
            });
            session.StartNewGame();
            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(spec, new GridPos(2, 2), Direction.Right, out var facility));
            var hash = (HashSorterFacility)facility;
            Assert.AreEqual(BuildCheck.Ok, session.Placement.TryBuild(session.FindSpec("belt"),
                new GridPos(4, 2), Direction.Right, out _));
            var context = new ViewContext(session, null, null, null, new SelectionModel());
            var view = Open<HashInspectorView>("Hash");
            view.Show(context, hash);
            Assert.AreEqual("Hash : 3", Header);
            var samples = _panel.transform.Find("Preview").GetComponentsInChildren<UnityEngine.UI.Button>();
            Assert.AreEqual(6, samples.Length);
            samples[5].onClick.Invoke();
            view.SendMessage("LateUpdate");
            InspectorBoxAssert.Is(_panel.transform.Find("Cargo").GetComponent<UnityEngine.UI.Image>(), ItemType.F, true);
            Assert.IsTrue(hash.SetDivisor(2));
            view.SendMessage("LateUpdate");
            Assert.AreEqual("Hash : 2", Header);
            Assert.IsTrue(_panel.transform.Find("Preview").gameObject.activeSelf);
            Assert.IsFalse(_panel.transform.Find("Distribution").gameObject.activeSelf);
            Assert.IsTrue(session.StartRun());
            view.Show(context, hash);
            Assert.IsFalse(_panel.transform.Find("Preview").gameObject.activeSelf);
            Assert.IsTrue(_panel.transform.Find("Distribution").gameObject.activeSelf);
            Assert.IsTrue(hash.TryAccept(TestItems.MakeItem(1, 0, 100, ItemType.B), Direction.Left));
            view.SendMessage("LateUpdate");
            for (int i = 0; i < 3; i++) Assert.AreEqual(0, Width($"Distribution/Output{i}"));
            hash.Tick(2);
            view.SendMessage("LateUpdate");
            Assert.AreEqual(1, hash.Total);
            Assert.AreEqual(340, Width("Distribution/Output1"));
            Assert.AreEqual(0, Width("Distribution/Output0"));
        }
    }
}
