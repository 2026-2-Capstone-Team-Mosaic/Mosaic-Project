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
/// 기존 에셋은 삭제하지 않아 .meta GUID를 보존한다. 열린 씬에 미저장 변경이 있으면 중단한다.
/// </summary>
public static class BuildGridPlacementDemo
{
    public const string ScenePath = "Assets/_Project/Scenes/GridPlacementDemo.unity";
    private const string DataPath = "Assets/_Project/Data/GridPlacementDemo";
    private const string ArtPath = "Assets/_Project/Art/GridPlacementDemo";
    private const string PrefabPath = "Assets/_Project/Prefabs/GridPlacementDemo/GridObject.prefab";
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
        Material body = MaterialAt("ObjectBody", new Color(0.13f, 0.68f, 0.64f));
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

        var template = ObjectModel("GridObject", body, edge, arrow, arrowMesh, cellSize);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(template, PrefabPath);
        Object.DestroyImmediate(template);
        var poolRoot = new GameObject("PreplacedObjects").transform;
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

        var preview = ObjectModel("PlacementPreview", ghost, ghost, ghost, arrowMesh, cellSize);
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
        return $"Created and reloaded {ScenePath}: {savedBootstrap.View.Config.Width} x {savedBootstrap.View.Config.Height}, {objects.Length} preplaced objects.";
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

    private static GameObject ObjectModel(string name, Material body, Material edge, Material arrow, Mesh arrowMesh, float cellSize)
    {
        var root = new GameObject(name);
        Cube("Base", root.transform, new Vector3(0f, cellSize * 0.055f, 0f),
            new Vector3(0.88f, 0.11f, 0.88f) * cellSize, edge);
        Cube("Body", root.transform, new Vector3(0f, cellSize * 0.235f, 0f),
            new Vector3(0.76f, 0.25f, 0.76f) * cellSize, body);
        var marker = new GameObject("Forward_PositiveZ");
        marker.transform.SetParent(root.transform, false);
        marker.transform.localPosition = new Vector3(0f, cellSize * 0.365f, 0f);
        marker.transform.localScale = Vector3.one * cellSize;
        marker.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
        var renderer = marker.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = arrow;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return root;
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
