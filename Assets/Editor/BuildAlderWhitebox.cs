using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;

public static class BuildAlderWhitebox
{
    const string ScenePath = "Assets/Scenes/AlderCircuitWhitebox.unity";
    const string SolidScenePath = "Assets/Scenes/AlderCircuitSolidTerrain.unity";
    const string MaterialFolder = "Assets/Scenes/AlderWhiteboxMaterials";
    const int Count = 760;
    const float RoadY = .04f;
    const float RoadHalfWidth = 37.5f;
    const float MinimumRoadHalfWidth = 25f;
    const float KerbWidth = 1.25f;
    static readonly Vector2[] Trace =
    {
        new Vector2(660, 925), new Vector2(900, 925), new Vector2(1120, 925), new Vector2(1240, 918),
        new Vector2(1314, 895), new Vector2(1360, 850), new Vector2(1381, 781), new Vector2(1383, 700),
        new Vector2(1370, 615), new Vector2(1384, 546), new Vector2(1421, 480), new Vector2(1485, 408),
        new Vector2(1501, 366), new Vector2(1486, 324), new Vector2(1432, 283), new Vector2(1340, 246),
        new Vector2(1249, 210), new Vector2(1190, 167), new Vector2(1164, 119), new Vector2(1110, 83),
        new Vector2(1040, 67), new Vector2(875, 64), new Vector2(688, 66), new Vector2(532, 73),
        new Vector2(453, 91), new Vector2(399, 119), new Vector2(368, 156), new Vector2(367, 188),
        new Vector2(394, 216), new Vector2(449, 239), new Vector2(521, 245), new Vector2(586, 233),
        new Vector2(647, 211), new Vector2(704, 198), new Vector2(754, 203), new Vector2(817, 230),
        new Vector2(876, 251), new Vector2(968, 261), new Vector2(1045, 277), new Vector2(1090, 312),
        new Vector2(1101, 349), new Vector2(1088, 402), new Vector2(1065, 464), new Vector2(1029, 512),
        new Vector2(979, 535), new Vector2(922, 541), new Vector2(858, 532), new Vector2(796, 504),
        new Vector2(726, 452), new Vector2(664, 413), new Vector2(593, 394), new Vector2(526, 394),
        new Vector2(437, 409), new Vector2(333, 427), new Vector2(231, 431), new Vector2(149, 447),
        new Vector2(81, 476), new Vector2(39, 523), new Vector2(31, 575), new Vector2(46, 662),
        new Vector2(64, 777), new Vector2(88, 866), new Vector2(129, 917), new Vector2(194, 930),
        new Vector2(331, 925), new Vector2(503, 925),
    };
    static readonly Vector2[] Line = new Vector2[Count];
    static readonly Vector2[] Normal = new Vector2[Count];
    static readonly float[] RoadWidths = new float[Count];
    static readonly string[] Names = {"Meadow","Slope","Hill","Highland","Asphalt","Kerb Red","Kerb White","Gravel","Building","Tree","Paving","Subsoil"};
    static readonly string[] Colors = {"82A44D","A0AC57","557E3D","65785B","383D43","C4473F","F1EEE3","DAC488","F1F0E6","304E38","747C7C","75634D"};
    static readonly float[,] Hills = {
        {880,401,150,97,12}, {748,133,140,65,8}, {1280,594,135,145,11},
        {260,625,150,140,8}, {510,526,150,100,5}, {437,300,120,90,8},
        {1210,830,108,80,6}, {1165,427,112,105,7}
    };
    static readonly Material[] Materials = new Material[Colors.Length];
    static float scale;

    [MenuItem("Tools/Alder Circuit/Create Whitebox Scene")]
    public static void Create()
    {
        if (System.IO.File.Exists(ScenePath))
        {
            Debug.LogWarning("The Alder whitebox scene already exists.");
            return;
        }
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    [MenuItem("Tools/Alder Circuit/Create Solid Terrain Scene")]
    public static void CreateSolid()
    {
        if (System.IO.File.Exists(SolidScenePath))
        {
            Debug.LogWarning("The Alder solid terrain scene already exists.");
            return;
        }

        var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!previous.isDirty)
        {
            Build(true);
            return;
        }

        // Keep any unsaved work in the previous scene while generating and testing the new scene.
        var previousRoots = previous.GetRootGameObjects().Where(root => root.activeSelf).ToArray();
        try
        {
            foreach (var root in previousRoots)
                root.SetActive(false);
            Build(true,NewSceneMode.Additive);
        }
        finally
        {
            foreach (var root in previousRoots)
                root.SetActive(true);
        }
    }

