using System;
using Mosaic.Core;
using Mosaic.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 재실행 가능한 데모 제작 도구. Unity CLI script run으로 실행하며 게임 빌드에는 포함되지 않는다.
/// 에셋 이동 시 GUID를 보존하며 참조 없는 Box 전용 에셋만 제거한다. 미저장 씬이 있으면 중단한다.
/// </summary>
public static class BuildGridPlacementDemo
{
    public const string ScenePath = "Assets/_Project/Scenes/GridPlacementDemo.unity";
    private const string DataPath = "Assets/_Project/Data/GridPlacementDemo";
    private const string ArtPath = "Assets/_Project/Art/GridPlacementDemo";
    private const float CameraPitch = 35f;
    private const float CameraYaw = 45f;
    private const float CameraDistance = 18f;

    public static string Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Play Mode를 종료한 뒤 실행해 주세요.");
        for (int index = 0; index < SceneManager.sceneCount; index++)
            if (SceneManager.GetSceneAt(index).isDirty)
                throw new InvalidOperationException("열린 씬을 먼저 저장해 주세요. 미저장 씬은 변경하지 않습니다.");

        // NewScene 시 참조되지 않은 에셋이 언로드될 수 있으므로, 에셋 로드는 씬 생성 뒤에 한다.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "GridPlacementDemo";
        EnsureFolder(DataPath);
        EnsureFolder(ArtPath);
        EnsureFolder("Assets/_Project/Prefabs/GridPlacementDemo");

