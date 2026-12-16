using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildRaceScene
{
    [InitializeOnLoadMethod]
    private static void BuildOnFirstImport()
    {
        EditorApplication.delayCall += () =>
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != "Assets/Scenes/GameScene.unity") return;
            if (GameObject.Find("Simple Race Track") != null || GameObject.Find("Alder Circuit Course") != null) return;
            if (activeScene.isDirty) return;
            Build();
        };
    }

    [MenuItem("Tools/Build Simple Race Track")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var groundMat = MaterialFor("Grass", new Color(0.16f, 0.38f, 0.17f));
        var roadMat = MaterialFor("Asphalt", new Color(0.12f, 0.13f, 0.15f));
        var wallMat = MaterialFor("Barrier", new Color(0.85f, 0.16f, 0.1f));
        var lineMat = MaterialFor("Markings", new Color(0.95f, 0.9f, 0.65f));

        var track = new GameObject("Simple Race Track").transform;
        Box("Grass", track, new Vector3(0, -0.3f, 0), new Vector3(100, 0.5f, 80), groundMat);
        Box("North straight", track, new Vector3(0, 0, 25), new Vector3(80, 0.12f, 12), roadMat);
        Box("South straight", track, new Vector3(0, 0, -25), new Vector3(80, 0.12f, 12), roadMat);
        Box("East straight", track, new Vector3(35, 0, 0), new Vector3(12, 0.12f, 62), roadMat);
        Box("West straight", track, new Vector3(-35, 0, 0), new Vector3(12, 0.12f, 62), roadMat);

        foreach (int side in new[] { -1, 1 })
        {
            Box("Outer horizontal barrier", track, new Vector3(0, 0.7f, side * 31), new Vector3(82, 1.2f, 0.8f), wallMat);
            Box("Inner horizontal barrier", track, new Vector3(0, 0.7f, side * 19), new Vector3(58, 1.2f, 0.8f), wallMat);
            Box("Outer vertical barrier", track, new Vector3(side * 41, 0.7f, 0), new Vector3(0.8f, 1.2f, 62), wallMat);
            Box("Inner vertical barrier", track, new Vector3(side * 29, 0.7f, 0), new Vector3(0.8f, 1.2f, 38), wallMat);
        }
        for (int z = -13; z <= 13; z += 8)
            Box("Center dash", track, new Vector3(35, 0.07f, z), new Vector3(0.2f, 0.02f, 3), lineMat).GetComponent<Collider>().enabled = false;
        for (int x = -24; x <= 24; x += 8)
            Box("Center dash", track, new Vector3(x, 0.07f, 25), new Vector3(3, 0.02f, 0.2f), lineMat).GetComponent<Collider>().enabled = false;

        var car = new GameObject("Player Car");
        car.transform.position = new Vector3(35, 0.8f, -12);
        car.AddComponent<BoxCollider>().size = new Vector3(2.2f, 1.2f, 4.2f);
        var body = car.AddComponent<Rigidbody>();
        body.mass = 900f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        car.AddComponent<CarController>();
        car.AddComponent<RaceStartCountdown>();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/Crimson_Racer_01/Crimson_Racer_01.fbx");
        if (model != null)
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Crimson Racer Visual";
            visual.transform.SetParent(car.transform, false);
            // The FBX nose points along local -X; the controller drives along +Z.
            visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                float scale = 4f / Mathf.Max(bounds.size.x, bounds.size.z, 0.01f);
                visual.transform.localScale = Vector3.one * scale;
                visual.transform.position += car.transform.position - bounds.center;
            }
        }
        else Debug.LogWarning("Crimson Racer model was not found at the expected path.");

        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 65f;
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<FollowCamera>().target = car.transform;
        cameraObject.transform.position = car.transform.position + new Vector3(0, 5, -9);
        cameraObject.transform.LookAt(car.transform.position);

        var lightObject = new GameObject("Directional Light");
        lightObject.transform.rotation = Quaternion.Euler(50, -30, 0);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/GameScene.unity");
        Debug.Log("Simple race track, car and follow camera are ready.");
    }

    private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.position = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
        return box;
    }

    private static Material MaterialFor(string name, Color color)
    {
        const string folder = "Assets/Materials";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "Materials");
        string path = folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }
}