    [MenuItem("Tools/Alder Circuit/Rebuild GameScene Road")]
    public static void WidenGameSceneRoad()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameScene.unity")
            throw new InvalidOperationException("Open GameScene before widening its road.");
        var course = GameObject.Find("Alder Circuit Course");
        var asphalt = course == null ? null : course.transform.Find("02 Asphalt and kerbs");
        var runoff = course == null ? null : course.transform.Find("03 Gravel runoff");
        if (asphalt == null || runoff == null)
            throw new InvalidOperationException("The Alder Circuit road groups are missing.");
        Alignment();
        LoadMaterials();
        var courseScale = course.transform.localScale;
        var carCollider = GameObject.Find("Player Car")?.GetComponent<Collider>();
        bool carColliderEnabled = carCollider != null && carCollider.enabled;
        course.transform.localScale = Vector3.one;
        if (carCollider != null)
            carCollider.enabled = false;
        try
        {
            foreach (var group in new[] { asphalt, runoff })
                for (int i = group.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(group.GetChild(i).gameObject);
            Track(asphalt, runoff, false);
            Physics.SyncTransforms();
            ValidateRoad();
        }
        finally
        {
            course.transform.localScale = courseScale;
            if (carCollider != null)
                carCollider.enabled = carColliderEnabled;
            Physics.SyncTransforms();
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"GameScene road widened to {RoadHalfWidth * 2f} m; MainCamera was preserved.");
    }

    [MenuItem("Tools/Alder Circuit/Frame Course And Scale Car")]
    public static void FrameCourseAndScaleCar()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameScene.unity")
            throw new InvalidOperationException("Open GameScene before framing the course.");
        var course = GameObject.Find("Alder Circuit Course");
        var car = GameObject.Find("Player Car");
        if (course == null || car == null)
            throw new InvalidOperationException("The course or player car is missing.");

        Alignment();
        // Preserve the established orthographic camera while framing the complete circuit.
        course.transform.localScale = Vector3.one * .78f;

        const float carWidth = 13f;
        const float carHeight = 7.1f;
        var collider = car.GetComponent<BoxCollider>();
        collider.size = new Vector3(carWidth,carHeight,24.8f);
        var visual = car.transform.Find("Crimson Racer Visual");
        if (visual != null)
            visual.localScale = Vector3.one * (4.001954f * carWidth / 2.2f);
        car.transform.position = course.transform.TransformPoint(At(Line[8],0))
            + Vector3.up * (carHeight*.5f+.1f);
        Vector2 startDirection = (Line[9]-Line[8]).normalized;
        car.transform.rotation = Quaternion.LookRotation(new Vector3(startDirection.x,0,startDirection.y));

        AddPitEntryMarker(course.transform);

