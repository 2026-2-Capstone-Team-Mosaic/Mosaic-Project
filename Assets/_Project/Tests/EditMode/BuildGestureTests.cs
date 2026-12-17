using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class BuildGestureTests
    {
        private GameSession _session;
        private PlacementService _placement;
        private GridPlacementStroke _stroke;
        private FacilitySpec _belt;

        [SetUp]
        public void SetUp()
        {
            _session = TestWorld.CreateSession();
            _session.StartNewGame();
            _placement = _session.Placement;
            _stroke = new GridPlacementStroke(_placement, _session.Grid);
            _belt = _session.FindSpec("belt");
        }

        private BeltFacility Belt(int x, int y = 0) => _session.Grid.Get(new GridPos(x, y)) as BeltFacility;
        private void Begin(int x, int y = 0, Direction facing = Direction.Right)
            => _stroke.BeginConveyorStroke(_belt, x + 0.5, y + 0.5, facing);
        private void Move(int x, int y = 0) => _stroke.ContinueStroke(x + 0.5, y + 0.5, Direction.Right);
        private void Line(int start, int end)
        {
            Begin(start);
            Move(end);
            _stroke.EndStroke();
        }

        [Test]
        public void Expansion_PreservesUndoRedoDocksAndExtendedBelt()
        {
            var map = new MapLayout { Width = 16, Height = 9, ExpansionRings = 1 };
            map.Fixed.Add(new FixedPlacement { FacilityId = "inbound", Position = new GridPos(0, 4) });
            foreach (int y in new[] { 2, 6 })
                map.Fixed.Add(new FixedPlacement { FacilityId = "outbound", Position = new GridPos(15, y) });
            var s = new GameSession(new GameSessionSetup
            {
                IsPlayground = true, Map = map, Catalog = TestWorld.Catalog(),
                Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>())
            });
            s.StartNewGame();
            var p = s.Placement;
            void Place(GridPos pos)
            {
                p.BeginEdit();
                Assert.AreEqual(BuildCheck.Ok, p.TryBuild(s.FindSpec("belt"), pos, Direction.Right, out _));
                p.FinishEdit();
            }

            var first = new GridPos(5, 7);
            var second = new GridPos(10, 8);
            Place(first);
            Place(second);
            Assert.IsTrue(p.Undo());
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(0, 1)));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(3, 1)));
            Assert.IsTrue(s.Expansion.TryUnlock(new GridPos(1, 2)));
            Assert.IsTrue(p.Redo());
            Assert.IsNotNull(s.Grid.Get(second));
            Assert.IsTrue(p.Undo());
            Assert.IsTrue(p.Undo());
            Assert.IsNull(s.Grid.Get(first));
            Assert.IsFalse(p.Undo());
            Assert.AreEqual(120f, s.Economy.Money);
            Assert.IsTrue(s.Grid.IsOwned(new GridPos(5, 14)));
            Assert.IsInstanceOf<InboundFacility>(s.Grid.Get(new GridPos(0, 7)));
            foreach (int y in new[] { 5, 9 })
                Assert.IsInstanceOf<OutboundFacility>(s.Grid.Get(new GridPos(23, y)));
            Assert.AreEqual(4, s.Grid.OfType<BeltFacility>().Count());
            var end = (BeltFacility)s.Grid.Get(new GridPos(4, 7));
            Assert.IsFalse(end.Connections.HasFlag(ConveyorConnections.Right));
            Assert.IsTrue(p.Redo());
            Assert.IsTrue(end.Connections.HasFlag(ConveyorConnections.Right));
            Assert.IsTrue(((BeltFacility)s.Grid.Get(first)).Connections.HasFlag(ConveyorConnections.Left));
            Assert.IsTrue(p.Redo());
            var extra = new GridPos(5, 14);
            Place(extra);
            Assert.IsTrue(p.Undo());
            Assert.IsNull(s.Grid.Get(extra));
            Assert.IsTrue(p.Redo());
            Assert.IsNotNull(s.Grid.Get(extra));
            Assert.AreEqual(120f, s.Economy.Money);
        }

        [Test]
        public void History_OnlyReversesEditCostAndKeepsUnaffordableRedo()
        {
            var initial = _session.Economy.Money;
            Line(0, 2);
            float cost = initial - _session.Economy.Money;
            Assert.Greater(cost, 0);
            _session.Economy.Earn(7, "test");
            Assert.IsTrue(_placement.Undo());
            Assert.AreEqual(initial + 7, _session.Economy.Money);
            Assert.IsTrue(_session.Economy.TrySpend(initial + 7, "test"));
            Assert.IsFalse(_placement.Redo());
            Assert.IsNull(Belt(0));
            _session.Economy.Earn(cost, "test");
            Assert.IsTrue(_placement.Redo());
            Assert.AreEqual(0f, _session.Economy.Money);
        }

        [Test]
        public void Splitter_ReplacesCornerInOneEdit_AndRoutesToBothBranches()
        {
            Begin(1, 1);
            Move(2, 1);
            Move(2, 2);
            Move(3, 2);
            _stroke.EndStroke();
            Begin(2, 0, Direction.Down);
            _stroke.EndStroke();

            var corner = Belt(2, 1);
            var pos = corner.Position;
            var splitter = TestWorld.Spec("splitter", FacilityTypeKeys.Splitter, 10);
            _placement.SetUnlocked(new[] { splitter.Id });
            float price = splitter.BuildCost - _belt.BuildCost;
            _session.Economy.TrySpend(_session.Economy.Money - price, "test");
            Assert.AreEqual(BuildCheck.Ok, _placement.CanBuild(splitter, pos, Direction.Right));
            Assert.AreSame(corner, Belt(2, 1));
            Assert.AreEqual(price, _session.Economy.Money);

            _placement.BeginEdit();
            Assert.AreEqual(BuildCheck.Ok, _placement.TryBuild(splitter, pos, Direction.Right, out var built));
            _placement.FinishEdit();
            Assert.IsInstanceOf<SplitterFacility>(built);
            Assert.AreEqual(0f, _session.Economy.Money);
            Assert.IsFalse(_placement.Conveyors.TryGetFlow(pos, out _));
            Assert.AreEqual(ConveyorConnections.Right, Belt(2, 2).Connections);
            Assert.AreEqual(ConveyorShape.Curve, _placement.Conveyors.GetVisualConnections(Belt(2, 2)).GetShape());
            Assert.AreEqual(ConveyorShape.Straight, _placement.Conveyors.GetVisualConnections(Belt(1, 1)).GetShape());

            Assert.IsTrue(_placement.Undo());
            Assert.AreEqual(price, _session.Economy.Money);
            Assert.AreSame(corner, Belt(2, 1));
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Up, corner.Connections);
            Assert.AreEqual(ConveyorConnections.Right, Belt(1, 1).Connections);
            Assert.AreEqual(ConveyorConnections.Down | ConveyorConnections.Right, Belt(2, 2).Connections);
            Assert.IsTrue(_placement.Redo());
            Assert.AreSame(built, _session.Grid.Get(pos));
            Assert.AreEqual(0f, _session.Economy.Money);

            float dt = _session.Settings.Belt.SecondsPerTile;
            for (int id = 1; id <= 2; id++)
            {
                Assert.IsTrue(Belt(1, 1).TryAccept(TestItems.MakeItem(id, 0, 100), Direction.Left));
                Belt(1, 1).Tick(dt);
                built.Tick(dt);
            }
            Assert.AreEqual(1, Belt(2, 2).Transits.Single().Item.Id);
            Assert.AreEqual(2, Belt(2, 0).Transits.Single().Item.Id);
        }

        [Test]
        public void Splitter_FailedReplacementPreservesBeltAndMoney()
        {
            Line(1, 3);
            var belt = Belt(2);
            var pos = belt.Position;
            var splitter = TestWorld.Spec("splitter", FacilityTypeKeys.Splitter, 10);
            Assert.AreEqual(BuildCheck.Occupied, _placement.CanBuild(_session.FindSpec("stack"), pos));
            Assert.AreEqual(BuildCheck.Locked, _placement.TryBuild(splitter, pos, Direction.Up, out _));
            _placement.SetUnlocked(new[] { splitter.Id });
            Assert.AreEqual(BuildCheck.Occupied, _placement.CanBuild(splitter, new GridPos(0, 1)));
            _belt.Removable = false;
            Assert.AreEqual(BuildCheck.NotRemovable, _placement.TryBuild(splitter, pos, Direction.Up, out _));
            _belt.Removable = true;
            _session.Economy.TrySpend(_session.Economy.Money - 7, "test");
            Assert.AreEqual(BuildCheck.NotEnoughMoney, _placement.CanBuild(splitter, pos));
            Assert.AreEqual(BuildCheck.NotEnoughMoney, _placement.TryBuild(splitter, pos, Direction.Up, out _));
            Assert.AreEqual(7f, _session.Economy.Money);
            Assert.AreSame(belt, Belt(2));
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, belt.Connections);
        }

        [Test]
        public void Splitter_FreeBuildReplacesStraightBeltWithSelectedFacing()
        {
            var catalog = TestWorld.Catalog();
            var splitter = TestWorld.Spec("splitter", FacilityTypeKeys.Splitter, 10);
            catalog.Add(splitter);
            var sandbox = new GameSession(new GameSessionSetup
            {
                IsPlayground = true,
                Catalog = catalog,
                Map = new MapLayout { Width = 8, Height = 3 },
                Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>()),
            });
            sandbox.StartNewGame();
            int transactions = 0;
            sandbox.Events.MoneyChanged += (_, _, _) => transactions++;
            var pos = new GridPos(1, 1);
            var placement = sandbox.Placement;
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuild(sandbox.FindSpec("belt"), pos, Direction.Up, out _));
            Assert.AreEqual(BuildCheck.Ok, placement.TryBuild(splitter, pos, Direction.Left, out var built));
            Assert.AreEqual(Direction.Left, built.Facing);
            Assert.AreEqual(BuildCheck.Occupied, placement.CanBuild(splitter, pos));
            Assert.AreEqual(0, transactions);
        }

        [Test]
        public void PreviewAndClick_BridgeTwoRuns_WithoutMutatingEitherDuringPreview()
        {
            Line(0, 1);
            Line(3, 4);
            float money = _session.Economy.Money;
            var gap = new GridPos(2, 0);
            var preview = _placement.Conveyors.PreviewBelt(gap, Direction.Right);
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, preview.Connections);
            Assert.AreEqual(ConveyorConnections.Left, Belt(1).Connections);
            Assert.AreEqual(ConveyorConnections.Right, Belt(3).Connections);
            Assert.IsNull(Belt(2));
            Assert.AreEqual(money, _session.Economy.Money);

            Line(2, 2);
            Assert.AreEqual(preview.Connections, Belt(2).Connections);
            Assert.AreEqual(preview.Connections, Belt(1).Connections);
            Assert.AreEqual(preview.Connections, Belt(3).Connections);
            Assert.IsTrue(Belt(2).TryAccept(TestItems.MakeItem(1, 0, 100), Direction.Left));
            Assert.IsTrue(Belt(3).TryAccept(TestItems.MakeItem(2, 0, 100), Direction.Left));
        }

        [Test]
        public void NewRun_AutoConnectsCompatibleEndsOnly()
        {
            Line(0, 1);
            Line(2, 3);
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, Belt(2).Connections);
            Begin(4, 0, Direction.Left);
            _stroke.EndStroke();
            Assert.AreEqual(ConveyorConnections.None, Belt(4).Connections);
            Assert.AreEqual(ConveyorConnections.Left, Belt(3).Connections);
            Assert.AreEqual(Direction.Right, Belt(3).Flow.OutputSide);
        }

        [Test]
        public void VerticalExtension_UsesDragDirectionAndKeepsExistingOutput()
        {
            Begin(6, 0, Direction.Up);
            _stroke.EndStroke();
            Begin(6, 1);
            Move(6, 2);
            _stroke.EndStroke();
            Assert.AreEqual(ConveyorConnections.Up, Belt(6).Connections);
            Assert.AreEqual(ConveyorFlow.Straight(Direction.Up), Belt(6, 1).Flow);
            Assert.AreEqual(ConveyorConnections.Up | ConveyorConnections.Down, Belt(6, 1).Connections);
        }

        [Test]
        public void BeltEnd_FollowsSecondCellOfStorageThroughRotationAndRemoval()
        {
            Begin(1, 1);
            Move(2, 1);
            _stroke.EndStroke();
            var end = Belt(2, 1);
            var links = _placement.Conveyors;
            var storage = TestWorld.Spec("basic", FacilityTypeKeys.StorageBasic);
            storage.FootprintDepth = 2;
            _placement.SetUnlocked(new[] { storage.Id });
            var anchor = new GridPos(3, 0);
            Assert.AreEqual(ConveyorShape.End, links.GetVisualConnections(end).GetShape());
            Assert.AreEqual(BuildCheck.Ok, _placement.TryBuild(storage, anchor, Direction.Up, out _));
            Assert.AreEqual(ConveyorShape.Straight, links.GetVisualConnections(end).GetShape());
            Assert.AreEqual(ConveyorConnections.Left, end.Connections);

            _placement.BeginEdit();
            Assert.AreEqual(BuildCheck.Ok, _placement.TryRotate(anchor));
            _placement.FinishEdit();
            Assert.AreEqual(ConveyorShape.End, links.GetVisualConnections(end).GetShape());
            Assert.IsTrue(_placement.Undo());
            Assert.AreEqual(ConveyorShape.Straight, links.GetVisualConnections(end).GetShape());
            Assert.AreEqual(BuildCheck.Ok, _placement.TryDemolish(anchor, out _));
            Assert.AreEqual(ConveyorShape.End, links.GetVisualConnections(end).GetShape());
        }

        [Test]
        public void BeltPreview_OpensBetweenInboundAndStorageButNotAgainstWrongSide()
        {
            var links = _placement.Conveyors;
            var pos = new GridPos(1, 1);
            var stack = _session.FindSpec("stack");
            Assert.AreEqual(BuildCheck.Ok, _placement.TryBuild(stack, new GridPos(2, 1), Direction.Up, out _));
            var preview = links.PreviewBelt(pos, Direction.Right);
            var ports = links.GetVisualConnections(pos, preview.Connections, preview.Flow);
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, ports);
            Assert.AreEqual(ConveyorConnections.None, preview.Connections);
            Begin(1, 1);
            _stroke.EndStroke();
            Assert.AreEqual(ports, links.GetVisualConnections(Belt(1, 1)));
            Assert.AreEqual(ConveyorConnections.None, Belt(1, 1).Connections);

            // 옆면에 닿거나 창고에서 꺼내는 방향, 출고구로 직접 보내는 방향은 막혀 있어야 한다.
            Assert.AreEqual(ConveyorConnections.None, links.GetVisualConnections(new GridPos(2, 0),
                ConveyorConnections.None, ConveyorFlow.Straight(Direction.Right)));
            Assert.AreEqual(ConveyorConnections.None, links.GetVisualConnections(new GridPos(3, 1),
                ConveyorConnections.None, ConveyorFlow.Straight(Direction.Right)));
        }

        [Test]
        public void BeltEnd_SorterFollowsConfiguredRoutesAndKeepsCurve()
        {
            var sorter = (RoutingSorterFacility)_placement.PlaceStarting(
                TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter), new GridPos(3, 1), Direction.Right, null);
            var links = _placement.Conveyors;
            var flow = new ConveyorFlow(Direction.Down, Direction.Right);
            var position = new GridPos(2, 1);
            var incoming = ConveyorConnections.Down;
            Assert.AreEqual(ConveyorShape.Curve, links.GetVisualConnections(position, incoming, flow).GetShape());
            int changed = 0;
            _session.Events.FacilityChanged += f => { if (f == sorter) changed++; };
            sorter.SetRoute(Direction.Left, 1);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(incoming, links.GetVisualConnections(position, incoming, flow));
            Assert.AreEqual(ConveyorShape.Straight, links.GetVisualConnections(position,
                ConveyorConnections.Left, ConveyorFlow.Straight(Direction.Left)).GetShape());
        }

        [Test]
        public void AdjacentStrokes_DeliverInboundCargoToStorage()
        {
            LineAtInbound(1);
            LineAtInbound(2);
            _placement.TryBuild(_session.FindSpec("queue"), new GridPos(3, 1), Direction.Right, out var storage);
            Assert.IsTrue(_session.StartRun());
            var queue = ((StorageFacility)storage).Container;
            for (int i = 0; i < 120 && queue.Count == 0; i++) _session.Tick(_session.Settings.TickSeconds);
            Assert.Greater(queue.Count, 0);

            void LineAtInbound(int x)
            {
                Begin(x, 1);
                _stroke.EndStroke();
            }
        }

        [Test]
        public void DragAcrossUi_DoesNotRestartAtUnrelatedCell()
        {
            Begin(0);
            Move(1);
            _stroke.BreakSegment();
            Move(5);
            _stroke.EndStroke();
            Assert.IsNull(Belt(5));
            Assert.IsNotNull(Belt(1));
        }

        [Test]
        public void Obstacle_BlocksFastAndSlowDragUntilReturningToEndpoint()
        {
            _session.Grid.Block(new GridPos(3, 0));
            Begin(1);
            Move(6);
            Move(7);
            Assert.AreEqual(new GridPos(3, 0), _stroke.BlockedCell);
            Assert.AreEqual(PlacementCheck.Blocked, _stroke.LastFailure);
            Assert.IsNotNull(Belt(2));
            for (int x = 3; x <= 7; x++) Assert.IsNull(Belt(x));
            Move(2);
            Move(2, 1);
            _stroke.EndStroke();
            Assert.IsNotNull(Belt(2, 1));
            Assert.AreEqual(Direction.Up, Belt(2).Flow.OutputSide);
        }

        [Test]
        public void Warehouse_StopsPlacementEvenWhenStrokeStartsOnIt()
        {
            var cell = new GridPos(2, 0);
            _placement.TryBuild(_session.FindSpec("queue"), cell, Direction.Right, out var warehouse);
            Line(0, 6);
            Assert.AreSame(warehouse, _session.Grid.Get(cell));
            Assert.IsNotNull(Belt(1));
            Assert.IsNull(Belt(3));
            Line(2, 6);
            Assert.IsNull(Belt(6));
        }

        [Test]
        public void InsufficientFunds_AllowBacktrackingAndChangingCourse()
        {
            _session.Economy.TrySpend(_session.Economy.Money - 2 * _belt.BuildCost, "test");
            Begin(1);
            Move(5);
            Assert.AreEqual(PlacementCheck.NotEnoughMoney, _stroke.LastFailure);
            Move(1);
            Assert.IsNull(Belt(2));
            Assert.AreEqual(_belt.BuildCost, _session.Economy.Money);
            Move(1, 1);
            _stroke.EndStroke();
            Assert.IsNotNull(Belt(1, 1));
            Assert.AreEqual(0, _session.Economy.Money);
        }

        [Test]
        public void UndoRedo_RestoreBothLinksAndChargeOncePerStroke()
        {
            Line(0, 1);
            var end = Belt(1);
            var money = _session.Economy.Money;
            Line(2, 5);
            Assert.IsTrue(_placement.Undo());
            Assert.AreSame(end, Belt(1));
            Assert.AreEqual(ConveyorConnections.Left, end.Connections);
            Assert.AreEqual(money, _session.Economy.Money);
            Assert.IsNull(Belt(2));
            Assert.IsNull(Belt(5));
            Assert.IsTrue(_placement.Redo());
            Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, end.Connections);
            Assert.AreEqual(money - 4 * _belt.BuildCost, _session.Economy.Money);
            Assert.IsFalse(_placement.Redo());
            _placement.Undo();
            Line(6, 7);
            Assert.IsFalse(_placement.Redo());
        }

        [Test]
        public void Cancel_RevertsExistingTurnAndNewTilesWithoutAddingHistory()
        {
            Line(1, 3);
            var money = _session.Economy.Money;
            Begin(2);
            Move(2, 2);
            _stroke.CancelStroke();
            Assert.AreEqual(money, _session.Economy.Money);
            Assert.IsNull(Belt(2, 1));
            Assert.AreEqual(Direction.Right, Belt(2).Facing);
            Assert.AreEqual(ConveyorConnections.Left, Belt(3).Connections);
            Assert.IsTrue(_placement.Undo());
            Assert.IsNull(Belt(2));
        }

        [Test]
        public void Removal_SkipsOtherTypesAndRestoresTickOrder()
        {
            _placement.TryBuild(_session.FindSpec("stack"), new GridPos(2, 0), Direction.Right, out var storage);
            Line(0, 1);
            Line(3, 5);
            var original = _session.Grid.Facilities.ToArray();
            var money = _session.Economy.Money;
            _stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 0.5, Direction.Right);
            Move(5);
            _stroke.EndStroke();
            Assert.AreSame(storage, _session.Grid.Get(storage.Position));
            Assert.IsNull(Belt(0));
            Assert.IsNull(Belt(5));
            Assert.IsTrue(_placement.Undo());
            CollectionAssert.AreEqual(original, _session.Grid.Facilities);
            Assert.AreEqual(money, _session.Economy.Money);
            Assert.IsTrue(_placement.Redo());
            Assert.IsNull(Belt(1));
            Assert.IsNotNull(_session.Grid.Get(storage.Position));
        }

        [Test]
        public void CancelRemoval_RestoresMoneyAndPreservesPreviousUndo()
        {
            Line(0, 4);
            var money = _session.Economy.Money;
            _stroke.BeginStroke(GridStrokeAction.Remove, 1.5, 0.5, Direction.Right);
            Move(3);
            _stroke.CancelStroke();
            Assert.AreEqual(money, _session.Economy.Money);
            for (int i = 1; i < 4; i++)
                Assert.AreEqual(ConveyorConnections.Left | ConveyorConnections.Right, Belt(i).Connections);
            Assert.IsTrue(_placement.Undo());
            Assert.IsNull(Belt(0));
        }

        [Test]
        public void FreeBuild_HistoryAndCancelDoNotRaiseMoneyEvents()
        {
            var sandbox = new GameSession(new GameSessionSetup
            {
                IsPlayground = true,
                Catalog = TestWorld.Catalog(),
                Map = new MapLayout { Width = 8, Height = 3 },
                Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>()),
            });
            sandbox.StartNewGame();
            int transactions = 0;
            sandbox.Events.MoneyChanged += (_, _, _) => transactions++;
            var stroke = new GridPlacementStroke(sandbox.Placement, sandbox.Grid);
            stroke.BeginConveyorStroke(sandbox.FindSpec("belt"), 0.5, 0.5, Direction.Right);
            stroke.ContinueStroke(5.5, 0.5, Direction.Right);
            stroke.EndStroke();
            Assert.IsTrue(sandbox.Placement.Undo());
            Assert.AreEqual(0, sandbox.Grid.Facilities.Count);
            Assert.IsTrue(sandbox.Placement.Redo());
            Assert.AreEqual(6, sandbox.Grid.Facilities.Count);
            stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 0.5, Direction.Right);
            stroke.CancelStroke();
            Assert.AreEqual(0, transactions);
        }

        [Test]
        public void MultiCellStorage_RotationAndRemovalRestoreAllOccupiedCells()
        {
            var queue = _session.FindSpec("queue");
            queue.FootprintWidth = 1;
            queue.FootprintDepth = 2;
            var origin = new GridPos(2, 0);
            var above = new GridPos(2, 1);
            var right = new GridPos(3, 0);
            Assert.AreEqual(BuildCheck.Ok, _placement.TryBuild(queue, origin, Direction.Up, out var storage));
            _placement.BeginEdit();
            Assert.AreEqual(BuildCheck.Ok, _placement.TryRotate(above));
            _placement.FinishEdit();
            Assert.AreSame(storage, _session.Grid.Get(right));
            Assert.IsTrue(_placement.Undo());
            Assert.AreSame(storage, _session.Grid.Get(above));
            Assert.IsNull(_session.Grid.Get(right));
            Assert.IsTrue(_placement.Redo());
            Assert.IsNull(_session.Grid.Get(above));
            Assert.AreSame(storage, _session.Grid.Get(right));

            _stroke.BeginStroke(GridStrokeAction.Remove, 3.5, 0.5, Direction.Right);
            _stroke.EndStroke();
            Assert.IsNull(_session.Grid.Get(origin));
            Assert.IsNull(_session.Grid.Get(right));
            Assert.IsTrue(_placement.Undo());
            Assert.AreSame(storage, _session.Grid.Get(origin));
            Assert.AreSame(storage, _session.Grid.Get(right));
            Line(6, 0);
            Assert.IsNull(Belt(1));
            Assert.AreSame(storage, _session.Grid.Get(right));
        }

        [Test]
        public void Crossing_RemovalAndUndo_RestoreBothAxesAndRespectPhaseBoundary()
        {
            Begin(1, 1);
            Move(3, 1);
            _stroke.EndStroke();
            Begin(2, 2, Direction.Down);
            Move(2, 0);
            _stroke.EndStroke();
            Assert.IsTrue(Belt(2, 1).CrossingFlow.HasValue);
            _stroke.BeginStroke(GridStrokeAction.Remove, 2.5, 2.5, Direction.Down);
            _stroke.EndStroke();
            Assert.IsFalse(Belt(2, 1).CrossingFlow.HasValue);
            _placement.Undo();
            Assert.AreEqual(ConveyorFlow.Straight(Direction.Down), Belt(2, 1).CrossingFlow);
            Assert.AreEqual(4, Belt(2, 1).Connections.Count());
            _session.StartRun();
            Assert.IsFalse(_placement.Undo());
            Assert.IsFalse(_placement.Redo());
        }
    }
}