        var config = AssetDatabase.LoadAssetAtPath<GridPlacementConfig>(DataPath + "/GridPlacementConfig.asset");
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<GridPlacementConfig>();
            AssetDatabase.CreateAsset(config, DataPath + "/GridPlacementConfig.asset");
        }

        Material foundation = MaterialAt("Foundation", new Color(0.055f, 0.085f, 0.11f));
        Material floorA = MaterialAt("FloorA", new Color(0.12f, 0.18f, 0.22f));
        Material floorB = MaterialAt("FloorB", new Color(0.145f, 0.205f, 0.245f));
        Material edge = MaterialAt("ObjectBase", new Color(0.045f, 0.15f, 0.18f));
        Material arrow = MaterialAt("Direction", new Color(1f, 0.82f, 0.35f), true);
        Material ghost = MaterialAt("Preview", Color.white, true, true);
        Mesh arrowMesh = ArrowMesh();

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.74f, 0.82f);
        RenderSettings.fog = false;
        RenderSettings.skybox = null;

        var root = new GameObject("GridPlacementDemo");
        root.SetActive(false);
        var bootstrap = root.AddComponent<GridPlacementBootstrap>();
        var view = root.AddComponent<GridPlacementView>();
        var input = root.AddComponent<GridPlacementInputController>();

        float cellSize = config.CellSize;
        float width = config.Width * cellSize;
        float height = config.Height * cellSize;
        Vector3 center = config.Origin + new Vector3(width * 0.5f, 0f, height * 0.5f);
        var floorRoot = new GameObject("GridFloor").transform;
        floorRoot.SetParent(root.transform, false);
        Cube("Foundation", floorRoot, center + Vector3.down * 0.16f,
            new Vector3(width + 0.28f, 0.28f, height + 0.28f), foundation);
        for (int y = 0; y < config.Height; y++)
            for (int x = 0; x < config.Width; x++)
                Cube($"Cell_{x}_{y}", floorRoot,
                    config.Origin + new Vector3((x + 0.5f) * cellSize, -0.035f, (y + 0.5f) * cellSize),
                    new Vector3(cellSize * 0.965f, 0.07f, cellSize * 0.965f),
                    (x + y) % 2 == 0 ? floorA : floorB);

        GameObject prefab = EnsureConveyorPrefab(cellSize);
        var poolRoot = new GameObject("PreplacedObjects_conveyor").transform;
        poolRoot.SetParent(root.transform, false);
        var objects = new Transform[checked(config.Width * config.Height)];
        for (int y = 0; y < config.Height; y++)
            for (int x = 0; x < config.Width; x++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, poolRoot);
                instance.name = $"Object_{x}_{y}";
                instance.transform.position = config.Origin + new Vector3((x + 0.5f) * cellSize, 0f, (y + 0.5f) * cellSize);
                instance.SetActive(false);
                objects[y * config.Width + x] = instance.transform;
            }

        var preview = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        preview.name = "PlacementPreview_conveyor";
        preview.transform.SetParent(root.transform, false);
        Renderer[] previewRenderers = preview.GetComponentsInChildren<Renderer>(true);
        preview.SetActive(false);

        var cameraObject = new GameObject("Main Camera");
        cameraObject.transform.SetParent(root.transform, false);
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        var cameraFit = cameraObject.AddComponent<GridPlacementCamera>();
        SetReference(cameraFit, "_config", config);
        cameraObject.AddComponent<AudioListener>();
        SetCameraPose(camera, config);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.04f, 0.065f);
        camera.allowHDR = false;

        var lightObject = new GameObject("Key Light");
        lightObject.transform.SetParent(root.transform, false);
        lightObject.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.4f;
        light.color = new Color(1f, 0.94f, 0.84f);
        light.shadows = LightShadows.Soft;

        SetReference(view, "_config", config);
        SetReference(view, "_preview", preview.transform);
        SetReferences(view, "_objects", objects);
        SetReferences(view, "_previewRenderers", previewRenderers);
        SetReference(bootstrap, "_view", view);
        SetReference(bootstrap, "_input", input);
        SetReference(bootstrap, "_worldCamera", camera);
        root.SetActive(true);

        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("씬 저장에 실패했습니다.");
        // 메모리상의 연결뿐 아니라 디스크에서 복원되는 참조까지 검증한다.
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var savedBootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        if (savedBootstrap == null || savedBootstrap.View == null || savedBootstrap.View.Config == null
            || savedBootstrap.Input == null || savedBootstrap.WorldCamera == null)
            throw new InvalidOperationException("저장된 씬을 다시 연 후 참조 검증에 실패했습니다.");
        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (renderer.sharedMaterial == null)
                throw new InvalidOperationException("머티리얼 참조가 누락되었습니다: " + renderer.name);
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.Frame(new Bounds(center, new Vector3(width + 1f, 2f, height + 1f)), true);
        Selection.activeGameObject = savedBootstrap.gameObject;
        UpgradeTileSelection();
        return $"Created and reloaded {ScenePath}: {savedBootstrap.View.Config.Width} x {savedBootstrap.View.Config.Height}, {objects.Length} preplaced objects.";
    }

    public static string PrepareUiResources()
    {
        if (AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset") != null)
            return "TMP resources ready.";
        TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
        return "TMP essential resources import requested without a dialog.";
    }

    /// <summary>기존 바닥과 타일 참조를 보존하면서 종류별 모델과 하단 툴바만 추가한다.</summary>
    public static string UpgradeTileSelection()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("Edit Mode에서 데모 씬을 열어 주세요.");
        if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("열린 씬을 먼저 저장해 주세요.");
        var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font == null) throw new InvalidOperationException("TMP 기본 리소스가 없습니다.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        if (bootstrap == null || bootstrap.View == null || bootstrap.View.Config == null) throw new InvalidOperationException("기존 씬 참조가 없습니다.");
        GridPlacementView view = bootstrap.View;
        GridPlacementConfig config = view.Config;
        Transform root = bootstrap.transform;
        EnsureFolder(DataPath + "/Tiles");
        Material edge = MaterialAt("ObjectBase", new Color(0.045f, 0.15f, 0.18f));
        Material arrow = MaterialAt("Direction", new Color(1f, 0.82f, 0.35f), true);
        Material ghost = MaterialAt("Preview", Color.white, true, true);
        Mesh arrowMesh = ArrowMesh();
        GameObject stack = EnsurePlaceholderPrefab("GridCylinder", "GridStack", "CylinderBody", new Color(1f, 0.48f, 0.16f), edge, arrow, arrowMesh, config.CellSize, GridTileIconShape.Stack);
        GameObject queue = EnsurePlaceholderPrefab("GridPyramid", "GridQueue", "PyramidBody", new Color(0.63f, 0.38f, 0.95f), edge, arrow, arrowMesh, config.CellSize, GridTileIconShape.Queue);
        GameObject conveyor = EnsureConveyorPrefab(config.CellSize);
        MoveAssetIfNeeded(DataPath + "/Tiles/cylinder.asset", DataPath + "/Tiles/stack.asset");
        MoveAssetIfNeeded(DataPath + "/Tiles/pyramid.asset", DataPath + "/Tiles/queue.asset");
        var definitions = new[]
        {
            UpdatedDefinition(GridTileIds.Conveyor, "CONVEYOR", new Color(1f, 0.72f, 0.18f), conveyor, GridTileIconShape.Conveyor),
            UpdatedDefinition(GridTileIds.Stack, "STACK", new Color(1f, 0.48f, 0.16f), stack, GridTileIconShape.Stack),
            UpdatedDefinition(GridTileIds.Queue, "QUEUE", new Color(0.63f, 0.38f, 0.95f), queue, GridTileIconShape.Queue),
        };
        RenameChild(root, "PreplacedObjects_cylinder", "PreplacedObjects_stack");
        RenameChild(root, "PreplacedObjects_pyramid", "PreplacedObjects_queue");
        Transform panel = root.Find("TileSelectionCanvas/TileToolbar");
        if (panel != null)
        {
            RenameChild(panel, "Select_cylinder", "Select_stack");
            RenameChild(panel, "Select_pyramid", "Select_queue");
        }
        SetReferences(config, "_tileDefinitions", definitions);
        SetReference(config, "_previewMaterial", ghost);
        EditorUtility.SetDirty(config);
        int capacity = checked(config.Width * config.Height);
        var objects = new Transform[capacity * definitions.Length];
        var previews = new Transform[definitions.Length];
        for (int typeIndex = 0; typeIndex < definitions.Length; typeIndex++)
        {
            GridTileDefinition definition = definitions[typeIndex];
            Transform pool = root.Find("PreplacedObjects_" + definition.Id);
            if (pool == null)
            {
                pool = new GameObject("PreplacedObjects_" + definition.Id).transform;
                pool.SetParent(root, false);
            }
            for (int y = 0; y < config.Height; y++)
                for (int x = 0; x < config.Width; x++)
                {
                    string name = $"Object_{x}_{y}";
                    Transform instance = pool.Find(name);
                    if (instance != null && PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject) != definition.Prefab)
                    {
                        Object.DestroyImmediate(instance.gameObject);
                        instance = null;
                    }
                    if (instance == null)
                    {
                        instance = ((GameObject)PrefabUtility.InstantiatePrefab(definition.Prefab, pool)).transform;
                        instance.name = name;
                    }
                    instance.position = view.ToWorld(new GridPos(x, y));
                    instance.gameObject.SetActive(false);
                    objects[typeIndex * capacity + y * config.Width + x] = instance;
                }
            Transform preview = root.Find("PlacementPreview_" + definition.Id);
            if (preview != null && PrefabUtility.GetCorrespondingObjectFromSource(preview.gameObject) != definition.Prefab)
            {
                Object.DestroyImmediate(preview.gameObject);
                preview = null;
            }
            if (preview == null)
            {
                preview = ((GameObject)PrefabUtility.InstantiatePrefab(definition.Prefab, root)).transform;
                preview.name = "PlacementPreview_" + definition.Id;
                foreach (Renderer renderer in preview.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = new Material[renderer.sharedMaterials.Length];
                    for (int index = 0; index < materials.Length; index++) materials[index] = ghost;
                    renderer.sharedMaterials = materials;
                }
            }
            if (definition.Id == GridTileIds.Conveyor) ConfigureFlowArrow(preview, config.CellSize, arrow);
            preview.gameObject.SetActive(false);
            previews[typeIndex] = preview;
        }
        var firstObjects = new Transform[capacity];
        Array.Copy(objects, firstObjects, capacity);
        SetReferences(view, "_objects", firstObjects);
        SetReference(view, "_preview", previews[0]);
        SetReferences(view, "_previewRenderers", previews[0].GetComponentsInChildren<Renderer>(true));
        SetReferences(view, "_typedObjects", objects);
        SetReferences(view, "_typedPreviews", previews);
        GridTileToolbarView toolbar = ConfigureToolbar(root, definitions, font);
        SetReference(bootstrap, "_toolbar", toolbar);
        AttachPlacementHint(bootstrap, toolbar, font);
        SetReference(bootstrap.Input, "_toolbarRect", toolbar.Panel);
        foreach (string oldName in new[] { "PreplacedObjects", "PlacementPreview", "PlacementPreview_cylinder", "PlacementPreview_pyramid" })
        {
            Transform old = root.Find(oldName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        Transform oldButton = toolbar.transform.Find("Select_box");
        if (oldButton != null) Object.DestroyImmediate(oldButton.gameObject);
        var cameraFit = bootstrap.WorldCamera.GetComponent<GridPlacementCamera>();
        SetFloat(cameraFit, "_reservedBottom", 0.2f);
        bootstrap.WorldCamera.rect = new Rect(0f, 0.2f, 1f, 0.8f);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) throw new InvalidOperationException("씬 저장 실패");
        DeleteUnusedBoxAssets();
        return $"Configured Conveyor/Stack/Queue: {objects.Length} preplaced tiles, {toolbar.ButtonCount} buttons; Box removed; model prefab inheritance preserved.";
    }

    private static void MoveAssetIfNeeded(string oldPath, string newPath)
    {
        if (AssetDatabase.LoadMainAssetAtPath(newPath) != null || AssetDatabase.LoadMainAssetAtPath(oldPath) == null) return;
        string error = AssetDatabase.MoveAsset(oldPath, newPath);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
    }

    private static void RenameChild(Transform parent, string oldName, string newName)
    {
        Transform old = parent.Find(oldName);
        if (old == null || parent.Find(newName) != null) return;
        old.name = newName;
    }

    private static GridTileDefinition UpdatedDefinition(string id, string label, Color color, GameObject prefab, GridTileIconShape shape)
    {
        GridTileDefinition definition = DefinitionAt(id, label, color, prefab, shape);
        definition.name = id;
        var serialized = new SerializedObject(definition);
        serialized.FindProperty("_id").stringValue = id;
        serialized.FindProperty("_displayName").stringValue = label;
        serialized.FindProperty("_iconShape").enumValueIndex = (int)shape;
        if (serialized.FindProperty("_prefab").objectReferenceValue == null)
            serialized.FindProperty("_prefab").objectReferenceValue = prefab;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        return definition;
    }

    private static GameObject EnsurePlaceholderPrefab(string oldName, string name, string materialName, Color color,
        Material edge, Material arrow, Mesh arrowMesh, float cellSize, GridTileIconShape shape)
    {
        string path = "Assets/_Project/Prefabs/GridPlacementDemo/" + name + ".prefab";
        MoveAssetIfNeeded("Assets/_Project/Prefabs/GridPlacementDemo/" + oldName + ".prefab", path);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) prefab = EnsureTilePrefab(name, MaterialAt(materialName, color), edge, arrow, arrowMesh, cellSize, shape);
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (contents.transform.Find("Model") == null)
            {
                var model = new GameObject("Model").transform;
                model.SetParent(contents.transform, false);
                for (int index = contents.transform.childCount - 1; index >= 0; index--)
                {
                    Transform child = contents.transform.GetChild(index);
                    if (child != model) child.SetParent(model, false);
                }
                contents.name = name;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void DeleteUnusedBoxAssets()
    {
        string[] removed = { DataPath + "/Tiles/box.asset", "Assets/_Project/Prefabs/GridPlacementDemo/GridObject.prefab" };
        foreach (string path in removed)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) continue;
            foreach (string asset in AssetDatabase.GetAllAssetPaths())
            {
                if (!asset.StartsWith("Assets/", StringComparison.Ordinal) || asset == removed[0] || asset == removed[1]
                    || AssetDatabase.IsValidFolder(asset)) continue;
                foreach (string dependency in AssetDatabase.GetDependencies(asset, false))
                    if (dependency == path) throw new InvalidOperationException("다른 에셋의 Box 참조가 남아 있습니다: " + asset);
            }
            if (!AssetDatabase.DeleteAsset(path)) throw new InvalidOperationException("Box 에셋 제거 실패: " + path);
        }
    }
    private static void ConfigureFlowArrow(Transform preview, float cellSize, Material material)
    {
        Transform arrow = preview.Find("FlowArrow");
        if (arrow == null)
        {
            arrow = new GameObject("FlowArrow").transform;
            arrow.SetParent(preview, false);
        }
        arrow.localPosition = new Vector3(0f, cellSize * 0.4f, 0f);
        arrow.localScale = Vector3.one * cellSize;
        var filter = ComponentOn<MeshFilter>(arrow.gameObject);
        var renderer = ComponentOn<MeshRenderer>(arrow.gameObject);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var view = ComponentOn<ConveyorFlowArrowView>(arrow.gameObject);
        SetReference(view, "_meshFilter", filter);
        SetReference(view, "_renderer", renderer);
        SetReference(view, "_straight", FlowArrowMesh("ConveyorArrowStraight", false, false));
        SetReference(view, "_curveForward", FlowArrowMesh("ConveyorArrowCurveForward", true, false));
        SetReference(view, "_curveReverse", FlowArrowMesh("ConveyorArrowCurveReverse", true, true));
        view.Apply(ConveyorConnections.None, ConveyorFlow.Straight(Direction.Up));
    }

    private static Mesh FlowArrowMesh(string name, bool isCurve, bool isReverse)
    {
        string path = ArtPath + "/" + name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        const float shaftHalfWidth = 0.035f;
        const float headHalfWidth = 0.11f;
        const float headLength = 0.17f;
        int samples = isCurve ? 20 : 2;
        var points = new Vector3[samples];
        for (int index = 0; index < samples; index++)
        {
            float t = index / (float)(samples - 1);
            if (isCurve)
            {
                float angle = Mathf.Lerp(Mathf.PI + 0.17f, Mathf.PI * 1.5f - 0.17f, t);
                points[index] = new Vector3(0.5f + Mathf.Cos(angle) * 0.5f, 0f, 0.5f + Mathf.Sin(angle) * 0.5f);
            }
            else points[index] = new Vector3(0f, 0f, Mathf.Lerp(-0.38f, 0.38f, t));
        }
        if (isReverse) Array.Reverse(points);
        float totalLength = 0f;
        for (int index = 1; index < points.Length; index++) totalLength += Vector3.Distance(points[index - 1], points[index]);
        float shaftLength = totalLength - headLength;
        float travelled = 0f;
        var shaft = new System.Collections.Generic.List<Vector3> { points[0] };
        for (int index = 1; index < points.Length; index++)
        {
            float segmentLength = Vector3.Distance(points[index - 1], points[index]);
            if (travelled + segmentLength >= shaftLength)
            {
                shaft.Add(Vector3.Lerp(points[index - 1], points[index], (shaftLength - travelled) / segmentLength));
                break;
            }
            travelled += segmentLength;
            shaft.Add(points[index]);
        }
        var vertices = new Vector3[shaft.Count * 2 + 3];
        var triangles = new int[(shaft.Count - 1) * 6 + 3];
        for (int index = 0; index < shaft.Count; index++)
        {
            Vector3 tangent = index + 1 < shaft.Count ? shaft[index + 1] - shaft[index] : shaft[index] - shaft[index - 1];
            Vector3 side = Vector3.Cross(Vector3.up, tangent.normalized) * shaftHalfWidth;
            vertices[index * 2] = shaft[index] - side;
            vertices[index * 2 + 1] = shaft[index] + side;
            if (index == shaft.Count - 1) continue;
            int vertex = index * 2;
            int triangle = index * 6;
            triangles[triangle] = vertex;
            triangles[triangle + 1] = vertex + 2;
            triangles[triangle + 2] = vertex + 1;
            triangles[triangle + 3] = vertex + 1;
            triangles[triangle + 4] = vertex + 2;
            triangles[triangle + 5] = vertex + 3;
        }
        Vector3 headBase = shaft[shaft.Count - 1];
        Vector3 tip = points[points.Length - 1];
        Vector3 headSide = Vector3.Cross(Vector3.up, (tip - headBase).normalized) * headHalfWidth;
        int headVertex = vertices.Length - 3;
        vertices[headVertex] = headBase - headSide;
        vertices[headVertex + 1] = tip;
        vertices[headVertex + 2] = headBase + headSide;
        int headTriangle = triangles.Length - 3;
        triangles[headTriangle] = headVertex;
        triangles[headTriangle + 1] = headVertex + 1;
        triangles[headTriangle + 2] = headVertex + 2;
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject EnsureConveyorPrefab(float cellSize)
    {
        const string path = "Assets/_Project/Prefabs/GridPlacementDemo/GridConveyor.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;
        var root = new GameObject("GridConveyor");
        try
        {
            GameObject straight = ConveyorModel(root.transform, "Straight", "StraightConveyor", -90f, cellSize);
            GameObject curve = ConveyorModel(root.transform, "Curve", "CornerConveyor", 0f, cellSize);
            GameObject end = ConveyorModel(root.transform, "End", "EndCapConveyorHousing", -90f, cellSize);
            var view = root.AddComponent<ConveyorTileView>();
            SetReference(view, "_straight", straight);
            SetReference(view, "_curve", curve);
            SetReference(view, "_end", end);
            view.Apply(ConveyorConnections.None, Direction.Up);
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static GameObject ConveyorModel(Transform parent, string name, string assetName, float yaw, float cellSize)
    {
        string path = "Assets/_Project/Art/Models/Conveyors/" + assetName + ".fbx";
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null) throw new InvalidOperationException("컨베이어 FBX를 찾을 수 없습니다: " + path);
        var wrapper = new GameObject(name);
        wrapper.transform.SetParent(parent, false);
        wrapper.transform.localScale = Vector3.one * cellSize;
        wrapper.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source, wrapper.transform);
        model.transform.localPosition = Vector3.zero;
        // FBX 원본 재질을 그대로 상속한다. 모델 생성 시 색상이나 재질을 임의로 교체하지 않는다.
        return wrapper;
    }

    /// <summary>이전 제작 도구가 덮어쓴 컨베이어 재질만 원본 FBX 연결로 복원한다.</summary>
    public static string RestoreOriginalConveyorMaterials()
    {
        const string path = "Assets/_Project/Prefabs/GridPlacementDemo/GridConveyor.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        int rendererCount = 0;
        try
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var serialized = new SerializedObject(renderer);
                PrefabUtility.RevertPropertyOverride(serialized.FindProperty("m_Materials"), InteractionMode.AutomatedAction);
                VerifyOriginalMaterials(renderer);
                rendererCount++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool isSaved);
            if (!isSaved) throw new InvalidOperationException("컨베이어 프리팹 재질 저장 실패");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        int liveCount = 0;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        // 실행 중인 배치와 연결 상태는 유지하며 현재 보이는 모델에도 즉시 반영한다.
        if (Application.isPlaying)
            foreach (ConveyorTileView view in Object.FindObjectsByType<ConveyorTileView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (view.name.StartsWith("PlacementPreview_", StringComparison.Ordinal)) continue;
                foreach (Renderer renderer in view.GetComponentsInChildren<Renderer>(true))
                {
                    string relativePath = AnimationUtility.CalculateTransformPath(renderer.transform, view.transform);
                    Transform sourceTransform = prefab.transform.Find(relativePath);
                    Renderer source = sourceTransform == null ? null : sourceTransform.GetComponent<Renderer>();
                    if (source == null) throw new InvalidOperationException("원본 FBX 렌더러가 없습니다: " + renderer.name);
                    renderer.sharedMaterials = source.sharedMaterials;
                    VerifyMaterials(renderer, source);
                }
                liveCount++;
            }
        AssetDatabase.SaveAssets();
        return $"Restored original FBX material inheritance for {rendererCount} prefab renderers and {liveCount} live conveyor tiles. Placement state unchanged.";
    }

    private static void VerifyOriginalMaterials(Renderer renderer)
    {
        Renderer source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
        if (source == null) throw new InvalidOperationException("원본 FBX 렌더러가 없습니다: " + renderer.name);
        VerifyMaterials(renderer, source);
    }

    private static void VerifyMaterials(Renderer renderer, Renderer source)
    {
        Material[] actual = renderer.sharedMaterials;
        Material[] expected = source.sharedMaterials;
        if (actual.Length != expected.Length) throw new InvalidOperationException("원본 재질 슬롯 수 불일치: " + renderer.name);
        for (int index = 0; index < actual.Length; index++)
            if (actual[index] != expected[index]) throw new InvalidOperationException("원본 재질 연결 불일치: " + renderer.name);
    }

    private static GridTileDefinition DefinitionAt(string id, string label, Color color, GameObject prefab, GridTileIconShape shape)
    {
        string path = DataPath + "/Tiles/" + id + ".asset";
        var definition = AssetDatabase.LoadAssetAtPath<GridTileDefinition>(path);
        if (definition != null) return definition;
        definition = ScriptableObject.CreateInstance<GridTileDefinition>();
        definition.name = id;
        var serialized = new SerializedObject(definition);
        serialized.FindProperty("_id").stringValue = id;
        serialized.FindProperty("_displayName").stringValue = label;
        serialized.FindProperty("_displayColor").colorValue = color;
        serialized.FindProperty("_prefab").objectReferenceValue = prefab;
        serialized.FindProperty("_iconShape").enumValueIndex = (int)shape;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(definition, path);
        return definition;
    }

    private static GameObject EnsureTilePrefab(string name, Material body, Material edge, Material arrow, Mesh arrowMesh, float cellSize, GridTileIconShape shape)
    {
        string path = "Assets/_Project/Prefabs/GridPlacementDemo/" + name + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null) return prefab;
        GameObject model = ObjectModel(name, body, edge, arrow, arrowMesh, cellSize, shape);
        prefab = PrefabUtility.SaveAsPrefabAsset(model, path);
        Object.DestroyImmediate(model);
        return prefab;
    }

    public static void AddConveyorPlacementHint()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath || scene.isDirty)
            throw new InvalidOperationException("데모 씬을 저장하고 Edit Mode에서 실행해 주세요.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        if (bootstrap == null || bootstrap.Toolbar == null) throw new InvalidOperationException("데모 툴바가 없습니다.");
        var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font == null) throw new InvalidOperationException("TMP 폰트가 없습니다.");
        AttachPlacementHint(bootstrap, bootstrap.Toolbar, font);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("씬을 저장하지 못했습니다.");
    }

    private static void AttachPlacementHint(GridPlacementBootstrap bootstrap, GridTileToolbarView toolbar, TMPro.TMP_FontAsset font)
    {
        RectTransform rect = RectChild(toolbar.Panel.parent, "ConveyorPlacementHint");
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(-32f, 37f);
        rect.anchoredPosition = new Vector2(0f, -8f);
        var label = ComponentOn<TMPro.TextMeshProUGUI>(rect.gameObject);
        label.font = font;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.color = Color.white;
        label.fontSize = 22f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12f;
        label.fontSizeMax = 22f;
        label.raycastTarget = false;
        label.enabled = false;
        var hint = ComponentOn<ConveyorPlacementHintView>(rect.gameObject);
        SetReference(hint, "_label", label);
        SetReference(bootstrap, "_placementHint", hint);
    }

    private static GridTileToolbarView ConfigureToolbar(Transform root, GridTileDefinition[] definitions, TMPro.TMP_FontAsset font)
    {
        RectTransform canvasRect = RectChild(root, "TileSelectionCanvas");
        Canvas canvas = ComponentOn<Canvas>(canvasRect.gameObject);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = ComponentOn<UnityEngine.UI.CanvasScaler>(canvasRect.gameObject);
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        ComponentOn<UnityEngine.UI.GraphicRaycaster>(canvasRect.gameObject);
        RectTransform panel = RectChild(canvasRect, "TileToolbar");
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.right;
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(0f, 180f);
        var panelImage = ComponentOn<UnityEngine.UI.Image>(panel.gameObject);
        panelImage.color = new Color(0.035f, 0.05f, 0.075f, 0.98f);
        panelImage.raycastTarget = true;
        var layout = ComponentOn<UnityEngine.UI.HorizontalLayoutGroup>(panel.gameObject);
        layout.padding = new RectOffset(24, 24, 16, 16);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var buttons = new GridTileButtonView[definitions.Length];
        for (int index = 0; index < definitions.Length; index++)
        {
            GridTileDefinition definition = definitions[index];
            RectTransform card = RectChild(panel, "Select_" + definition.Id);
            card.SetSiblingIndex(index);
            var element = ComponentOn<UnityEngine.UI.LayoutElement>(card.gameObject);
            element.minWidth = 96f;
            element.preferredWidth = 200f;
            element.minHeight = 120f;
            element.preferredHeight = 148f;
            var background = ComponentOn<UnityEngine.UI.Image>(card.gameObject);
            background.color = new Color(0.07f, 0.1f, 0.14f, 1f);
            var button = ComponentOn<UnityEngine.UI.Button>(card.gameObject);
            button.targetGraphic = background;
            RectTransform iconRect = RectChild(card, "ModelIcon");
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.64f);
            iconRect.sizeDelta = new Vector2(68f, 62f);
            iconRect.anchoredPosition = Vector2.zero;
            ComponentOn<CanvasRenderer>(iconRect.gameObject);
            var icon = ComponentOn<GridTileIconGraphic>(iconRect.gameObject);
            icon.SetShape(definition.IconShape);
            icon.color = definition.DisplayColor;
            icon.raycastTarget = false;
            RectTransform labelRect = RectChild(card, "Label");
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.right;
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(-16f, 30f);
            labelRect.anchoredPosition = new Vector2(0f, 12f);
            var label = ComponentOn<TMPro.TextMeshProUGUI>(labelRect.gameObject);
            label.font = font;
            label.text = definition.DisplayName;
            label.fontSize = 20f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 20f;
            label.fontStyle = TMPro.FontStyles.Bold;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = new Color(0.93f, 0.96f, 1f);
            label.raycastTarget = false;
            RectTransform border = RectChild(card, "SelectedBorder");
            Stretch(border);
            BorderEdge(border, "Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, 3f), definition.DisplayColor);
            BorderEdge(border, "Bottom", Vector2.zero, Vector2.right, new Vector2(0.5f, 0f), new Vector2(0f, 3f), definition.DisplayColor);
            BorderEdge(border, "Left", Vector2.zero, Vector2.up, new Vector2(0f, 0.5f), new Vector2(3f, 0f), definition.DisplayColor);
            BorderEdge(border, "Right", Vector2.right, Vector2.one, new Vector2(1f, 0.5f), new Vector2(3f, 0f), definition.DisplayColor);
            border.gameObject.SetActive(index == 0);
            var view = ComponentOn<GridTileButtonView>(card.gameObject);
            var serialized = new SerializedObject(view);
            serialized.FindProperty("_tileId").stringValue = definition.Id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SetReference(view, "_button", button);
            SetReference(view, "_background", background);
            SetReference(view, "_selectedBorder", border.gameObject);
            SetReference(view, "_label", label);
            SetReference(view, "_icon", icon);
            buttons[index] = view;
        }
        var toolbar = ComponentOn<GridTileToolbarView>(panel.gameObject);
        SetReferences(toolbar, "_buttons", buttons);
        return toolbar;
    }

    private static void BorderEdge(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 size, Color color)
    {
        RectTransform edge = RectChild(parent, name);
        edge.anchorMin = min;
        edge.anchorMax = max;
        edge.pivot = pivot;
        edge.anchoredPosition = Vector2.zero;
        edge.sizeDelta = size;
        var image = ComponentOn<UnityEngine.UI.Image>(edge.gameObject);
        image.color = color;
        image.raycastTarget = false;
    }

    private static RectTransform RectChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            var rect = existing as RectTransform;
            if (rect == null) throw new InvalidOperationException("RectTransform이 필요합니다: " + name);
            return rect;
        }
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }

    private static T ComponentOn<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void SetFloat(Object target, string field, float value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>기존 오브젝트를 다시 만들지 않고 열린 데모 씬의 카메라만 갱신한다.</summary>
    public static string ApplyCameraPose()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("Edit Mode에서 GridPlacementDemo를 열어 주세요.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        if (bootstrap == null || bootstrap.View == null || bootstrap.View.Config == null || bootstrap.WorldCamera == null)
            throw new InvalidOperationException("데모의 카메라 참조가 누락되었습니다.");
        Camera camera = bootstrap.WorldCamera;
        Undo.RecordObjects(new Object[] { camera, camera.transform }, "Adjust grid quarter view");
        SetCameraPose(camera, bootstrap.View.Config);

        int verifiedCells = 0;
        for (int y = 0; y < bootstrap.View.Config.Height; y++)
            for (int x = 0; x < bootstrap.View.Config.Width; x++)
            {
                var expected = new GridPos(x, y);
                Vector3 screen = camera.WorldToScreenPoint(bootstrap.View.ToWorld(expected));
                if (!camera.pixelRect.Contains(screen) || !bootstrap.View.TryGetCell(camera.ScreenPointToRay(screen), out GridPos actual) || actual != expected)
                    throw new InvalidOperationException("카메라 변경 후 좌표 검증에 실패했습니다: " + expected);
                verifiedCells++;
            }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) throw new InvalidOperationException("씬 저장에 실패했습니다.");
        return $"Camera pitch={CameraPitch}, yaw={CameraYaw}; verified {verifiedCells} cell projections and saved scene.";
    }

    private static void SetCameraPose(Camera camera, GridPlacementConfig config)
    {
        Vector3 center = config.Origin + new Vector3(config.Width * config.CellSize * 0.5f, 0f, config.Height * config.CellSize * 0.5f);
        Quaternion rotation = Quaternion.Euler(CameraPitch, CameraYaw, 0f);
        camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * CameraDistance, rotation);
        camera.orthographic = true;
        float halfWidth = config.Width * config.CellSize * 0.5f;
        float halfHeight = config.Height * config.CellSize * 0.5f;
        Vector3 right = camera.transform.right;
        Vector3 up = camera.transform.up;
        float horizontalExtent = Mathf.Abs(right.x) * halfWidth + Mathf.Abs(right.z) * halfHeight;
        float verticalExtent = Mathf.Abs(up.x) * halfWidth + Mathf.Abs(up.z) * halfHeight;
        camera.orthographicSize = Mathf.Max(verticalExtent, horizontalExtent / Mathf.Max(camera.aspect, 0.01f)) * config.CameraPadding;
    }

    private static GameObject ObjectModel(string name, Material body, Material edge, Material arrow, Mesh arrowMesh, float cellSize, GridTileIconShape shape = GridTileIconShape.Stack)
    {
        var root = new GameObject(name);
        Cube("Base", root.transform, new Vector3(0f, cellSize * 0.055f, 0f),
            new Vector3(0.88f, 0.11f, 0.88f) * cellSize, edge);
        float markerHeight = 0.365f;
        if (shape == GridTileIconShape.Stack)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = "CylinderBody";
            cylinder.transform.SetParent(root.transform, false);
            cylinder.transform.localPosition = new Vector3(0f, cellSize * 0.34f, 0f);
            cylinder.transform.localScale = new Vector3(0.65f, 0.23f, 0.65f) * cellSize;
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            cylinder.GetComponent<MeshRenderer>().sharedMaterial = body;
            markerHeight = 0.575f;
        }
        else
        {
            var pyramid = new GameObject("PyramidBody");
            pyramid.transform.SetParent(root.transform, false);
            pyramid.transform.localPosition = Vector3.up * cellSize * 0.11f;
            pyramid.transform.localScale = Vector3.one * cellSize;
            pyramid.AddComponent<MeshFilter>().sharedMesh = PyramidMesh();
            pyramid.AddComponent<MeshRenderer>().sharedMaterial = body;
            markerHeight = 0.735f;
        }
        var marker = new GameObject("Forward_PositiveZ");
        marker.transform.SetParent(root.transform, false);
        marker.transform.localPosition = new Vector3(0f, cellSize * markerHeight, 0f);
        marker.transform.localScale = Vector3.one * cellSize;
        marker.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
        var renderer = marker.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = arrow;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return root;
    }

    private static Mesh PyramidMesh()
    {
        string path = ArtPath + "/PyramidMesh.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        Vector3 a = new Vector3(-0.36f, 0f, -0.36f);
        Vector3 b = new Vector3(0.36f, 0f, -0.36f);
        Vector3 c = new Vector3(0.36f, 0f, 0.36f);
        Vector3 d = new Vector3(-0.36f, 0f, 0.36f);
        Vector3 top = new Vector3(0f, 0.62f, 0f);
        mesh = new Mesh { name = "GridPyramid" };
        mesh.vertices = new[] { a, b, top, b, c, top, c, d, top, d, a, top, a, d, c, b };
        mesh.triangles = new[] { 0, 2, 1, 3, 5, 4, 6, 8, 7, 9, 11, 10, 12, 14, 13, 12, 15, 14 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = scale;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        var renderer = cube.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
    }

    private static Material MaterialAt(string name, Color color, bool isUnlit = false, bool isTransparent = false)
    {
        string path = ArtPath + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        if (material == null)
        {
            Shader shader = Shader.Find(isUnlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP 셰이더를 찾을 수 없습니다.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.25f);
        if (isTransparent)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh ArrowMesh()
    {
        string path = ArtPath + "/DirectionArrow.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = new Mesh { name = "DirectionArrow" };
        mesh.vertices = new[]
        {
            new Vector3(-0.07f, 0f, -0.24f), new Vector3(0.07f, 0f, -0.24f),
            new Vector3(0.07f, 0f, 0.02f), new Vector3(0.23f, 0f, 0.02f),
            new Vector3(0f, 0f, 0.27f), new Vector3(-0.23f, 0f, 0.02f),
            new Vector3(-0.07f, 0f, 0.02f),
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 6, 2, 3, 5, 4 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int index = 1; index < parts.Length; index++)
        {
            string next = current + "/" + parts[index];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
            current = next;
        }
    }

    private static void SetReference(Object target, string field, Object value)
    {
        if (target == null || value == null) throw new InvalidOperationException("참조가 유효하지 않습니다: " + field);
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null) throw new InvalidOperationException("필드가 없습니다: " + field);
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        serialized.Update();
        if (serialized.FindProperty(field).objectReferenceValue == null)
            throw new InvalidOperationException("참조 저장에 실패했습니다: " + field);
    }

    private static void SetReferences<T>(Object target, string field, T[] values) where T : Object
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null) throw new InvalidOperationException("필드가 없습니다: " + field);
        property.arraySize = values.Length;
        for (int index = 0; index < values.Length; index++) property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