        var controller = car.GetComponent<CarController>();
        var serializedCar = new SerializedObject(controller);
        serializedCar.FindProperty("groundCheckDistance").floatValue = 5f;
        serializedCar.ApplyModifiedPropertiesWithoutUndo();
        var autopilot = car.GetComponent<CircuitAutopilot>();
        if (autopilot != null)
        {
            var serializedPilot = new SerializedObject(autopilot);
            var points = serializedPilot.FindProperty("centerline");
            points.arraySize = Count;
            for (int i = 0; i < Count; i++)
                points.GetArrayElementAtIndex(i).vector2Value = Line[i]*.78f;
            serializedPilot.ApplyModifiedPropertiesWithoutUndo();
        }

        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("GameScene course framed at 78% and car set to 13 m width (road is 4.5 car widths). Camera preserved.");
    }

    [MenuItem("Tools/Alder Circuit/Set Isometric Game Camera")]
    public static void SetIsometricGameCamera()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameScene.unity")
            throw new InvalidOperationException("Open GameScene before setting the game camera.");
        var cameraObject = GameObject.FindWithTag("MainCamera");
        var course = GameObject.Find("Alder Circuit Course");
        var road = course == null ? null : course.transform.Find("02 Asphalt and kerbs");
        var gameCamera = cameraObject == null ? null : cameraObject.GetComponent<Camera>();
        if (gameCamera == null || road == null)
            throw new InvalidOperationException("The GameScene camera or road is missing.");

        Quaternion isometric = Quaternion.Euler(35.26439f,45f,0);
        Quaternion inverse = Quaternion.Inverse(isometric);
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        foreach (var renderer in road.GetComponentsInChildren<MeshRenderer>())
        {
            Bounds bounds = renderer.bounds;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,new Vector3(x,y,z));
                        Vector3 projected = inverse*corner;
                        minX = Mathf.Min(minX,projected.x);
                        maxX = Mathf.Max(maxX,projected.x);
                        minY = Mathf.Min(minY,projected.y);
                        maxY = Mathf.Max(maxY,projected.y);
                    }
        }
        Vector3 target = isometric*new Vector3((minX+maxX)*.5f,(minY+maxY)*.5f,0);
        gameCamera.transform.SetPositionAndRotation(target-isometric*Vector3.forward*1600,isometric);
        gameCamera.orthographic = true;
        const float aspect = 16f/9f;
        gameCamera.orthographicSize = Mathf.Max(gameCamera.orthographicSize,
            (maxY-minY)/(2f*.78f), (maxX-minX)/(2f*aspect*.88f));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"GameScene camera set to isometric 35.264/45, orthographic size {gameCamera.orthographicSize:F1}.");
    }

    [MenuItem("Tools/Alder Circuit/Increase GameScene Car Speed")]
    public static void IncreaseGameSceneCarSpeed()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameScene.unity")
            throw new InvalidOperationException("Open GameScene before tuning the car speed.");
        var car = GameObject.Find("Player Car");
        var controller = car == null ? null : car.GetComponent<CarController>();
        var autopilot = car == null ? null : car.GetComponent<CircuitAutopilot>();
        if (controller == null || autopilot == null)
            throw new InvalidOperationException("The GameScene car or autopilot is missing.");

        var driving = new SerializedObject(controller);
        driving.FindProperty("maxForwardSpeed").floatValue = 45f;
        driving.FindProperty("acceleration").floatValue = 34f;
        driving.FindProperty("braking").floatValue = 50f;
        driving.FindProperty("coastingDeceleration").floatValue = 12f;
        driving.FindProperty("turnSpeed").floatValue = 125f;
        driving.FindProperty("lateralGrip").floatValue = 14f;
        driving.ApplyModifiedPropertiesWithoutUndo();

        var pilot = new SerializedObject(autopilot);
        pilot.FindProperty("rollingSpeed").floatValue = 8f;
        pilot.FindProperty("cruiseSpeed").floatValue = 36f;
        pilot.FindProperty("cornerSpeed").floatValue = 18f;
        pilot.FindProperty("minimumLookAhead").floatValue = 9f;
        pilot.FindProperty("maximumLookAhead").floatValue = 22f;
        pilot.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("GameScene car speed raised: manual cap 45 m/s; autopilot cruise 36 m/s, corner 18 m/s.");
    }

    static void AddPitEntryMarker(Transform course)
    {
        var old = course.Find("06 Pit entry marker");
        if (old != null)
            UnityEngine.Object.DestroyImmediate(old.gameObject);
        var marker = new GameObject("06 Pit entry marker").transform;
        marker.SetParent(course,false);
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder+"/Pit Entry Yellow.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Unlit/Color")) {color = new Color(1f,.82f,.08f)};
            AssetDatabase.CreateAsset(material,MaterialFolder+"/Pit Entry Yellow.mat");
        }
        var arrow = new GameObject("Pit entrance arrow");
        arrow.transform.SetParent(marker,false);
        arrow.transform.localPosition = new Vector3(145f,.14f,-222f);
        var mesh = new Mesh {name = "Pit entrance arrow mesh"};
        mesh.vertices = new[] {
            new Vector3(-9,0,-16),new Vector3(9,0,-16),
            new Vector3(-9,0,4),new Vector3(9,0,4),
            new Vector3(-19,0,4),new Vector3(19,0,4),new Vector3(0,0,23)
        };
        mesh.triangles = new[] {0,2,1,1,2,3,4,6,2,2,6,3,3,6,5};
        mesh.RecalculateNormals();
        arrow.AddComponent<MeshFilter>().sharedMesh = mesh;
        arrow.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    internal static void Build(bool solid = false, NewSceneMode mode = NewSceneMode.Single)
    {
        string path = solid ? SolidScenePath : ScenePath;
        Alignment();
        LoadMaterials();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        Terrain(Group("01 Terrain modules"),solid);
        Physics.SyncTransforms();
        Track(Group("02 Asphalt and kerbs"), Group("03 Gravel runoff"),solid);
        Facilities(Group("04 Buildings and paddock"));
        if (!solid)
            Trees(Group("05 Forest placeholders"));
        Cameras(Group("06 Review cameras and lighting"),solid);
        ValidateRoad();
        if (!EditorSceneManager.SaveScene(scene, path))
            throw new InvalidOperationException("Could not save AlderCircuitWhitebox.");
        AssetDatabase.SaveAssets();
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(49,-9,0), 850, true, true);
        Debug.Log("Saved and checked " + path);
    }

    static Transform Group(string name) => new GameObject(name).transform;
    static Vector2 Raw(Vector2 p) => new Vector2(p.x-780,(505-p.y)*.82f);
    static Vector2 Map(float x,float y) => Raw(new Vector2(x,y))*scale;
    static Vector3 At(Vector2 p,float y) => new Vector3(p.x,y,p.y);

    static void Alignment()
    {
        var dense = new List<Vector2>();
        var distances = new List<float> {0};
        int n = Trace.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = Raw(Trace[(i+n-1)%n]), b = Raw(Trace[i]);
            Vector2 c = Raw(Trace[(i+1)%n]), d = Raw(Trace[(i+2)%n]);
            for (int k = 0; k < 36; k++)
            {
                float t = k/36f;
                dense.Add(.5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));
            }
        }
        dense.Add(dense[0]);
        for (int i = 1; i < dense.Count; i++)
            distances.Add(distances[i-1]+Vector2.Distance(dense[i-1],dense[i]));
        float total = distances[distances.Count-1];
        scale = 3800/total;
        int segment = 0;
        for (int i = 0; i < Count; i++)
        {
            float distance = total*i/Count;
            while (distances[segment+1] < distance)
                segment++;
            Line[i] = scale*Vector2.Lerp(dense[segment],dense[segment+1],
                Mathf.InverseLerp(distances[segment],distances[segment+1],distance));
        }
        for (int i = 0; i < Count; i++)
        {
            Vector2 t = (Line[(i+1)%Count]-Line[(i+Count-1)%Count]).normalized;
            Normal[i] = new Vector2(-t.y,t.x);
        }
        for (int i = 0; i < Count; i++)
        {
            float clearance = float.PositiveInfinity;
            for (int j = 0; j < Count; j++)
            {
                int separation = Mathf.Abs(i-j);
                if (Mathf.Min(separation,Count-separation) <= 20)
                    continue;
                clearance = Mathf.Min(clearance,Vector2.Distance(Line[i],Line[j]));
            }
            RoadWidths[i] = Mathf.Clamp(clearance*.44f,MinimumRoadHalfWidth,RoadHalfWidth);
        }
    }

    static float RoadHalfWidthAt(int station) => RoadWidths[(station%Count+Count)%Count];
    static float KerbOuterAt(int station) => RoadHalfWidthAt(station)+KerbWidth;

    static void LoadMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Scenes","AlderWhiteboxMaterials");
        for (int i = 0; i < Materials.Length; i++)
        {
            string path = MaterialFolder+"/"+Names[i]+".mat";
            Materials[i] = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (Materials[i] != null)
                continue;
            ColorUtility.TryParseHtmlString("#"+Colors[i],out Color color);
            Materials[i] = new Material(Shader.Find("Standard")) {color = color};
            Materials[i].SetFloat("_Glossiness",0);
            AssetDatabase.CreateAsset(Materials[i],path);
        }
    }

    static int Nearest(Vector2 p,out float distance)
    {
        int index = 0;
        float square = float.PositiveInfinity;
        for (int i = 0; i < Count; i++)
        {
            float candidate = (p-Line[i]).sqrMagnitude;
            if (candidate >= square)
                continue;
            square = candidate;
            index = i;
        }
        distance = Mathf.Sqrt(square);
        return index;
    }

    static float Ramp(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

    static float Height(Vector2 p)
    {
        Nearest(p,out float distance);
        float hills = 0;
        for (int i = 0; i < Hills.GetLength(0); i++)
        {
            Vector2 d = p-Map(Hills[i,0],Hills[i,1]);
            float radius = new Vector2(d.x/Hills[i,2],d.y/Hills[i,3]).magnitude;
            hills = Mathf.Max(hills,Hills[i,4]*(1-Ramp(.22f,1,radius)));
        }
        // Bring foothills into the course surroundings while maintaining a flat road corridor.
        float west = Ramp(535 + 55*Mathf.Sin(p.y*.009f),850,-p.x);
        float east = Ramp(560 + 54*Mathf.Cos(p.y*.011f),890,p.x);
        float north = Ramp(315 + 60*Mathf.Cos(p.x*.008f),610,p.y);
        float south = Ramp(320 + 48*Mathf.Sin(p.x*.010f),630,-p.y);
        float edge = Mathf.Max(Mathf.Max(west,east),Mathf.Max(north,south));
        float ridge = 16 + 2.4f*Mathf.Sin(p.x*.012f+p.y*.008f)
            + 1.5f*Mathf.Cos(p.y*.024f-p.x*.005f);
        float meadow = 1.2f + .8f*Mathf.Sin(p.x*.017f)*Mathf.Cos(p.y*.021f);
        float paddock = Ramp(1,1.25f,Mathf.Max(Mathf.Abs(p.x-40)/350,Mathf.Abs(p.y+190)/135));
        return Mathf.Max(Mathf.Max(hills,meadow)*paddock,edge*ridge)*Ramp(48,87,distance);
    }
    static Vector2 ShapeBoundary(Vector2 p)
    {
        float x = p.x + Mathf.Sign(p.x)*Ramp(790,1000,Mathf.Abs(p.x))*
            (-30 + 23*Mathf.Sin(p.y*.013f)+13*Mathf.Cos(p.y*.026f));
        float z = p.y + Mathf.Sign(p.y)*Ramp(520,700,Mathf.Abs(p.y))*
            (-25 + 19*Mathf.Sin(p.x*.009f)+16*Mathf.Cos(p.x*.019f));
        return new Vector2(x,z);
    }

    static float SolidHeight(Vector2 p)
    {
        int station = Nearest(p,out float distance);
        // The flush road shoulder follows the same alignment as the asphalt.
        float shoulder = Ramp(48,81,distance);
        float along = station*2*Mathf.PI/Count;
        float bank = Mathf.Max(0,2.7f + 2.1f*Mathf.Sin(4*along+.9f)) *
            shoulder * (1-Ramp(95,160,distance));
        Vector2 hollow = p-Map(285,692);
        float basin = 3.5f*(1-Ramp(.15f,1,new Vector2(hollow.x/75,hollow.y/55).magnitude));
        float facilityClearance = Ramp(1,1.24f,Mathf.Max(Mathf.Abs(p.x-20)/162,Mathf.Abs(p.y+155)/66));
        return (Mathf.Max(Height(p),bank)-basin*shoulder)*facilityClearance;
    }

    static void CloseTerrainTile(ProBuilderMesh tile,List<Vector3> vertices,List<Face> faces)
    {
        // GeneratePlane stores each cell separately. Use the shared vertex groups
        // to identify perimeter edges, then follow their upward-surface winding.
        var canonical = new int[vertices.Count];
        foreach (var group in tile.sharedVertices)
            foreach (int index in group)
                canonical[index] = group[0];

        var edges = new Dictionary<(int,int),(int,int)>();
        foreach (Face face in faces)
        {
            var ids = face.indexes;
            for (int i = 0; i < 3; i++)
            {
                int a = canonical[ids[i]], b = canonical[ids[(i+1)%3]];
                var key = (Mathf.Min(a,b),Mathf.Max(a,b));
                if (!edges.Remove(key))
                    edges.Add(key,(a,b));
            }
        }

        const float bottomY = -9;
        int center = vertices.Count;
        vertices.Add(new Vector3(0,bottomY,0));
        var bottom = new Dictionary<int,int>();
        foreach (var edge in edges.Values)
        {
            foreach (int index in new[] {edge.Item1,edge.Item2})
            {
                if (bottom.ContainsKey(index))
                    continue;
                Vector3 p = vertices[index];
                p.y = bottomY;
                bottom.Add(index,vertices.Count);
                vertices.Add(p);
            }
            int a = edge.Item1, b = edge.Item2;
            int c = bottom[a], d = bottom[b];
            // Keep wall normals independent of the top and underside.
            int wall = vertices.Count;
            vertices.AddRange(new[] {vertices[b],vertices[a],vertices[c],vertices[d]});
            faces.Add(new Face(new[] {wall,wall+1,wall+2,wall,wall+2,wall+3}) {submeshIndex = 4});
            faces.Add(new Face(new[] {d,c,center}) {submeshIndex = 4});
        }
        if (edges.Count != 64)
            throw new InvalidOperationException("Expected a closed 64-edge terrain perimeter.");
    }
    static void Terrain(Transform parent,bool solid)
    {
        for (int z = 0; z < 7; z++)
        for (int x = 0; x < 10; x++)
        {
            var tile = ShapeGenerator.GeneratePlane(PivotLocation.Center,200,200,15,15,Axis.Up);
            tile.name = $"Terrain {x+1:00}-{z+1:00}";
            tile.transform.SetParent(parent,false);
            tile.transform.position = new Vector3(-900+200*x,0,-600+200*z);
            Vector3[] vertices = tile.positions.ToArray();
            // Shared world coordinates yield identical heights on adjacent tile borders.
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = tile.transform.TransformPoint(vertices[i]);
                Vector2 position = new Vector2(p.x,p.z);
                if (solid)
                    position = ShapeBoundary(position);
                vertices[i] = tile.transform.InverseTransformPoint(At(position,
                    solid ? SolidHeight(position) : Height(position)));
            }
            var faces = new List<Face>();
            foreach (Face face in tile.faces)
            {
                var ids = face.indexes;
                for (int i = 0; i < ids.Count; i += 3)
                {
                    int a = ids[i], b = ids[i+1], c = ids[i+2];
                    float y = (vertices[a].y+vertices[b].y+vertices[c].y)/3;
                    float edge = Mathf.Max(Mathf.Abs(tile.transform.position.x)/720,
                        Mathf.Abs(tile.transform.position.z)/440);
                    faces.Add(new Face(new[] {a,b,c}) {submeshIndex = (edge > .8f || y >= 12) && y >= 7 ? 3 :
                        y >= 6 ? 2 : y >= 3 ? 1 : 0});
                }
            }
            if (solid)
            {
                var volume = vertices.ToList();
                CloseTerrainTile(tile,volume,faces);
                vertices = volume.ToArray();
            }
            tile.RebuildWithPositionsAndFaces(vertices,faces);
            Finish(tile,solid ? new[] {0,1,2,3,11} : new[] {0,1,2,3},"Grass");
        }
    }

    static void Track(Transform track,Transform runoff,bool solid)
    {
        for (int start = 0; start < Count; start += 40)
        {
            Ribbon(track,$"Asphalt {start/40+1:00}",start,40,i=>-RoadHalfWidthAt(i),RoadHalfWidthAt,new[] {4},"Asphalt");
            Ribbon(track,$"Left kerb {start/40+1:00}",start,40,i=>-KerbOuterAt(i),i=>-RoadHalfWidthAt(i),new[] {5,6},"Kerb");
            Ribbon(track,$"Right kerb {start/40+1:00}",start,40,RoadHalfWidthAt,KerbOuterAt,new[] {5,6},"Kerb");
        }
        float[,] traps = {{145,738,19,64},{1265,209,22,60},{408,307,20,56},
            {1430,380,20,54},{38,520,16,65},{1215,920,12,60}};
        for (int i = 0; i < traps.GetLength(0); i++)
        {
            Vector2 p = Map(traps[i,0],traps[i,1]);
            int center = Nearest(p,out _);
            float side = Mathf.Sign(Vector2.Dot(p-Line[center],Normal[center]));
            float width = traps[i,2], reach = traps[i,3];
            int span = Mathf.FloorToInt(reach/5);
            float Edge(int s) => side*(KerbOuterAt(s)+Mathf.Max(.15f,width*Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(s-center)*5/reach),.65f)));
            Ribbon(runoff,$"Gravel {i+1:00}",center-span,2*span,
                s=>side<0?Edge(s):KerbOuterAt(s),s=>side<0?-KerbOuterAt(s):Edge(s),new[] {7},"Gravel",solid ? .028f : 0);
        }
    }

    static void Ribbon(Transform parent,string name,int start,int count,Func<int,float> low,
        Func<int,float> high,int[] slots,string physics,float outerDrop = 0)
    {
        var vertices = new List<Vector3>();
        var faces = new List<Face>();
        void AddUpwardFace(int a,int b,int c,int submesh)
        {
            float signedArea = Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).y;
            if (Mathf.Abs(signedArea) < .0001f)
                return;
            if (signedArea < 0)
                (b,c) = (c,b);
            faces.Add(new Face(new[] {a,b,c}) {submeshIndex = submesh});
        }
        for (int i = 0; i <= count; i++)
        {
            int station = start+i, index = (station+Count)%Count;
            float left = low(station), right = high(station);
            float outer = KerbOuterAt(station);
            vertices.Add(At(Line[index]+Normal[index]*left,RoadY-(left < -outer ? outerDrop : 0)));
            vertices.Add(At(Line[index]+Normal[index]*right,RoadY-(right > outer ? outerDrop : 0)));
        }
        for (int i = 0; i < count; i++)
        {
            int a = i*2;
            int submesh = i%slots.Length;
            AddUpwardFace(a,a+1,a+2,submesh);
            AddUpwardFace(a+1,a+3,a+2,submesh);
        }
        Vector3 origin = vertices[0];
        var mesh = ProBuilderMesh.Create(vertices.Select(v=>v-origin),faces);
        mesh.name = name;
        mesh.transform.SetParent(parent,false);
        mesh.transform.position = origin;
        Finish(mesh,slots,physics);
    }

    static void Finish(ProBuilderMesh mesh,int[] slots,string physics = null)
    {
        mesh.GetComponent<MeshRenderer>().sharedMaterials = slots.Select(i=>Materials[i]).ToArray();
        mesh.ToMesh();
        mesh.Refresh();
        if (physics == null)
            return;
        var collider = mesh.GetComponent<MeshCollider>();
        if (collider == null)
            collider = mesh.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh.GetComponent<MeshFilter>().sharedMesh;
        collider.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicMaterial>($"Assets/Model/AlderCircuit/{physics}.physicMaterial");
    }

    static void Facilities(Transform parent)
    {
        Block(parent,"Paddock service yard",845,738,302,78,0,0,10);
        Block(parent,"Pit apron",766,836,342,35,0,0,10);
        Block(parent,"Race control plaza",473,734,95,32,0,.35f,10);
        Block(parent,"Race hotel",495,665,45,19,9,.48f);
        Block(parent,"Hotel annex",539,628,24,15,6,.48f);
        Block(parent,"Race office",668,613,25,16,4,.05f);
        Block(parent,"Medical centre",711,565,33,15,4,-.11f);
        Block(parent,"Pit garages",852,695,107,13,5,0);
        Block(parent,"Marshal cabin",1030,642,13,10,3,.08f);
        Block(parent,"West grandstand",94,382,83,18,7,-.39f);
        Block(parent,"Northwest grandstand",117,70,68,16,6,.52f);
        Block(parent,"Northeast grandstand",1429,165,75,16,6,-.51f);
        Block(parent,"East grandstand",1500,708,87,18,8,-Mathf.PI/2);
        Block(parent,"Infield bleachers",810,322,32,9,3,-.31f);
        float[,] canopies = {{811,632,20,12},{847,629,18,12},{1003,583,16,11},{1032,578,16,11},
            {1062,575,14,10},{566,122,15,9},{612,115,17,10},{551,149,12,8},{584,144,16,9}};
        for (int i = 0; i < canopies.GetLength(0); i++)
            Block(parent,$"Team canopy {i+1:00}",canopies[i,0],canopies[i,1],canopies[i,2],canopies[i,3],3,0);
    }

    static void Block(Transform parent,string name,float x,float y,float length,float width,
        float height,float angle,int material = 8)
    {
        Vector2 p = Map(x,y);
        var mesh = ShapeGenerator.GeneratePlane(PivotLocation.Center,width,length,0,0,Axis.Up);
        if (height > 0)
            mesh.Extrude(mesh.faces.ToArray(),ExtrudeMethod.FaceNormal,height);
        mesh.name = name;
        mesh.transform.SetParent(parent,false);
        mesh.transform.position = At(p,Height(p)+(height == 0 ? .025f : -.3f));
        mesh.transform.rotation = Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
        Finish(mesh,new[] {material},height > 0 ? "Barrier" : null);
    }

    static void Trees(Transform parent)
    {
        var random = new System.Random(208);
        for (int i = 0; i < 640; i++)
        {
            float x = (float)random.NextDouble();
            float z = (float)random.NextDouble();
            var p = i < 480 ? new Vector2(x*1950-975,z*1350-675) :
                Map(780+x*250,320+z*195);
            if (Height(p) < 5.5f || !Physics.Raycast(At(p,25),Vector3.down,out RaycastHit hit,26) ||
                hit.collider.sharedMaterial == null || hit.collider.sharedMaterial.name != "Grass")
                continue;
            float size = 3+(float)random.NextDouble()*5;
            var cone = ShapeGenerator.GenerateCone(PivotLocation.Center,size*.32f,size,5);
            cone.name = "Tree placeholder";
            cone.transform.SetParent(parent,false);
            cone.transform.position = At(p,hit.point.y-cone.positions.Min(v=>v.y)-.25f);
            Finish(cone,new[] {9});
        }
    }

    static void Cameras(Transform parent,bool solid)
    {
        var overview = new GameObject("Oblique overview").AddComponent<Camera>();
        overview.transform.SetParent(parent,false);
        overview.tag = "MainCamera";
        overview.transform.rotation = Quaternion.Euler(solid ? 45 : 49,-9,0);
        overview.transform.position = -overview.transform.forward*1600;
        overview.orthographic = true;
        overview.orthographicSize = 510;
        overview.farClipPlane = 4000;
        overview.clearFlags = CameraClearFlags.SolidColor;
        overview.backgroundColor = new Color(.63f,.72f,.77f);
        var driver = new GameObject("Driver height inspection").AddComponent<Camera>();
        driver.transform.SetParent(parent,false);
        driver.transform.position = At(Line[8],1.45f);
        driver.transform.rotation = Quaternion.LookRotation(At(Line[9]-Line[8],0));
        driver.enabled = false;
        if (solid)
        {
            var plan = new GameObject("Top-down alignment inspection").AddComponent<Camera>();
            plan.transform.SetParent(parent,false);
            plan.transform.SetPositionAndRotation(new Vector3(0,1450,0),Quaternion.Euler(90,0,0));
            plan.orthographic = true;
            plan.orthographicSize = 735;
            plan.farClipPlane = 2200;
            plan.enabled = false;
        }
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(parent,false);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(42,-35,0);
        sun.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.68f,.68f,.68f);
    }

    static void ValidateRoad()
    {
        Physics.SyncTransforms();
        for (int i = 0; i < Count; i++)
        {
            int next = (i+1)%Count;
            foreach (float offset in new[] {-5.4f,0,5.4f})
            {
                Vector2 p = (Line[i]+Line[next]+(Normal[i]+Normal[next])*offset)*.5f;
                if (!Physics.Raycast(At(p,25),Vector3.down,out RaycastHit hit,26) ||
                    Mathf.Abs(hit.point.y-RoadY) > .002f || hit.collider.sharedMaterial == null ||
                    hit.collider.sharedMaterial.name != "Asphalt")
                    throw new InvalidOperationException($"Road clearance failed at station {i}, offset {offset}, hit {hit.collider?.name} at {hit.point}.");
            }
        }
    }
}













