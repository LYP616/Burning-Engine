using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class BuildAlderIntegrated
{
    private const string ScenePath = "Assets/Scenes/AlderIntegrated.unity";
    private const string Data = "Assets/Scenes/AlderIntegrated";
    private const string GuardrailCollisionName = "Alder_GuardrailCollision";
    private const float GuardrailCollisionHeight = 3.4f;
    private const float GuardrailCollisionHalfWidth = .16f;
    private const float PavedShoulderWidth = .85f;
    private sealed class Station
    {
        public Vector3 Center;
        public readonly Vector3[] Edge = new Vector3[2];
        public readonly float[] RailOffset = new float[2];
        public readonly bool[] Opening = new bool[2];
    }

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<List<int>> triangles = new List<List<int>>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material)
        {
            while (triangles.Count <= material) triangles.Add(new List<int>());
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            triangles[material].AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        public void Grid(int columns,int rows,Func<float,float,Vector3> point)
        {
            if (triangles.Count==0) triangles.Add(new List<int>());
            int first=vertices.Count,stride=columns+1;
            for (int r=0;r<=rows;r++)
            for (int c=0;c<=columns;c++)
                vertices.Add(point(c/(float)columns,r/(float)rows));
            for (int r=0;r<rows;r++)
            for (int c=0;c<columns;c++)
            {
                int a=first+r*stride+c,b=a+stride;
                triangles[0].Add(a); triangles[0].Add(b); triangles[0].Add(b+1);
                triangles[0].Add(a); triangles[0].Add(b+1); triangles[0].Add(a+1);
            }
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rotation, int material)
        {
            Vector3 p(float x, float y, float z) =>
                center + rotation * Vector3.Scale(size * .5f, new Vector3(x, y, z));
            Vector3 a = p(-1,-1,-1), b = p(1,-1,-1), c = p(1,-1,1), d = p(-1,-1,1);
            Vector3 e = p(-1,1,-1), f = p(1,1,-1), g = p(1,1,1), h = p(-1,1,1);
            Quad(a,b,c,d,material); Quad(e,h,g,f,material);
            Quad(a,e,f,b,material); Quad(d,c,g,h,material);
            Quad(b,f,g,c,material); Quad(a,d,h,e,material);
        }

        public void Box(Vector3 center, Vector3 size, int material) =>
            Box(center,size,Quaternion.identity,material);

        public Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private List<Station> stations;
    private MeshCollider road, terrain, pitApron;
    private float signX, signZ;
    private Quaternion planRotation;
    private readonly System.Random random = new System.Random(208);
    private readonly List<(Vector3 position, float radius)> exclusions = new List<(Vector3, float)>();
    private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private const StaticEditorFlags EnvironmentFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;

    [MenuItem("Tools/Alder Circuit/Build Integrated Scene")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        new BuildAlderIntegrated().CreateScene();
    }

    public static void RefreshGuardrailCollision() => RefreshGuardrailMeshes();

    [MenuItem("Tools/Alder Circuit/Refresh Apex Kerbs")]
    public static void RefreshApexKerbs()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        var builder = new BuildAlderIntegrated
        {
            road = GameObject.Find("COL_Alder_Track").GetComponent<MeshCollider>()
        };
        Physics.SyncTransforms();
        builder.LoadAlignment();
        const string name = "Alder_Kerbs";
        StoreMesh(name, builder.BuildApexKerbs().Bake(name));
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Alder Circuit/Refresh Guardrails")]
    public static void RefreshGuardrailMeshes()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        var builder = new BuildAlderIntegrated
        {
            road = GameObject.Find("COL_Alder_Track").GetComponent<MeshCollider>(),
            terrain = GameObject.Find("SM_Alder_NaturalTerrain").GetComponentInChildren<MeshCollider>()
        };
        Physics.SyncTransforms();
        builder.LoadAlignment();
        const string railName = "Alder_Guardrails";
        StoreMesh(railName, builder.BuildGuardrailVisuals().Bake(railName));
        StoreMesh(GuardrailCollisionName, builder.BuildGuardrailCollision().Bake(GuardrailCollisionName));
        AssetDatabase.SaveAssets();
        Debug.Log("ALDER_GUARDRAILS_BAKED");
    }

    [MenuItem("Tools/Alder Circuit/Refresh Overview Camera")]
    public static void RefreshOverviewCamera()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var builder=new BuildAlderIntegrated
        {
            road=GameObject.Find("COL_Alder_Track").GetComponent<MeshCollider>()
        };
        Physics.SyncTransforms();
        builder.LoadAlignment();
        var view=Camera.main;
        builder.FrameFixedCamera(view,view.GetComponent<AlderFixedCamera>());
        builder.ValidateCameraFraming();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the overview camera.");
    }

    [MenuItem("Tools/Alder Circuit/Refresh Pit Layout")]
    public static void RefreshPitLayout() => RefreshTrackLayout(false);

    [MenuItem("Tools/Alder Circuit/Refresh Pit Forecourt Surface")]
    public static void RefreshPitForecourt()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        var builder = new BuildAlderIntegrated
        {
            road = GameObject.Find("COL_Alder_Track").GetComponent<MeshCollider>(),
            terrain = GameObject.Find("SM_Alder_NaturalTerrain").GetComponentInChildren<MeshCollider>(),
            pitApron = GameObject.Find("SM_Pit_ConcreteApron").GetComponent<MeshCollider>()
        };
        Physics.SyncTransforms();
        builder.LoadAlignment();
        builder.BuildPitPaving(GameObject.Find("PaddockForecourtAndGantry208").transform);
        // The renderer and collider already reference these two mesh assets.
        AssetDatabase.SaveAssets();
        Debug.Log("ALDER_PIT_FORECOURT_BAKED");
    }

    [MenuItem("Tools/Alder Circuit/Refresh Track Layout")]
    public static void RefreshTrackLayout() => RefreshTrackLayout(true);

    private static void RefreshTrackLayout(bool refreshTrack)
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var builder = new BuildAlderIntegrated
        {
            road = GameObject.Find("COL_Alder_Track").GetComponent<MeshCollider>(),
            terrain = GameObject.Find("SM_Alder_NaturalTerrain").GetComponentInChildren<MeshCollider>(),
            pitApron = GameObject.Find("SM_Pit_ConcreteApron").GetComponent<MeshCollider>()
        };
        Physics.SyncTransforms();
        builder.LoadAlignment();
        builder.BuildRoadside(GameObject.Find("SafetyBarriers").transform, refreshTrack);
        var decor = GameObject.Find("PaddockForecourtAndGantry208").transform;
        var profile = builder.BuildPitPaving(decor);
        builder.BuildPaddockSpectatorWalk(decor, profile, builder.Surface("Alder_Concrete",new Color(.56f,.55f,.50f)),
            builder.Surface("Alder_Marking",new Color(.91f,.90f,.83f)), builder.Surface("Alder_KerbRed",new Color(.79f,.14f,.10f)),
            builder.Surface("Alder_Galvanized",new Color(.63f,.68f,.71f),.38f,.64f), false);
        builder.RepositionPitSpectators(decor,profile);
        builder.RetireOldPitRamps(builder.pitApron.transform.parent);
        if (refreshTrack)
        {
            builder.BuildPaddockFootbridge(decor);
            builder.BuildStands(GameObject.Find("Grandstands").transform);
            builder.BuildBridges(GameObject.Find("PedestrianBridges").transform);
            var forest = GameObject.Find("Vegetation");
            if (forest) forest.SetActive(false);
            builder.RefreshRaceCourse();
            var view=Camera.main;
            builder.FrameFixedCamera(view,view.GetComponent<AlderFixedCamera>());
            Physics.SyncTransforms();
            builder.ValidateGeometry();
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(refreshTrack ? "ALDER_TRACK_LAYOUT_BAKED" : "ALDER_PIT_LAYOUT_BAKED");
    }

    private static Transform Group(string name, Transform parent = null)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        return obj.transform;
    }

    private GameObject Model(string path, Transform parent, Vector3 position, Quaternion rotation, float size = 1)
    {
        if (!prefabs.TryGetValue(path,out var asset))
        {
            asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/" + path + ".fbx");
            if (!asset) throw new InvalidOperationException("Missing model " + path);
            prefabs.Add(path,asset);
        }
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset,parent);
        obj.transform.SetPositionAndRotation(position,rotation*obj.transform.localRotation);
        obj.transform.localScale = Vector3.one*size;
        foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled) continue;
            var shared = renderer.sharedMaterials;
            if (shared.Any(m => !m)) throw new InvalidOperationException("Missing material on " + renderer.name);
            for (int i = 0; i < shared.Length; i++) shared[i] = SharedMaterial(shared[i]);
            renderer.sharedMaterials = shared;
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,EnvironmentFlags);
        }
        return obj;
    }

    private Material SharedMaterial(Material source)
    {
        string key = source.name;
        if (materials.TryGetValue(key,out var material)) return material;
        material = AssetDatabase.LoadAssetAtPath<Material>($"{Data}/{key}.mat");
        if (!material)
        {
            material = new Material(Shader.Find("Standard")) { name = key };
            AssetDatabase.CreateAsset(material,$"{Data}/{key}.mat");
        }
        material.CopyPropertiesFromMaterial(source);
        if (!material.mainTexture && key=="M_Event_BillboardReplaceable")
            material.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Model/EventFacilities/Signage/T_Event_Billboard_Albedo.png");
        if(key=="M_Pit_DarkBroomedConcrete")
            material.color=new Color(.23f,.245f,.265f);
        if (key.StartsWith("M_Terrain_") || key.StartsWith("M_Forest_") || key.Contains("Concrete"))
        {
            material.SetFloat("_Metallic",0);
            material.SetFloat("_Glossiness",.09f);
        }
        if (key.Contains("Galvanized") || key.Contains("Steel"))
        {
            material.SetFloat("_Metallic",.63f);
            material.SetFloat("_Glossiness",.42f);
        }
        material.enableInstancing=true;
        EditorUtility.SetDirty(material);
        materials.Add(key,material);
        return material;
    }

    private Material Surface(string key,Color color,float smoothness=.14f,float metal=0)
    {
        if (materials.TryGetValue(key,out var mat)) return mat;
        var path = $"{Data}/{key}.mat";
        mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Standard")) { name = key };
            AssetDatabase.CreateAsset(mat,path);
        }
        mat.color=color;
        mat.SetFloat("_Glossiness",smoothness);
        mat.SetFloat("_Metallic",metal);
        EditorUtility.SetDirty(mat);
        materials.Add(key,mat);
        return mat;
    }

    private static GameObject MeshObject(Transform parent,string key,MeshBuilder builder,Material[] mats,bool solid)
    {
        var mesh=StoreMesh(key,builder.Bake(key));
        var old=parent.Find(key);
        var obj=(old ? old : Group(key,parent)).gameObject;
        var filter=obj.GetComponent<MeshFilter>();
        if(!filter) filter=obj.AddComponent<MeshFilter>();
        filter.sharedMesh=mesh;
        var renderer=obj.GetComponent<MeshRenderer>();
        if(!renderer) renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterials=mats.Take(mesh.subMeshCount).ToArray();
        if(solid)
        {
            var collider=obj.GetComponent<MeshCollider>();
            if(!collider) collider=obj.AddComponent<MeshCollider>();
            collider.sharedMesh=null;
            collider.sharedMesh=mesh;
        }
        GameObjectUtility.SetStaticEditorFlags(obj,EnvironmentFlags);
        return obj;
    }

    private static Mesh StoreMesh(string key,Mesh mesh)
    {
        string path = $"{Data}/{key}.asset";
        var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (stored)
        {
            EditorUtility.CopySerialized(mesh,stored);
            Object.DestroyImmediate(mesh);
            mesh=stored;
        }
        else AssetDatabase.CreateAsset(mesh,path);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static PhysicMaterial PhysicsMaterial(string name) =>
        AssetDatabase.LoadAssetAtPath<PhysicMaterial>($"Assets/Model/AlderCircuit/{name}.physicMaterial");

    private static MeshCollider Collider(MeshFilter filter)
    {
        var collider=filter.GetComponent<MeshCollider>();
        if(!collider) collider=filter.gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh=filter.sharedMesh;
        return collider;
    }

    private Vector3 Plan(float x,float y,float altitude=0) => new Vector3(signX*x,altitude,signZ*y);
    private static Ray Down(Vector3 point) => new Ray(new Vector3(point.x,85,point.z),Vector3.down);
    private bool Ground(Vector3 point,out RaycastHit hit) => terrain.Raycast(Down(point),out hit,130);
    private float GroundHeight(Vector3 point) => Ground(point,out var hit) ? hit.point.y : point.y;
    private static float FlatDistance(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;

    private void LoadAlignment()
    {
        var rows=File.ReadLines(Data+"/TrackAlignment.csv").Select(line =>
            line.Split(',').Select(value=>float.Parse(value,CultureInfo.InvariantCulture)).ToArray()).ToList();
        float best=float.PositiveInfinity;
        foreach(float x in new[]{-1f,1f})
        foreach(float z in new[]{-1f,1f})
        {
            float score=0;
            for(int i=0;i<rows.Count;i+=19)
            {
                var r=rows[i];
                var pt=new Vector3(r[0]*x,r[2],r[1]*z);
                score+=road.Raycast(Down(pt),out var hit,130) ? Mathf.Abs(hit.point.y-pt.y) : 50;
            }
            if(score<best) { best=score; signX=x; signZ=z; }
        }
        if(best>1) throw new InvalidOperationException("The reference alignment does not match the FBX.");
        planRotation=signZ>0 ? Quaternion.identity : Quaternion.Euler(0,180,0);
        stations=rows.Select(r=>
        {
            var s=new Station { Center=Plan(r[0],r[1],r[2]) };
            for(int side=0;side<2;side++)
            {
                int col=3+side*3;
                s.Edge[side]=Plan(r[col],r[col+1],r[col+2]);
                s.RailOffset[side]=r[9+side];
                s.Opening[side]=side==1 && r[1]<-101 &&
                    r[0]>=AlderPitLayout.GuardrailGapFrom && r[0]<=AlderPitLayout.GuardrailGapTo;
            }
            return s;
        }).ToList();
        Debug.Log($"Alignment coordinate signs ({signX}, {signZ}); {stations.Count} stations.");
    }

    private static Vector3 Outward(Station s,int side)
    {
        var d=s.Edge[side]-s.Center;
        d.y=0;
        return d.normalized;
    }

    private static Vector3 KerbPoint(Station s,int side,float lateral,float height)
    {
        Vector3 across=s.Edge[side]-s.Center;
        float grade=across.y/new Vector2(across.x,across.z).magnitude;
        return s.Edge[side]+Outward(s,side)*lateral+Vector3.up*(height+grade*lateral);
    }

    private Vector3 RailBase(Station s,int side)
    {
        Vector3 p=s.Edge[side]+Outward(s,side)*s.RailOffset[side];
        p.y=GroundHeight(p);
        return p;
    }

    private static void Span(MeshBuilder builder,Vector3 start,Vector3 end,float width,float height,int slot)
    {
        var dir=end-start;
        builder.Box((start+end)*.5f,new Vector3(width,height,dir.magnitude+.02f),
            Quaternion.LookRotation(dir,Vector3.up),slot);
    }

    private MeshBuilder BuildGuardrailCollision()
    {
        var mesh = new MeshBuilder();
        int count = stations.Count;
        for (int side = 0; side < 2; side++)
        {
            var bottomIn = new Vector3[count];
            var bottomOut = new Vector3[count];
            var topIn = new Vector3[count];
            var topOut = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var station = stations[i];
                var rail = RailBase(station, side);
                var across = Outward(station, side) * GuardrailCollisionHalfWidth;
                var bottom = rail - Vector3.up * .25f;
                var top = rail;
                top.y = Mathf.Max(rail.y, station.Edge[side].y) + GuardrailCollisionHeight;
                bottomIn[i] = bottom - across;
                bottomOut[i] = bottom + across;
                topIn[i] = top - across;
                topOut[i] = top + across;
            }

            // Adjacent spans share the same corners. Keep the pit frontage clear.
            for (int a = 0; a < count; a++)
            {
                int b = (a + 1) % count;
                if (stations[a].Opening[side] || stations[b].Opening[side]) continue;
                bool flip = Vector3.Dot(Vector3.Cross(bottomIn[b] - bottomIn[a], Vector3.up),
                    bottomOut[a] - bottomIn[a]) > 0f;
                void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
                {
                    if (flip) mesh.Quad(p, s, r, q, 0);
                    else mesh.Quad(p, q, r, s, 0);
                }
                Face(bottomIn[a], bottomIn[b], topIn[b], topIn[a]);
                Face(bottomOut[b], bottomOut[a], topOut[a], topOut[b]);
                Face(topIn[a], topIn[b], topOut[b], topOut[a]);
                Face(bottomIn[b], bottomIn[a], bottomOut[a], bottomOut[b]);
                if (stations[(a + count - 1) % count].Opening[side])
                    Face(bottomIn[a], topIn[a], topOut[a], bottomOut[a]);
                if (stations[(b + 1) % count].Opening[side])
                    Face(bottomOut[b], topOut[b], topIn[b], bottomIn[b]);
            }
        }
        return mesh;
    }

    private MeshBuilder BuildGuardrailVisuals()
    {
        var rail=new MeshBuilder();
        for(int side=0;side<2;side++)
        for(int i=0;i<stations.Count;i++)
        {
            var a=stations[i];
            var b=stations[(i+1)%stations.Count];
            Vector3 outward=Outward(a,side);
            if(a.Opening[side] || b.Opening[side]) continue;
            Vector3 from=RailBase(a,side),to=RailBase(b,side);
            if(i%2==0)
            {
                rail.Box(from+Vector3.up*.04f,new Vector3(.28f,.12f,.28f),1);
                rail.Box(from+Vector3.up*.61f,new Vector3(.10f,1.18f,.13f),1);
            }
            for(int tier=0;tier<3;tier++)
            {
                Vector3 level=Vector3.up*(.41f+tier*.31f);
                Span(rail,from+level,to+level,.123f,.245f,0);
                Span(rail,from+level+Vector3.up*.086f-outward*.069f,
                          to+level+Vector3.up*.086f-outward*.069f,.047f,.057f,0);
            }
        }
        return rail;
    }

    private MeshBuilder BuildApexKerbs()
    {
        var kerb = new MeshBuilder();
        var profile = new[]{new Vector2(0,.004f),new Vector2(.15f,.030f),
            new Vector2(.34f,.067f),new Vector2(.67f,.075f),new Vector2(.92f,.026f)};
        // Identify the inside of each curved run from the surveyed centerline.
        // Trim each run around its strongest turn, leaving approaches clear.
        int count = stations.Count;
        var turn = new float[count];
        var inside = new int[count];
        for (int i = 0; i < count; i++)
        {
            var station = stations[i];
            Vector3 approach = station.Center - stations[(i + count - 9) % count].Center;
            Vector3 departure = stations[(i + 9) % count].Center - station.Center;
            approach.y = departure.y = 0f;
            turn[i] = Vector3.Angle(approach, departure);
            Vector3 intoBend = departure.normalized - approach.normalized;
            inside[i] = Vector3.Dot(intoBend, Outward(station, 0)) > 0f ? 0 : 1;
        }

        for (int first = 0; first < count;)
        {
            if (turn[first] < 15f) { first++; continue; }
            int side = inside[first];
            int end = first + 1;
            int peak = first;
            while (end < count && turn[end] >= 15f && inside[end] == side)
            {
                if (turn[end] > turn[peak]) peak = end;
                end++;
            }
            if (end - first >= 10 && turn[peak] >= 20f)
            {
                int from = Mathf.Max(first, peak - 13);
                int to = Mathf.Min(end - 1, peak + 13);
                bool InPitFront(Station s) => side == 1 && s.Center.z * signZ < -101f &&
                    s.Center.x * signX >= AlderPitLayout.KerbFrom && s.Center.x * signX <= AlderPitLayout.KerbTo;
                float Taper(int i) => Mathf.Min(Mathf.Min(i - from, to - i) / 3f, 1f);
                Vector3 SurfacePoint(int i, Vector2 p)
                {
                    float rib = Mathf.InverseLerp(.04f, .34f, p.x) * (i % 2 == 0 ? .010f : -.004f);
                    // Overlap the paved edge so a tire can ride the ramp without dropping onto grass first.
                    Vector3 point = KerbPoint(stations[i], side, p.x - .45f, 0f);
                    if (road.Raycast(Down(point), out var roadHit, 130f)) point.y = roadHit.point.y;
                    point.y += .006f + (p.y - .004f + rib) * Taper(i);
                    return point;
                }
                for (int i = from; i < to; i++)
                {
                    var a = stations[i];
                    var b = stations[i + 1];
                    if (InPitFront(a) || InPitFront(b)) continue;
                    bool flip = Vector3.Cross(b.Center - a.Center, Outward(a, side)).y < 0f;
                    for (int band = 0; band < profile.Length - 1; band++)
                    {
                        var p = profile[band];
                        var q = profile[band + 1];
                        var aa = SurfacePoint(i, p);
                        var ab = SurfacePoint(i, q);
                        var ba = SurfacePoint(i + 1, p);
                        var bb = SurfacePoint(i + 1, q);
                        if (flip) kerb.Quad(aa, ab, bb, ba, i % 2); else kerb.Quad(aa, ba, bb, ab, i % 2);
                    }
                    var outsideA = SurfacePoint(i, profile[profile.Length - 1]);
                    var outsideB = SurfacePoint(i + 1, profile[profile.Length - 1]);
                    var downA = outsideA - Vector3.up * .12f;
                    var downB = outsideB - Vector3.up * .12f;
                    if (flip) kerb.Quad(outsideA, downA, downB, outsideB, i % 2);
                    else kerb.Quad(outsideA, outsideB, downB, downA, i % 2);
                }
            }
            first = end;
        }
        return kerb;
    }

    private void BuildRoadside(Transform root,bool buildGrid=true)
    {
        var white=Surface("Alder_Marking",new Color(.91f,.90f,.83f));
        var metal=Surface("Alder_Galvanized",new Color(.63f,.68f,.71f),.38f,.64f);
        var posts=Surface("Alder_GuardrailPosts",new Color(.39f,.46f,.51f),.32f,.50f);
        var red=Surface("Alder_KerbRed",new Color(.79f,.14f,.10f));
        MeshObject(root,"Alder_Kerbs",BuildApexKerbs(),new[]{red,white},true)
            .GetComponent<MeshCollider>().sharedMaterial=PhysicsMaterial("Kerb");
        MeshObject(root,"Alder_Guardrails",BuildGuardrailVisuals(),new[]{metal,posts},false);
        var proxy=MeshObject(root,GuardrailCollisionName,BuildGuardrailCollision(),new[]{metal},true);
        proxy.GetComponent<Renderer>().enabled=false;
        proxy.GetComponent<MeshCollider>().sharedMaterial=PhysicsMaterial("Barrier");
        if(buildGrid) MeshObject(root,"Alder_GridMarkings",GridMarkings(),new[]{white},false);
    }

    private MeshBuilder GridMarkings()
    {
        var marks = new MeshBuilder();
        var finish=FinishStation();
        float edgeMin=Mathf.Min(finish.Edge[0].z*signZ,finish.Edge[1].z*signZ);
        float edgeMax=Mathf.Max(finish.Edge[0].z*signZ,finish.Edge[1].z*signZ);
        const float tile=.69f;
        int count=Mathf.FloorToInt((edgeMax-edgeMin-1.7f)/tile);
        for(int j=0;j<count;j++)
        for(int row=0;row<2;row++)
            if((j+row)%2==0) PaintBox(marks,-5.2f+row*.37f,edgeMin+1.16f+j*tile,.37f,tile);
        foreach(var slot in StartingGrid)
        {
            PaintBox(marks,slot.x-2.25f,slot.y,.12f,5.1f);
            PaintBox(marks,slot.x-.91f,slot.y+2.51f,2.69f,.095f);
            PaintBox(marks,slot.x-.91f,slot.y-2.51f,2.69f,.095f);
        }
        return marks;
    }

    internal static Mesh BuildGridMarkingsMesh(MeshCollider road)
    {
        var builder = new BuildAlderIntegrated { road = road };
        builder.LoadAlignment();
        return builder.GridMarkings().Bake("Alder_GridMarkings");
    }

    private void PaintBox(MeshBuilder builder,float x,float y,float dx,float dy)
    {
        var pt=Plan(x,y);
        if(road.Raycast(Down(pt),out var hit,130))
            builder.Box(hit.point+Vector3.up*.013f,new Vector3(dx,.012f,dy),0);
    }

    private static Bounds BoundsOf(GameObject model)
    {
        var renderers=model.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
        var b=renderers[0].bounds;
        foreach(var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private GameObject Place(string path,Transform group,float x,float y,float angle=0,float size=1,
                             float exclude=0,bool support=false)
    {
        Vector3 at=Plan(x,y);
        at.y=GroundHeight(at);
        var obj=Model(path,group,at,planRotation*Quaternion.Euler(0,angle,0),size);
        if(support)
        {
            Bounds bounds=BoundsOf(obj);
            float width=bounds.size.x+.8f,depth=bounds.size.z+.8f,low=at.y,high=at.y;
            for(int a=-1;a<=1;a++)
            for(int b=-1;b<=1;b++)
            {
                float z=GroundHeight(new Vector3(bounds.center.x+a*width*.5f,at.y,bounds.center.z+b*depth*.5f));
                low=Mathf.Min(low,z); high=Mathf.Max(high,z);
            }
            obj.transform.position+=Vector3.up*(high-at.y+.09f);
            Foundation(group,"Foundation_"+obj.name,bounds.center.x,bounds.center.z,low-.27f,high+.09f,width,depth);
        }
        if(exclude>0) exclusions.Add((at,exclude));
        return obj;
    }

    private void Foundation(Transform parent,string name,float x,float z,float low,float high,float width,float depth)
    {
        var p=GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name=name;
        p.transform.SetParent(parent,false);
        p.transform.position=new Vector3(x,(low+high)*.5f,z);
        p.transform.localScale=new Vector3(width,Mathf.Max(.1f,high-low),depth);
        p.GetComponent<Renderer>().sharedMaterial=Surface("Alder_Concrete",new Color(.56f,.55f,.50f));
        GameObjectUtility.SetStaticEditorFlags(p,EnvironmentFlags);
    }

    private static string Paddock(string folder,string name) => $"Paddock/{folder}/SM_Paddock_{name}";
    private static string Event(string folder,string name) => $"EventFacilities/{folder}/SM_Event_{name}";
    private static string Decor(string folder,string name) => $"Decor/{folder}/SM_Decor_{name}";

    private void BuildFacilities(Transform root)
    {
        var buildings=Group("PaddockArchitecture",root);
        BuildClubTerrace(buildings);
        Place(Paddock("Buildings","RaceOffice"),buildings,-49,-54,176,.84f,6,true);
        Place(Paddock("Buildings","ServiceBuilding"),buildings,-38,-48,180,.82f,8,true);
        Place(Paddock("Buildings","MarshalKiosk"),buildings,59,-59,180,.86f,4,true);

        var timing=Group("TimingAndGantries",root);
        var spot=Plan(-5,-110);
        if(!road.Raycast(Down(spot),out var trackHit,130)) throw new InvalidOperationException("No gantry road.");
        var gate=Model(Event("Timing","StartFinishGantry"),timing,trackHit.point,Quaternion.LookRotation(Plan(-1,0)));
        float halfSpan=stations[0].Edge.Max(edge=>FlatDistance(edge,stations[0].Center))+3.2f;
        gate.transform.localScale=new Vector3(halfSpan/8.55f,1,1);
        float legHigh=gate.transform.position.y;
        foreach(int sign in new[]{-1,1})
            legHigh=Mathf.Max(legHigh,GroundHeight(gate.transform.TransformPoint(new Vector3(sign*8.55f,0,0))));
        gate.transform.position=new Vector3(gate.transform.position.x,legHigh+.04f,gate.transform.position.z);
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 foot=gate.transform.TransformPoint(new Vector3(side*8.55f,0,0));
            float bottom=GroundHeight(foot)-.23f;
            if(bottom<foot.y-.08f) Foundation(timing,"GantryFooting",foot.x,foot.z,bottom,foot.y,1.66f,1.49f);
            exclusions.Add((foot,3));
        }
        var pylon=Place(Paddock("Facilities","TimingPylon208"),timing,-86,-76,185,.86f,5,true);
        RepairPaddockSignDecal(pylon,"Alder_PaddockPylonSign");
        BuildPaddockForecourt(root);
        BuildPaddockFootbridge(Group("PaddockAccessBridge",root));
        Place(Event("Timing","ElectronicTimer"),timing,16,-132,178,.91f,4,true);
        Place(Event("Signage","TrackBillboard"),timing,143,105,-15,1,8,true);
        Place(Event("Signage","TrackBillboard"),timing,89,-47,0,.63f,6,true);
        Place(Event("Lighting","FloodlightMast"),timing,-48,-82,-12,1,3);
        Place(Event("Lighting","FloodlightMast"),timing,67,-62,22,1,3);
        Place(Event("Lighting","FloodlightMast"),timing,128,58,100,1,3);
        Place(Event("Broadcast","TrackCameraMount"),timing,49,-132,140,1,2);
        Place(Event("Broadcast","TrackCameraMount"),timing,-102,81,-45,1,2);
        Place(Event("Signage","SafetySign"),timing,150,-51,90,1,2);
        Place(Event("Flags","AlderFlag"),timing,-7,-132,0,1,2);
        Place(Event("Flags","CheckeredFlag"),timing,-10,-132,0,1,2);

        var props=Group("PitLanePropsAndCrew",root);
        void prop(string folder,string id,float x,float y,float angle=0)
        {
            Model(Decor(folder,id),props,Plan(x,y,pitApron.bounds.max.y),planRotation*Quaternion.Euler(0,angle,0));
        }
        prop("Vehicles","TransportTruck",44,-69,0);
        prop("Vehicles","ServiceVan",34,-58,180);
        prop("Vehicles","TourCart",52,-58,0);
        prop("Staff","MarshalRadio",20,-71,-25);
        prop("Staff","PitMechanic",-22,-67,15);
        prop("Staff","SafetySteward",18,-64,35);
        prop("Staff","PitMechanic",5,-65,154);
        prop("Staff","MarshalRadio",57,-71,115);
        prop("Staff","SafetySteward",55,-75,170);
        prop("Staff","PitMechanic",-33,-72,-35);
        prop("Vehicles","TourCart",-42,-67,-32);
        prop("StreetFurniture","MetalBin",24,-61);
        prop("Signage","SpeedLimit50",-42,-76.5f);
        prop("Signage","PitEntrySign",-40,-75);
        Place(Event("Signage","DirectionSign"),root,68,-86,125,.83f,2);
        Place(Decor("Lighting","PedestrianLight"),root,-74,-79,0,1,2);
        Place(Decor("Lighting","PedestrianLight"),root,-57,-78,0,1,2);
    }

    private static void RepairPaddockSignDecal(GameObject asset,string name)
    {
        var renderer=asset.GetComponentInChildren<MeshRenderer>();
        var filter=renderer.GetComponent<MeshFilter>();
        var mat=Array.FindIndex(renderer.sharedMaterials,item=>item.name=="Signal red");
        if(mat<0) throw new InvalidOperationException("Missing red sign graphic on "+asset.name);
        var mesh=Object.Instantiate(filter.sharedMesh);
        mesh.name=name;
        // The source uses single-sided graphic triangles. Retain both faces for close-ups.
        var source=mesh.GetTriangles(mat);
        var doubleSided=new int[source.Length*2];
        Array.Copy(source,doubleSided,source.Length);
        for(int i=0;i<source.Length;i+=3)
        {
            doubleSided[source.Length+i]=source[i];
            doubleSided[source.Length+i+1]=source[i+2];
            doubleSided[source.Length+i+2]=source[i+1];
        }
        mesh.SetTriangles(doubleSided,mat);
        var path=$"{Data}/{name}.asset";
        var stored=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(stored)
        {
            EditorUtility.CopySerialized(mesh,stored);
            Object.DestroyImmediate(mesh);
            mesh=stored;
        }
        else AssetDatabase.CreateAsset(mesh,path);
        filter.sharedMesh=mesh;
    }
    private void BuildClubTerrace(Transform group)
    {
        const float angle=184f;
        Vector3 center=Plan(-65,-72);
        Vector3 along=Plan(.72f,.69f), front=Plan(.69f,-.72f);
        float high=float.NegativeInfinity;
        foreach(float x in new[]{-14f,-7f,0,7f,14f})
        foreach(float y in new[]{-5.7f,0,6.1f})
        {
            float ground=GroundHeight(center+along*x+front*y);
            high=Mathf.Max(high,ground);
        }
        center.y=high+.12f;
        Model(Paddock("Buildings","SpectatorClub"),group,center,
            planRotation*Quaternion.Euler(0,angle,0),1f);
        exclusions.Add((center,17f));

        var concrete=Surface("Alder_PaddockPaving",new Color(.56f,.50f,.41f));
        var stone=Surface("Alder_TerraceWall",new Color(.41f,.37f,.31f));
        var white=Surface("Alder_Marking",new Color(.91f,.90f,.83f));
        var red=Surface("Alder_KerbRed",new Color(.79f,.14f,.10f));
        var graphite=Surface("Alder_PitAsphalt",new Color(.23f,.245f,.265f),.15f);
        var terrace=new MeshBuilder();
        var corners=new[]{new Vector2(-13.3f,-4.75f),new Vector2(-15.4f,-2.1f),
            new Vector2(-15.4f,4.5f),new Vector2(-13.0f,7.35f),new Vector2(12.8f,7.35f),
            new Vector2(15.1f,4.6f),new Vector2(15.1f,-2.5f),new Vector2(13f,-4.75f)};
        Vector3 Rim(Vector2 p)=>center+along*p.x+front*p.y;
        for(int i=0;i<corners.Length;i++)
        {
            Vector3 a=Rim(corners[i]),b=Rim(corners[(i+1)%corners.Length]);
            terrace.Quad(center,b,(a+b)*.5f,a,0);
            Vector3 aBottom=new Vector3(a.x,GroundHeight(a)-.35f,a.z);
            Vector3 bBottom=new Vector3(b.x,GroundHeight(b)-.35f,b.z);
            terrace.Quad(a,b,bBottom,aBottom,1);
            if(i>=2 && i<=5)
            {
                Span(terrace,a+Vector3.up*.17f,b+Vector3.up*.17f,.27f,.34f,2);
                int panels=Mathf.CeilToInt(Vector3.Distance(a,b)/1.6f);
                for(int panel=0;panel<panels;panel++)
                {
                    Vector3 p=Vector3.Lerp(a,b,(panel+.5f)/panels);
                    var offset=(p-center);
                    offset.y=0;
                    Span(terrace,Vector3.Lerp(a,b,(panel+.21f)/panels)+offset.normalized*.16f+Vector3.up*.18f,
                        Vector3.Lerp(a,b,(panel+.79f)/panels)+offset.normalized*.16f+Vector3.up*.18f,.022f,.11f,3);
                }
            }
        }
        MeshObject(group,"Alder_ClubTerrace",terrace,new[]{concrete,stone,white,red},true);

        var landscape=Group("ClubPlantersAndSpectatorWalk",group);
        var flowers=new[]{"A","B","C"};
        for(int i=0;i<13;i++)
        {
            float offset=-12.8f+2.05f*i;
            Vector3 pos=center+along*offset+front*(5.73f+.25f*(i%2));
            string suffix=flowers[i%flowers.Length];
            Model($"Vegetation/Shrubs/SM_Forest_Shrub_{suffix}",landscape,pos,
                Quaternion.Euler(0,i*65,0),.47f+(i%3)*.10f);
            Model($"Vegetation/Flowers/SM_Forest_Wildflower_{suffix}",landscape,pos+front*.51f,
                Quaternion.Euler(0,i*43,0),1.04f);
        }
        for(int i=0;i<3;i++)
        {
            var pos=center+along*(-9+8*i)+front*6.67f;
            Model(Decor("Staff",i==1?"PitMechanic":"MarshalRadio"),landscape,pos,
                planRotation*Quaternion.Euler(0,180+42*i,0),.96f);
        }

        var walk=new MeshBuilder();
        var route=new[]{center+along*13.9f+front*2.65f,Plan(-48,-60),Plan(-44.3f,-63)};
        for(int i=0;i<route.Length-1;i++)
        {
            Vector3 a=route[i], b=route[i+1];
            if(i>0) a.y=GroundHeight(a)+.12f;
            b.y=GroundHeight(b)+.12f;
            Span(walk,a,b,2.25f,.22f,0);
        }
        MeshObject(group,"Alder_ClubServiceWalk",walk,new[]{graphite},false);
    }

    private Func<float,float,Vector3> BuildPitPaving(Transform decor)
    {
        float deck=pitApron.bounds.max.y;
        Vector2 bay=AlderPitLayout.Service;
        float serviceLevel=deck-.72f;
        float serviceFront=bay.y-3.40f,serviceBack=bay.y+3.25f;
        var lip=stations.Where(s=>s.Center.z*signZ < -81f)
            .Select(s=>new Vector3(s.Edge[1].x*signX,s.Edge[1].y,s.Edge[1].z*signZ))
            .OrderBy(p=>p.x).ToArray();
        Vector3 Edge(float x)
        {
            for(int i=1;i<lip.Length;i++)
                if(lip[i].x>=x) return Vector3.Lerp(lip[i-1],lip[i],Mathf.InverseLerp(lip[i-1].x,lip[i].x,x));
            return lip[lip.Length-1];
        }
        // Rounded ends with a steady grade through the middle, so the connection
        // to the level bay has no crest or abrupt change in surface normal.
        float Ramp(float t)
        {
            const float blend=.24f;
            if(t<blend) return t*t/(2f*blend*(1f-blend));
            if(t>1f-blend) return 1f-Ramp(1f-t);
            return (t-.5f*blend)/(1f-blend);
        }
        Vector3 At(float x,float z)
        {
            var edge=Edge(x);
            var p=Plan(x,z,edge.y);
            float t=Mathf.InverseLerp(edge.z-.12f,AlderPitLayout.DeckFront,z);
            if(t<.001f)
            {
                if(road.Raycast(Down(p),out var hit,130)) p.y=hit.point.y+.008f;
                else p.y=edge.y+.008f;
                return p;
            }
            float smooth=t*t*(3-2*t);
            float level=Mathf.Lerp(edge.y+.008f,deck,.74f*t+.26f*smooth)+.31f*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2);
            // Level the stop and the short lane through it without moving the bay,
            // main track edge, pit entrance/exit, or the raised garage apron.
            float bayBlend=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(bay.x-39f,bay.x-9f,x)) *
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(bay.x+59f,bay.x+25f,x));
            if(bayBlend>0f)
            {
                float terrace=serviceLevel;
                if(z<serviceFront)
                    terrace=Mathf.Lerp(edge.y+.008f,serviceLevel,Ramp(Mathf.InverseLerp(edge.z-.12f,serviceFront,z)));
                else if(z>serviceBack)
                    terrace=Mathf.Lerp(serviceLevel,deck,Ramp(Mathf.InverseLerp(serviceBack,AlderPitLayout.DeckFront,z)));
                level=Mathf.Lerp(level,terrace,bayBlend);
            }
            p.y=t>=.999f ? deck : Mathf.Max(level,GroundHeight(p)+.044f);
            return p;
        }
        // Limit the forecourt to the usable lip before it swings up past the deck.
        float frontFrom=lip.Where(p=>p.z<AlderPitLayout.DeckFront-1f).Min(p=>p.x);
        float frontTo=lip.Where(p=>p.z<AlderPitLayout.DeckFront-1f).Max(p=>p.x);
        Vector3 Profile(float u,float t)
        {
            float ease=t*t*(3-2*t);
            float x=Mathf.Lerp(Mathf.Lerp(Mathf.Max(-109,frontFrom),-44,ease),
                                Mathf.Lerp(Mathf.Min(114,frontTo),63,ease),u);
            return At(x,Mathf.Lerp(Edge(x).z-.12f,AlderPitLayout.DeckFront,t));
        }
        var surface=new MeshBuilder();
        surface.Grid(100,64,Profile);
        var asphalt=Surface("Alder_PitAsphalt",new Color(.23f,.245f,.265f),.15f);
        var paving=MeshObject(decor,AlderPitLayout.PavementName,surface,new[]{asphalt},true).GetComponent<MeshCollider>();
        paving.sharedMaterial=PhysicsMaterial("Asphalt");
        Physics.SyncTransforms();

        var markings=new MeshBuilder();
        var white=Surface("Alder_Marking",new Color(.91f,.90f,.83f));
        var amber=Surface("Alder_PitAmber",new Color(.98f,.65f,.115f));
        void Stroke(Vector2 a,Vector2 b,float width,int mat,bool dashed=false)
        {
            int slices=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/(dashed?2.15f:.70f)));
            var across=new Vector2(b.y-a.y,a.x-b.x).normalized*width*.5f;
            Vector3 Project(Vector2 p)
            {
                var at=Plan(p.x,p.y);
                var ray=Down(at);
                bool hasPaving=paving.Raycast(ray,out var pavedHit,130);
                bool hasRoad=road.Raycast(ray,out var roadHit,130);
                at.y=hasPaving && hasRoad ? Mathf.Max(pavedHit.point.y,roadHit.point.y) :
                    hasPaving ? pavedHit.point.y : hasRoad ? roadHit.point.y : At(p.x,p.y).y;
                return at+Vector3.up*.022f;
            }
            for(int i=0;i<slices;i++)
            {
                if(dashed && i%2!=0) continue;
                Vector2 from=Vector2.Lerp(a,b,i/(float)slices),to=Vector2.Lerp(a,b,(i+1)/(float)slices);
                var p=Project(from-across); var q=Project(from+across);
                var r=Project(to+across); var s=Project(to-across);
                if(Vector3.Cross(q-p,r-p).y>0) markings.Quad(p,q,r,s,mat);
                else markings.Quad(p,s,r,q,mat);
            }
        }
        // Swept entry and a wider white-dashed exit taper keep the main straight readable.
        var entry=new[]{new Vector2(-96,-93.7f),new Vector2(-83,-91.7f),new Vector2(-66,-86.1f),new Vector2(-48,-79.4f)};
        var entryLower=new[]{new Vector2(-78,-93.6f),new Vector2(-64,-91.9f),new Vector2(-49,-88.7f),new Vector2(-29,-85.9f)};
        var exit=new[]{new Vector2(30,-79.3f),new Vector2(53,-80.6f),new Vector2(78,-84.8f),new Vector2(105,-92.6f)};
        var exitLower=new[]{new Vector2(31,-87.6f),new Vector2(56,-91.5f),new Vector2(77,-95.2f),new Vector2(102,-98.2f)};
        void StripeSet(Vector2[] line,bool dashed=false)
        {
            for(int i=1;i<line.Length;i++) Stroke(line[i-1],line[i],.19f,0,dashed);
        }
        StripeSet(entry);
        StripeSet(entryLower,true);
        StripeSet(exit);
        StripeSet(exitLower,true);
        // Preserve a simple race-side line along the permanent separation between the two openings.
        for(int x=-59;x<65;x+=2)
            Stroke(new Vector2(x,Edge(x).z-.22f),new Vector2(x+2,Edge(x+2).z-.22f),.15f,0);
        for(int side=-1;side<=1;side+=2)
        {
            float z=bay.y+side*2.8f;
            foreach(int end in new[]{-1,1})
            {
                float x=bay.x+end*6.15f;
                Stroke(new Vector2(x,z),new Vector2(x-end*3.45f,z),.23f,1);
                Stroke(new Vector2(x,z),new Vector2(x,z-side*1.65f),.23f,1);
            }
        }
        Stroke(bay+new Vector2(6.15f,-2.8f),bay+new Vector2(6.15f,2.8f),.25f,1);
        void Arrow(float x,float z,float heading)
        {
            var tip=new Vector2(x,z);
            var back=new Vector2(-3.2f,heading*1.05f);
            Stroke(tip+back,tip,.23f,0);
            Stroke(tip+new Vector2(-1.32f,heading*.98f),tip,.22f,0);
            Stroke(tip+new Vector2(-1.45f,-heading*.55f),tip,.22f,0);
        }
        Arrow(-66,-89.2f,-1);
        Arrow(-36,-83.0f,-1);
        Arrow(59,-85.9f,1);
        Arrow(81,-91.8f,1);
        MeshObject(decor,"Alder_PaddockPaint",markings,new[]{white,amber},false);
        return Profile;
    }

    private void RetireOldPitRamps(Transform root)
    {
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(filter.name.EndsWith("EntryRamp") || filter.name.EndsWith("ExitRamp"))
            {
                filter.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter.gameObject);
            }
            if(!filter.name.EndsWith("ParkingAndPitMarkings") || filter.sharedMesh.name=="Alder_PitDeckMarkings") continue;
            // Keep the parking stripes on the upper deck, but retire the obsolete ramp instructions.
            var source=filter.sharedMesh;
            var mesh=Object.Instantiate(source);
            mesh.name="Alder_PitDeckMarkings";
            var vertices=source.vertices.Select(p=>filter.transform.TransformPoint(p).z*signZ).ToArray();
            for(int s=0;s<source.subMeshCount;s++)
            {
                var incoming=source.GetTriangles(s);
                var kept=new List<int>();
                for(int i=0;i<incoming.Length;i+=3)
                    if(vertices[incoming[i]]>=AlderPitLayout.DeckFront-.03f &&
                       vertices[incoming[i+1]]>=AlderPitLayout.DeckFront-.03f &&
                       vertices[incoming[i+2]]>=AlderPitLayout.DeckFront-.03f)
                        kept.AddRange(new[]{incoming[i],incoming[i+1],incoming[i+2]});
                mesh.SetTriangles(kept,s);
            }
            filter.sharedMesh=StoreMesh(mesh.name,mesh);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }
    }

    private void RepositionPitSpectators(Transform decor,Func<float,float,Vector3> profile)
    {
        int foliage=0, crew=0;
        foreach(Transform child in decor)
        {
            string asset=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject);
            if(asset.Contains("/Shrubs/") || asset.Contains("/Flowers/"))
            {
                child.position=profile(foliage%2==0 ? .976f : .987f,.28f+.49f*(foliage/2)/7f)+Vector3.up*.11f;
                foliage++;
            }
            else if(asset.Contains("/Staff/"))
            {
                child.position=profile(.949f,.29f+.081f*crew++)+Vector3.up*.11f;
            }
            else continue;
            PrefabUtility.RecordPrefabInstancePropertyModifications(child);
        }
    }

    private void BuildPaddockForecourt(Transform group)
    {
        var decor=Group("PaddockForecourtAndGantry208",group);
        float deck=pitApron.bounds.max.y;
        float street=stations.OrderBy(s=>FlatDistance(s.Center,Plan(0,-110))).First().Edge[1].z/signZ;
        float front=signZ<0 ? -pitApron.bounds.max.z : pitApron.bounds.min.z;
        var paved=BuildPitPaving(decor);
        var walls=new MeshBuilder();
        var white=Surface("Alder_Marking",new Color(.91f,.90f,.83f));
        var red=Surface("Alder_KerbRed",new Color(.79f,.14f,.10f));
        var concrete=Surface("Alder_Concrete",new Color(.56f,.55f,.50f));
        var metal=Surface("Alder_Galvanized",new Color(.63f,.68f,.71f),.38f,.64f);

        // Keep the original position of the gantry and the back-of-house wall.
        Vector3 Profile(float u,float t)
        {
            float shift=t*t*(3-2*t);
            float left=-61.95f+29*shift,right=71.95f-22*shift;
            Vector3 p=Plan(Mathf.Lerp(left,right,u),Mathf.Lerp(street,front,t));
            float level=Mathf.Lerp(4.025f,deck,.74f*t+.26f*shift)+.31f*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2);
            p.y=t>=.999f?deck:Mathf.Max(level,GroundHeight(p)+.08f);
            return p;
        }

        var gate=Model(Paddock("Facilities","StartGantry208"),decor,Profile(.50f,.46f),
            planRotation*Quaternion.Euler(0,180,0),1f);
        gate.transform.localScale=new Vector3(1.33f,1.1f,1);
        RepairPaddockSignDecal(gate,"Alder_PaddockGantrySign");
        foreach(float x in new[]{-15.7f,15.7f})
        {
            Vector3 foot=gate.transform.TransformPoint(new Vector3(x,0,0));
            walls.Box(foot+Vector3.down*.20f,new Vector3(2.2f,.42f,1.95f),0);
        }
        // Modular low concrete service wall with galvanized handrails behind the grid.
        for(int j=0;j<23;j++)
        {
            float l=.275f+j*.0214f;
            var a=Profile(l,.967f);
            var b=Profile(l+.0208f,.967f);
            Span(walls,a+Vector3.up*.33f,b+Vector3.up*.33f,.39f,.66f,0);
            Span(walls,a+Vector3.up*1.12f,b+Vector3.up*1.12f,.047f,.046f,1);
            Span(walls,a+Vector3.up*.82f,b+Vector3.up*.82f,.043f,.045f,1);
            walls.Box(a+Vector3.up*.85f,new Vector3(.065f,.56f,.07f),1);
        }
        MeshObject(decor,"Alder_PaddockServiceWall",walls,new[]{concrete,metal},true);
        BuildPaddockSpectatorWalk(decor,paved,concrete,white,red,metal);
        for(int i=0;i<7;i++)
        {
            Vector3 pos=paved(.949f,.29f+i*.081f)+Vector3.up*.11f;
            Model(Decor("Staff",i%2==0?"MarshalRadio":"PitMechanic"),decor,pos,
                planRotation*Quaternion.Euler(0,147+i*14,0),1);
        }
    }
    private void BuildPaddockSpectatorWalk(Transform root,Func<float,float,Vector3> profile,
                                           Material concrete,Material white,Material red,Material metal,bool decorate=true)
    {
        var bank=Surface("Alder_PaddockGrass",new Color(.27f,.39f,.117f));
        var walk=new MeshBuilder();
        const int count=16;
        for(int i=0;i<count;i++)
        {
            float a=.27f+.55f*i/count,b=.27f+.55f*(i+1)/count;
            Vector3 lip(float t,float padding,float level) =>
                profile(.963f+padding*.46f+.003f*Mathf.Cos(t*5.25f),t)+Vector3.up*level;
            var p0=lip(a,-.021f,.09f); var p1=lip(b,-.021f,.09f);
            var q0=lip(a,.025f,.09f); var q1=lip(b,.025f,.09f);
            var r0=lip(a,.067f,.24f); var r1=lip(b,.067f,.24f);
            walk.Quad(p0,p1,q1,q0,0);
            walk.Quad(q0,q1,r1,r0,1);
            Span(walk,p0+Vector3.up*.13f,p1+Vector3.up*.13f,.21f,.25f,i%2==0?2:3);
            Span(walk,q0+Vector3.up*.88f,q1+Vector3.up*.88f,.041f,.050f,4);
            Span(walk,q0+Vector3.up*.49f,q1+Vector3.up*.49f,.033f,.045f,4);
            walk.Box(q0+Vector3.up*.50f,new Vector3(.057f,1.04f,.062f),4);
            if(decorate && i%2==0)
            {
                var pos=Vector3.Lerp(q0,r0,.68f);
                string suffix=((char)('A'+i%3)).ToString();
                Model($"Vegetation/Shrubs/SM_Forest_Shrub_{suffix}",root,
                    pos+Vector3.up*.06f,Quaternion.Euler(0,26*i,0),.58f);
                Model($"Vegetation/Flowers/SM_Forest_Wildflower_{suffix}",root,
                    pos+Plan(-.45f,0,.06f),Quaternion.identity,1.1f);
            }
        }
        MeshObject(root,"Alder_PaddockSpectatorWalk",walk,new[]{concrete,bank,white,red,metal},false);
    }

    private void BuildPaddockFootbridge(Transform parent)
    {
        var builder=new MeshBuilder();
        var concrete=Surface("Alder_Concrete",new Color(.56f,.55f,.50f));
        var metal=Surface("Alder_Galvanized",new Color(.63f,.68f,.71f),.38f,.64f);
        var red=Surface("Alder_KerbRed",new Color(.79f,.14f,.10f));
        var navy=Surface("Alder_BridgeRoof",new Color(.105f,.143f,.19f),.39f,.40f);
        Vector3 a=Plan(-45,-141.2f,10.33f);
        Vector3 b=Plan(-29,-90.9f,10.33f);
        Vector3 run=(b-a).normalized,side=Vector3.Cross(Vector3.up,run);
        Span(builder,a,b,2.85f,.43f,0);
        for(int sign=-1;sign<=1;sign+=2)
        {
            Vector3 offset=side*sign*1.35f;
            Span(builder,a+offset+Vector3.up*1.04f,b+offset+Vector3.up*1.04f,.071f,.073f,1);
            Span(builder,a+offset+Vector3.up*.69f,b+offset+Vector3.up*.69f,.049f,.049f,1);
            for(int i=0;i<=22;i++)
            {
                var p=Vector3.Lerp(a,b,i/22f)+offset;
                builder.Box(p+Vector3.up*.53f,new Vector3(.069f,1.11f,.069f),1);
                if(i%3==0 && i<22)
                {
                    var next=Vector3.Lerp(a,b,(i+1)/22f)+offset;
                    Span(builder,p+Vector3.up*.23f,next+Vector3.up*.23f,.08f,.26f,i%2==0?2:3);
                }
            }
        }
        foreach(var support in new[]{a,b})
        {
            if(road.Raycast(Down(support),out _,130))
                throw new InvalidOperationException("The paddock bridge support overlaps asphalt.");
            float foot=GroundHeight(support)-.12f;
            builder.Box(new Vector3(support.x,(support.y+foot)*.5f,support.z),
                new Vector3(.82f,support.y-foot,1.14f),0);
            Vector3 brace=support+side*1.08f+Vector3.down*.20f;
            Span(builder,new Vector3(support.x,foot+1.55f,support.z),brace,.14f,.16f,1);
            exclusions.Add((support,3.8f));
        }
        for(int i=0;i<13;i++)
        {
            float step=i/12f;
            Vector3 p=a-run*(.46f*i);
            p.y=Mathf.Lerp(a.y-.21f,GroundHeight(p)+.16f,step);
            builder.Box(p-Vector3.up*.12f,new Vector3(2.76f,.24f,.47f),Quaternion.LookRotation(run),0);
        }
        MeshObject(parent,"Alder_PaddockFootbridge",builder,new[]{concrete,metal,red,navy},false);
    }
    // Retain the hand-dressed forest. Only clear trees/shrubs inside the widened
    // road or its safety runoffs, and seat survivors on the updated terrain.
    private void RefreshForest(Transform parent)
    {
        int cleared=0;
        foreach (Transform cell in parent)
        foreach (var plant in cell.Cast<Transform>().ToArray())
        {
            var p=plant.position;
            Station station=stations[0];
            float distance=float.PositiveInfinity;
            for (int i=0;i<stations.Count;i+=3)
            {
                Vector3 d=stations[i].Center-p;
                float squared=d.x*d.x+d.z*d.z;
                if (squared<distance) { distance=squared; station=stations[i]; }
            }
            int side=Vector3.Dot(p-station.Center,Outward(station,1))>0 ? 1 : 0;
            float clearance=FlatDistance(station.Center,station.Edge[side])+station.RailOffset[side]+2.9f;
            if (distance<clearance*clearance ||
                exclusions.Any(e=>FlatDistance(p,e.position)<e.radius) || !Ground(p,out var hit))
            {
                Object.DestroyImmediate(plant.gameObject);
                cleared++;
            }
            else if (Mathf.Abs(p.y-hit.point.y)>.15f)
            {
                p.y=hit.point.y-(plant.name.Contains("Shrub") ? .04f : .09f);
                plant.position=p;
            }
        }
        Debug.Log($"Cleared {cleared} plants for the updated circuit.");
    }

    private void BuildStands(Transform parent)
    {
        var concrete=Surface("Alder_Concrete",new Color(.56f,.55f,.50f));
        var steel=Surface("Alder_StandFrames",new Color(.46f,.50f,.54f),.34f,.55f);
        var seats=Surface("Alder_SeatBlue",new Color(.09f,.26f,.62f));
        var colors=new[]{new Color(.84f,.19f,.12f),new Color(.97f,.67f,.11f),
            new Color(.12f,.46f,.76f),new Color(.29f,.60f,.30f),new Color(.74f,.57f,.42f)};
        var palette=new List<Material>{concrete,steel,seats};
        for(int i=0;i<colors.Length;i++) palette.Add(Surface("Alder_Crowd"+i,colors[i]));
        var positions=new[]{
            (-150f,120f,-24f,32,11),(-194f,27f,-74f,32,10),
            (163f,90f,34f,32,10),(176f,-58f,-81f,34,11),(13f,35f,24f,19,7)
        };
        for(int index=0;index<positions.Length;index++)
        {
            var site=positions[index];
            var center=Plan(site.Item1,site.Item2);
            var rot=planRotation*Quaternion.Euler(0,site.Item3,0);
            float half=site.Item4*.52f,high=float.NegativeInfinity;
            var bases=new List<(Vector3 p,float h)>();
            for(float x=-half;x<=half;x+=1.25f)
            for(float z=-.7f;z<site.Item5*.69f;z+=.8f)
            {
                Vector3 test=center+rot*new Vector3(x,0,z);
                if(road.Raycast(Down(test),out _,130))
                    throw new InvalidOperationException("Grandstand footprint enters the road: "+(index+1));
            }
            foreach(float x in new[]{-half,0,half})
            foreach(float z in new[]{-1f,site.Item5*.67f})
            {
                var q=center+rot*new Vector3(x,0,z);
                float h=GroundHeight(q);
                high=Mathf.Max(high,h);
                bases.Add((q,h));
            }
            center.y=high+.10f;
            var builder=new MeshBuilder();
            void Box(float x,float y,float z,float w,float h,float d,int material)
                => builder.Box(center+rot*new Vector3(x,y,z),new Vector3(w,h,d),rot,material);
            for(int row=0;row<site.Item5;row++)
            {
                float y=.28f+.34f*row,z=.69f*row;
                Box(0,y-.12f,z,site.Item4*1.05f,.24f,.70f,0);
                for(int seat=0;seat<site.Item4;seat++)
                {
                    float x=(seat-(site.Item4-1)*.5f)*.94f;
                    if(seat%9==0) continue;
                    Box(x,y+.09f,z,.65f,.16f,.48f,2);
                    Box(x,y+.24f,z+.20f,.65f,.30f,.104f,2);
                    if(random.NextDouble()>.76) continue;
                    int color=3+random.Next(colors.Length);
                    Box(x,y+.39f,z-.01f,.35f,.47f,.32f,color);
                    Box(x,y+.68f,z-.024f,.18f,.18f,.17f,7);
                }
            }
            foreach(var b in bases)
            {
                float height=center.y-b.h+.24f+Mathf.Max(0,Vector3.Dot(b.p-center,rot*Vector3.forward))*.46f;
                builder.Box(new Vector3(b.p.x,b.h-.13f+height*.5f,b.p.z),new Vector3(.38f,height,.42f),rot,1);
            }
            for(int section=0;section<4;section++)
                Box((section-1.5f)*site.Item4*.2625f,.64f,-.46f,site.Item4*.26f,.78f,.21f,section%2==0?0:2);
            Box(0,.43f+site.Item5*.34f,site.Item5*.69f-.35f,site.Item4*1.05f,.075f,.085f,1);
            MeshObject(parent,"Alder_Grandstand_"+(index+1),builder,palette.ToArray(),false);
            exclusions.Add((center,half+4.2f));
        }
    }

    private void BuildBridges(Transform parent)
    {
        var concrete=Surface("Alder_Concrete",new Color(.56f,.55f,.50f));
        var metal=Surface("Alder_Galvanized",new Color(.63f,.68f,.71f),.38f,.64f);
        var red=Surface("Alder_KerbRed",new Color(.79f,.14f,.10f));
        var navy=Surface("Alder_BridgeRoof",new Color(.105f,.143f,.19f),.39f,.4f);
        var sites=new[]{Plan(31,-3),Plan(143,16)};
        for(int index=0;index<sites.Length;index++)
        {
            var s=stations.OrderBy(p=>FlatDistance(p.Center,sites[index])).First();
            var across=Outward(s,1);
            float deck=s.Center.y+5.9f;
            Vector3 a=s.Edge[0]-across*(s.RailOffset[0]+3.0f);
            Vector3 b=s.Edge[1]+across*(s.RailOffset[1]+3.0f);
            a.y=b.y=deck;
            var direction=Vector3.Cross(Vector3.up,across);
            var builder=new MeshBuilder();
            Span(builder,a,b,2.85f,.48f,0);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 edge=direction*side*1.33f;
                Span(builder,a+edge+Vector3.up*.97f,b+edge+Vector3.up*.97f,.068f,.075f,1);
                Span(builder,a+edge+Vector3.up*.61f,b+edge+Vector3.up*.61f,.045f,.059f,1);
                for(int i=0;i<=14;i++)
                    builder.Box(Vector3.Lerp(a,b,i/14f)+edge+Vector3.up*.49f,new Vector3(.075f,.98f,.075f),1);
                var end=side<0?a:b;
                var pier=end-across*side*.85f;
                float level=GroundHeight(pier),rise=deck-level;
                if(rise>.2f) builder.Box(new Vector3(pier.x,level+rise*.5f,pier.z),new Vector3(.91f,rise,.91f),0);
                exclusions.Add((end,3));
                // Landings and stepped access built on the actual slope.
                for(int step=0;step<12;step++)
                {
                    float fraction=(step+1)/12f;
                    var p=end+across*(side*step*.48f);
                    float baseHeight=GroundHeight(p);
                    float top=Mathf.Lerp(deck-.23f,baseHeight+.09f,fraction);
                    if(top>baseHeight)
                        builder.Box(new Vector3(p.x,(top+baseHeight)*.5f,p.z),new Vector3(2.69f,top-baseHeight,.49f),
                            Quaternion.LookRotation(across),0);
                }
            }
            if(index==0)
            {
                Span(builder,a+Vector3.up*2.62f,b+Vector3.up*2.62f,3.1f,.15f,3);
                foreach(var end in new[]{a,b})
                foreach(int side in new[]{-1,1})
                    builder.Box(end+direction*side*1.36f+Vector3.up*1.35f,new Vector3(.11f,2.7f,.11f),1);
                foreach(float t in new[]{.22f,.76f})
                {
                    var p=Vector3.Lerp(a,b,t);
                    Span(builder,p-direction*1.56f+Vector3.up*2.72f,p+direction*1.56f+Vector3.up*2.72f,1.25f,.25f,2);
                }
            }
            MeshObject(parent,"Alder_PedestrianBridge_"+(index+1),builder,new[]{concrete,metal,red,navy},false);
        }
    }
    public static string ForestCellName(int x,int z)
    {
        string Coordinate(int value) => (value<0?"N":"P")+Mathf.Abs(value).ToString("D2");
        return $"ForestCell_X{Coordinate(x)}_Z{Coordinate(z)}";
    }
    private void BuildForest(Transform parent)
    {
        var treeTypes=new[]{"TallConifer","MidConifer","Broadleaf","SmallTree"};
        var cells=new Dictionary<Vector2Int,Transform>();
        var placed=new List<Vector3>();
        for(int trial=0;trial<9500 && placed.Count<760;trial++)
        {
            float x=-222+(float)random.NextDouble()*444,y=-164+(float)random.NextDouble()*343;
            var p=Plan(x,y);
            if(x>-86 && x<72 && y>-107 && y<-42) continue;
            if(!Ground(p,out var hit) || hit.normal.y<.80f) continue;
            if(exclusions.Any(e=>FlatDistance(p,e.position)<e.radius)) continue;
            int nearest=0;
            float dist=1000;
            for(int i=0;i<stations.Count;i+=2)
            {
                float d=FlatDistance(stations[i].Center,p);
                if(d<dist) { dist=d; nearest=i; }
            }
            var station=stations[nearest];
            int side=Vector3.Dot(p-station.Center,Outward(station,1))>0?1:0;
            float sealedRoad=FlatDistance(station.Center,station.Edge[side]);
            if(dist<sealedRoad+3.2f+station.RailOffset[side]) continue;
            bool inner=Mathf.Abs(x)<158 && y>-95 && y<111;
            if(placed.Any(v=>FlatDistance(p,v)<(inner?4.8f:5.4f))) continue;
            if(!inner && dist>73 && random.NextDouble()<.68) continue;
            int type=inner?(random.NextDouble()<.69?2:random.Next(1,4)):random.Next(0,3);
            string suffix=((char)('A'+random.Next(3))).ToString();
            p.y=hit.point.y-.09f;
            var key=new Vector2Int(Mathf.FloorToInt(x/45),Mathf.FloorToInt(y/45));
            if(!cells.TryGetValue(key,out var cell))
            {
                cell=Group(ForestCellName(key.x,key.y),parent);
                cells.Add(key,cell);
            }
            float size=(.88f+(float)random.NextDouble()*.47f)*(inner?.93f:1.07f);
            Model($"Vegetation/Trees/SM_Forest_{treeTypes[type]}_{suffix}",cell,p,Quaternion.Euler(0,random.Next(360),0),size);
            placed.Add(p);
            if(placed.Count%4==0)
            {
                var shrub=p+new Vector3(1.3f,0,.8f);
                shrub.y=GroundHeight(shrub)-.04f;
                Model($"Vegetation/Shrubs/SM_Forest_Shrub_{suffix}",cell,shrub,Quaternion.Euler(0,random.Next(360),0),size);
            }
        }
        if(placed.Count<100) throw new InvalidOperationException($"Too few vegetation placements: {placed.Count}. Terrain bounds: {terrain.bounds}");
        Debug.Log($"Forest: {placed.Count} trees in {cells.Count} spatial groups.");
    }

    private const float FinishLineX = -5f;
    private const float GridStartX = -27f;
    private const float Pace = 1.15f;
    private const float GridLaunchSpeed = 24f * Pace;
    private const float GridForwardSpeed = 57.5f * Pace;
    private static readonly float[] GridCornerSpeeds = { 0f, 23f, 21f, 22f };
    internal static readonly Vector2[] StartingGrid =
    {
        new Vector2(GridStartX, -119f),
        new Vector2(GridStartX, -101f),
        new Vector2(GridStartX - 21f, -119f),
        new Vector2(GridStartX - 21f, -101f)
    };

    private Station FinishStation() => stations.Where(s=>s.Center.z*signZ<-101f)
        .OrderBy(s=>Mathf.Abs(s.Center.x*signX-FinishLineX)).First();

    private void PlaceGates(Transform[] gates)
    {
        var finish=FinishStation();
        Vector3 at=Plan(FinishLineX,finish.Center.z*signZ);
        if(!road.Raycast(Down(at),out var hit,130))
            throw new InvalidOperationException("No road at the finish line.");
        gates[0].SetPositionAndRotation(hit.point,Quaternion.LookRotation(Plan(1,0)));
        for(int i=1;i<gates.Length;i++)
        {
            int stationIndex=stations.Count*i/gates.Length;
            var direction=stations[stationIndex+1].Center-stations[stationIndex-1].Center;
            direction.y=0;
            gates[i].SetPositionAndRotation(stations[stationIndex].Center,Quaternion.LookRotation(direction));
        }
    }

    private void RefreshRaceCourse()
    {
        var hud=Object.FindObjectOfType<AlderRaceHud>();
        var so=new SerializedObject(hud);
        var gatesProperty=so.FindProperty("gates");
        var gates=Enumerable.Range(0,gatesProperty.arraySize)
            .Select(i=>(Transform)gatesProperty.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        PlaceGates(gates);

        var alignment=stations.Select(s=>new Vector2(s.Center.x,s.Center.z)).ToArray();
        UpdateAlignment(so.FindProperty("course"),alignment);
        var plan=alignment.Select(p=>new Vector2(p.x*signX,p.y*signZ)).ToArray();
        Rect window=MapWindow(plan);
        so.FindProperty("mapBounds").rectValue=window;
        so.FindProperty("mapAxes").vector2Value=new Vector2(signX,signZ);
        SetGateWidth(so);

        var map=GameObject.Find("AlderTrackMap").GetComponent<RawImage>();
        var source=map.transform.parent.Find("MapRoadTop").GetComponent<Image>();
        map.texture=BuildMapTexture(plan,window,source.color);
        var racers=so.FindProperty("racers");
        for(int i=1;i<racers.arraySize;i++)
        {
            var racer=(Transform)racers.GetArrayElementAtIndex(i).objectReferenceValue;
            if (racer.TryGetComponent(out CircuitAutopilot driver))
                SetDriverLine(new SerializedObject(driver),i);
        }
    }

    private void SetDriverLine(SerializedObject driver,int index)
    {
        var lane=stations.Select(station=>
        {
            Vector3 p=index==2 ? station.Center : station.Center+Outward(station,1)*8.4f;
            return new Vector2(p.x,p.z);
        }).ToArray();
        UpdateAlignment(driver.FindProperty("centerline"),lane);
        driver.ApplyModifiedPropertiesWithoutUndo();
    }
    private void SetGateWidth(SerializedObject hud)
    {
        hud.FindProperty("gateHalfWidth").floatValue=
            FlatDistance(stations[0].Edge[0],stations[0].Edge[1])*.5f+.25f;
        hud.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void UpdateAlignment(SerializedProperty property,Vector2[] alignment)
    {
        property.arraySize=alignment.Length;
        for (int i=0;i<alignment.Length;i++) property.GetArrayElementAtIndex(i).vector2Value=alignment[i];
    }

    private static Rect MapWindow(Vector2[] plan) => Rect.MinMaxRect(
        plan.Min(v=>v.x)-12,plan.Min(v=>v.y)-12,plan.Max(v=>v.x)+12,plan.Max(v=>v.y)+12);

    private void BuildDriver(Transform root)
    {
        var playerStart=BuildGridCar(root,0,"PlayerCar");
        var second=BuildGridCar(root,1,"GridCar02");
        var third=BuildGridCar(root,2,"GridCar03");
        var fourth=BuildGridCar(root,3,"GridCar04");

        var race=Group("RaceSession");
        var gates=new Transform[4];
        gates[0]=Group("StartFinishGate",race);
        for(int i=1;i<gates.Length;i++) gates[i]=Group($"SectorGate{i:00}",race);
        PlaceGates(gates);
        var hud=race.gameObject.AddComponent<AlderRaceHud>();
        hud.Bind(playerStart,gates,3);
        SetGateWidth(new SerializedObject(hud));
        InstallGameSceneUI(hud,new[]{playerStart.transform,second.transform,third.transform,fourth.transform});
        BuildFixedCamera();
    }

    private void InstallGameSceneUI(AlderRaceHud session,Transform[] cars)
    {
        const string gamePath="Assets/Scenes/GameScene.unity";
        var target=SceneManager.GetActiveScene();
        var source=EditorSceneManager.OpenScene(gamePath,OpenSceneMode.Additive);
        GameObject canvas;
        try
        {
            var sourceRoots=source.GetRootGameObjects();
            GameObject CopyRoot(string name)
            {
                var copy=Object.Instantiate(sourceRoots.Single(root=>root.name==name));
                copy.name=name;
                SceneManager.MoveGameObjectToScene(copy,target);
                return copy;
            }
            canvas=CopyRoot("CanvasUI");
            CopyRoot("EventSystem");
        }
        finally
        {
            EditorSceneManager.CloseScene(source,true);
        }

        var raceHud=canvas.transform.Find("RaceHud");
        var controller=new SerializedObject(raceHud.GetComponent<RaceHudController>());
        controller.FindProperty("car").objectReferenceValue=cars[0].GetComponent<CarController>();
        controller.FindProperty("showTestTrackPit").boolValue=false;
        controller.ApplyModifiedPropertiesWithoutUndo();

        var lap=raceHud.Find("LapCounter").GetComponentInChildren<Text>(true);
        var position=raceHud.Find("RacePosition").GetComponentInChildren<Text>(true);
        position.transform.parent.gameObject.SetActive(false);
        var rankPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Prefabs/RaceLeaderboard.prefab");
        var liveRanks = ((GameObject)PrefabUtility.InstantiatePrefab(rankPrefab, raceHud)).GetComponent<RaceLeaderboardView>();
        var track=CopyHudLabel(lap,lap.transform.parent,"TrackName");
        track.rectTransform.anchoredPosition+=Vector2.down*46f;
        track.fontSize=24;
        track.text="ALDER CIRCUIT";

        var countdown=CopyHudLabel(lap,raceHud,"StartingCountdown");
        var labelRect=countdown.rectTransform;
        labelRect.anchorMin=labelRect.anchorMax=new Vector2(.5f,1f);
        labelRect.pivot=new Vector2(.5f,1f);
        labelRect.anchoredPosition=new Vector2(0,-137);
        labelRect.sizeDelta=new Vector2(390,115);
        countdown.fontStyle=FontStyle.Bold;
        countdown.fontSize=76;
        countdown.text="准备发车";
        var outline=countdown.gameObject.AddComponent<Outline>();
        outline.effectColor=new Color(0,0,0,.85f);
        outline.effectDistance=new Vector2(2f,-2f);

        var map=raceHud.Find("MiniMap");
        var dot=(RectTransform)map.Find("MapPlayer");
        Color trackColor=map.Find("MapRoadTop").GetComponent<Image>().color;
        foreach(Transform child in map)
            if(child.name.StartsWith("MapRoad",StringComparison.Ordinal)) child.gameObject.SetActive(false);

        var artwork=new GameObject("AlderTrackMap",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        artwork.transform.SetParent(map,false);
        var imageRect=artwork.rectTransform;
        imageRect.anchorMin=Vector2.zero;
        imageRect.anchorMax=Vector2.one;
        imageRect.offsetMin=new Vector2(9,8);
        imageRect.offsetMax=new Vector2(-9,-8);
        artwork.raycastTarget=false;

        var alignment=stations.Select(s=>new Vector2(s.Center.x,s.Center.z)).ToArray();
        var plan=alignment.Select(point=>new Vector2(point.x/signX,point.y/signZ)).ToArray();
        Rect window=MapWindow(plan);
        artwork.texture=BuildMapTexture(plan,window,trackColor);
        dot.SetParent(imageRect,false);
        dot.anchorMin=dot.anchorMax=Vector2.zero;
        dot.pivot=new Vector2(.5f,.5f);
        dot.sizeDelta=new Vector2(10,10);
        dot.GetComponent<Image>().raycastTarget=false;
        var opponentDots=new RectTransform[cars.Length-1];
        var colors=new Color32[] { new Color32(105,201,255,255), new Color32(255,147,93,255), new Color32(143,232,152,255) };
        for (int i=0; i<opponentDots.Length; i++)
        {
            var marker=Object.Instantiate(dot,imageRect,false);
            marker.name=$"MapOpponent{i+1:00}";
            marker.SetSiblingIndex(i);
            marker.sizeDelta=new Vector2(8,8);
            marker.GetComponent<Image>().color=colors[i%colors.Length];
            opponentDots[i]=marker;
        }
        session.BindDisplay(lap,countdown,position,dot,opponentDots,window,cars,alignment,new Vector2(signX,signZ),liveRanks);
    }

    private static Text CopyHudLabel(Text source,Transform parent,string name)
    {
        var label=Object.Instantiate(source,parent,false);
        label.name=name;
        label.raycastTarget=false;
        return label;
    }

    private static Texture2D BuildMapTexture(Vector2[] plan,Rect window,Color trackColor)
    {
        const int width=464,height=308;
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,false);
        tex.SetPixels32(new Color32[width*height]);
        var color=(Color32)trackColor;
        Vector2 Pixel(Vector2 p)=>new Vector2((p.x-window.xMin)/window.width*(width-1),
                                             (p.y-window.yMin)/window.height*(height-1));
        for(int i=0;i<plan.Length;i++)
        {
            var a=Pixel(plan[i]);
            var b=Pixel(plan[(i+1)%plan.Length]);
            int count=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)));
            for(int j=0;j<=count;j++)
            {
                Vector2 p=Vector2.Lerp(a,b,j/(float)count);
                int x=Mathf.RoundToInt(p.x),y=Mathf.RoundToInt(p.y);
                for(int dx=-2;dx<=2;dx++)
                for(int dy=-2;dy<=2;dy++)
                    if(dx*dx+dy*dy<=5 && x+dx>=0 && x+dx<width && y+dy>=0 && y+dy<height)
                        tex.SetPixel(x+dx,y+dy,color);
            }
        }
        tex.Apply();
        string path=Data+"/AlderTrackMap.png";
        File.WriteAllBytes(path,tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    private RaceStartCountdown BuildGridCar(Transform root,int index,string name)
    {
        var slot=StartingGrid[index];
        var spawn=Plan(slot.x,slot.y);
        if(!road.Raycast(Down(spawn),out var hit,130))
            throw new InvalidOperationException("No road at starting grid slot "+index);
        const float carLength=10f;
        float carScale=carLength/4.08f;
        var player=Group(name,root).gameObject;
        var collider=player.AddComponent<BoxCollider>();
        // The player uses tire forces; the other cars keep the existing scripted drive.
        if(index==0) collider.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/Materials/PlayerChassis.physicMaterial");
        collider.size=new Vector3(1.83f,.85f,4.05f)*carScale;
        collider.center=new Vector3(0,-.13f*carScale,0);
        float rideHeight=collider.size.y*.5f-collider.center.y;
        player.transform.SetPositionAndRotation(hit.point+Vector3.up*(rideHeight+.08f),
            Quaternion.LookRotation(Plan(1,0)));
        var rb=player.AddComponent<Rigidbody>();
        rb.mass=900;
        rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        rb.constraints=RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        var driver=player.AddComponent<CarController>();
        var settings=new SerializedObject(driver);
        settings.FindProperty("useFourWheelDrive").boolValue=index==0;
        if (index == 0) settings.FindProperty("formulaModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/FormulaRacer/FormulaRacer.prefab");
        settings.FindProperty("automaticThrottle").boolValue=false;
        settings.FindProperty("maxForwardSpeed").floatValue=GridForwardSpeed;
        settings.FindProperty("acceleration").floatValue=28.6f*Pace;
        settings.FindProperty("fourWheelAcceleration").floatValue=20.9f*Pace;
        settings.FindProperty("braking").floatValue=38f;
        settings.FindProperty("coastingDeceleration").floatValue=6f;
        settings.FindProperty("lateralGrip").floatValue=13f;
        settings.FindProperty("resetToStartingPose").boolValue=true;
        settings.FindProperty("groundCheckDistance").floatValue=2.45f;
        settings.FindProperty("trackHalfExtents").vector2Value=new Vector2(252,220);
        settings.ApplyModifiedPropertiesWithoutUndo();

        var countdown=player.AddComponent<RaceStartCountdown>();
        var countdownSettings=new SerializedObject(countdown);
        countdownSettings.FindProperty("launchSpeed").floatValue=GridLaunchSpeed;
        countdownSettings.FindProperty("preparationSeconds").floatValue=1.5f;
        countdownSettings.FindProperty("showBuiltInDisplay").boolValue=false;
        countdownSettings.ApplyModifiedPropertiesWithoutUndo();

        if (index == 0)
        {
            AttachMyCar(player.transform, carLength * 1.2f);
            return countdown;
        }

        var visual=Model("Crimson_Racer_01/Crimson_Racer_01",player.transform,player.transform.position,
            player.transform.rotation*Quaternion.Euler(0,90,0));
        foreach(var renderer in visual.GetComponentsInChildren<MeshRenderer>())
        {
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,0);
            if(index>0)
                renderer.sharedMaterials=renderer.sharedMaterials.Select(source=>GridCarMaterial(source,index)).ToArray();
        }
        foreach(var c in visual.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        var bounds=BoundsOf(visual);
        // The showroom-size visual is independent of the grid car's physics footprint.
        visual.transform.localScale=Vector3.one*(carLength*1.2f/Mathf.Max(bounds.size.x,bounds.size.z));
        bounds=BoundsOf(visual);
        visual.transform.position+=new Vector3(player.transform.position.x-bounds.center.x,
            player.transform.position.y-rideHeight+.025f-bounds.min.y,player.transform.position.z-bounds.center.z);

        if(index>0)
        {
            var ai=player.AddComponent<CircuitAutopilot>();
            var settingsAI=new SerializedObject(ai);
            SetDriverLine(settingsAI,index);
            settingsAI.FindProperty("cruiseSpeed").floatValue=GridForwardSpeed;
            settingsAI.FindProperty("cornerSpeed").floatValue=GridCornerSpeeds[index]*Pace;
            settingsAI.FindProperty("minimumLookAhead").floatValue=7f;
            settingsAI.FindProperty("maximumLookAhead").floatValue=18f;
            settingsAI.ApplyModifiedPropertiesWithoutUndo();
        }
        return countdown;
    }

    internal static GameObject AttachMyCar(Transform player, float visualLength)
    {
        const string path = "Assets/Model/MyCar/MyCar.prefab";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!model) throw new InvalidOperationException("Missing player model: " + path);

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, player.gameObject.scene);
        var bounds = BoundsOf(visual);
        float scale = visualLength / bounds.size.z;
        var collider = player.GetComponent<BoxCollider>();
        float floor = collider.center.y - collider.size.y * .5f;
        visual.transform.SetParent(player, false);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one * scale;
        visual.transform.localPosition = new Vector3(-bounds.center.x * scale,
            floor + .025f - bounds.min.y * scale, -bounds.center.z * scale);

        // Fit the new footprint and keep the established ride height and bumper height.
        collider.size = new Vector3(bounds.size.x * scale, collider.size.y, visualLength * .98f);
        return visual;
    }

    private Material GridCarMaterial(Material source,int index)
    {
        string key=$"Alder_GridCar{index+1:00}_{source.name}";
        if(materials.TryGetValue(key,out var material)) return material;
        string path=$"{Data}/{key}.mat";
        material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material)
        {
            material=new Material(source) {name=key};
            AssetDatabase.CreateAsset(material,path);
        }
        material.CopyPropertiesFromMaterial(source);
        material.color=index==1 ? new Color(.61f,.85f,1f) :
            index==2 ? new Color(1f,.83f,.34f) : new Color(.68f,1f,.66f);
        EditorUtility.SetDirty(material);
        materials.Add(key,material);
        return material;
    }

    private IEnumerable<Vector3> CameraFramePoints()
    {
        foreach(var station in stations)
        for(int side=0;side<2;side++)
        {
            // Keep the paved route and car roof inside the shot, with no terrain or scenery padding.
            var edge=station.Edge[side];
            yield return edge;
            yield return edge+Vector3.up*2.8f;
        }
    }

    private Quaternion ReferenceCameraRotation()
    {
        // Fit the circuit silhouette to a widescreen view without stretching the image.
        const float pitch=40f*Mathf.Deg2Rad;
        Vector3 intoCircuit=Plan(0,1);
        return Quaternion.LookRotation(intoCircuit*Mathf.Cos(pitch)+Vector3.down*Mathf.Sin(pitch));
    }

    private void BuildFixedCamera()
    {
        var camera=Group("MainCamera").gameObject.AddComponent<Camera>();
        camera.tag="MainCamera";
        camera.orthographic=true;
        camera.nearClipPlane=.12f;
        camera.farClipPlane=1100f;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.38f,.49f,.60f);

        FrameFixedCamera(camera,camera.gameObject.AddComponent<AlderFixedCamera>());
        camera.gameObject.AddComponent<AudioListener>();
    }

    private void FrameFixedCamera(Camera camera,AlderFixedCamera fixedCamera)
    {
        var rotation=ReferenceCameraRotation();
        var inverse=Quaternion.Inverse(rotation);
        Vector3 low=Vector3.positiveInfinity,high=Vector3.negativeInfinity;
        foreach(Vector3 point in CameraFramePoints())
        {
            var cameraSpace=inverse*point;
            low=Vector3.Min(low,cameraSpace);
            high=Vector3.Max(high,cameraSpace);
        }
        var midpoint=rotation*((low+high)*.5f);
        camera.transform.SetPositionAndRotation(midpoint-rotation*Vector3.forward*535f,rotation);
        Vector3 extent=(high-low)*.5f*1.045f;
        fixedCamera.Frame(extent.x,extent.y);
    }

    private void CreateScene()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var environment=Group("Environment");
        var track=Model("AlderTrackOnly/Alder_Track",Group("TrackTerrainAndPitLane",environment),Vector3.zero,Quaternion.identity);
        road=track.GetComponentsInChildren<MeshCollider>().Single();
        road.sharedMaterial=PhysicsMaterial("Asphalt");
        var landscape=Model("Terrain/SM_Alder_NaturalTerrain",track.transform.parent,Vector3.zero,Quaternion.identity);
        terrain=Collider(landscape.GetComponentInChildren<MeshFilter>());
        terrain.sharedMaterial=PhysicsMaterial("Grass");
        var pit=Model("PitLane/SM_Alder_PitLane",track.transform.parent,Vector3.zero,Quaternion.identity);
        foreach(var filter in pit.GetComponentsInChildren<MeshFilter>())
            if(filter.name.EndsWith("Ramp") || filter.name.EndsWith("Apron"))
            {
                var surface=Collider(filter);
                surface.sharedMaterial=PhysicsMaterial("Asphalt");
                if(filter.name.EndsWith("Apron")) pitApron=surface;
            }
        Physics.SyncTransforms();
        LoadAlignment();
        BuildRoadside(Group("SafetyBarriers",environment));
        BuildFacilities(Group("PaddockAndRaceOperations",environment));
        RetireOldPitRamps(pit.transform);
        BuildStands(Group("Grandstands",environment));
        BuildBridges(Group("PedestrianBridges",environment));
        Physics.SyncTransforms();
        BuildDriver(Group("RaceVehicles"));
        BuildRaceConditionAssets.Install();
        var sun=Group("DirectionalSun",environment).gameObject.AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.color=new Color(1,.925f,.80f);
        sun.intensity=1.27f;
        sun.shadows=LightShadows.Soft;
        sun.shadowStrength=.78f;
        sun.transform.rotation=Quaternion.Euler(49,-47,0);
        RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.57f,.65f,.75f);
        RenderSettings.ambientEquatorColor=new Color(.44f,.49f,.50f);
        RenderSettings.ambientGroundColor=new Color(.24f,.26f,.19f);
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=510;
        RenderSettings.fogEndDistance=980;
        RenderSettings.fogColor=new Color(.51f,.61f,.68f);
        Physics.SyncTransforms();
        ValidateGeometry();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))
            throw new InvalidOperationException("Could not save the integrated scene.");
        AssetDatabase.SaveAssets();
        Debug.Log("Saved integrated circuit "+ScenePath);
    }

    private void ValidateGeometry()
    {
        int samples=0;
        foreach(var s in stations)
        foreach(var p in new[]{Vector3.Lerp(s.Center,s.Edge[0],.96f),s.Center,Vector3.Lerp(s.Center,s.Edge[1],.96f)})
        {
            if(!road.Raycast(Down(p),out var t,130) || Mathf.Abs(t.point.y-p.y)>.10f ||
               !Ground(p,out var g) || g.point.y>t.point.y-.27f)
                throw new InvalidOperationException("Road / terrain collision mismatch at "+p);
            if(Physics.Raycast(Down(p),out var top,130,~0,QueryTriggerInteraction.Ignore) &&
               top.point.y>t.point.y+.12f && !top.collider.GetComponentInParent<CarController>())
                throw new InvalidOperationException("A solid object blocks the road at "+p+": "+top.collider.name);
            samples++;
        }
        ValidateThreeCarClearance();
        ValidateCameraFraming();
        Debug.Log($"Validated {samples} road contact samples.");
    }

    private void ValidateCameraFraming()
    {
        var view=Camera.main;
        if(!view || !view.orthographic || Object.FindObjectsOfType<Camera>().Length!=1 ||
           Quaternion.Angle(view.transform.rotation,ReferenceCameraRotation())>.02f)
            throw new InvalidOperationException("The fixed race camera is invalid.");
        var frame=view.GetComponent<AlderFixedCamera>();
        foreach(float aspect in new[]{16f/9f,4f/3f,21f/9f,1567f/1004f})
        {
            view.aspect=aspect;
            view.orthographicSize=frame.SizeForAspect(aspect);
            foreach(Vector3 point in CameraFramePoints())
            {
                var vp=view.WorldToViewportPoint(point);
                if(vp.x<.02f || vp.y<.02f || vp.x>.98f || vp.y>.98f ||
                   vp.z<view.nearClipPlane || vp.z>view.farClipPlane)
                    throw new InvalidOperationException("Track is outside the race viewport.");
            }
        }
        view.ResetAspect();
        view.orthographicSize=frame.SizeForAspect(16f/9f);
        Debug.Log("Validated full circuit overview at 16:9, 4:3, 21:9 and reference aspect.");
    }

    private void ValidateThreeCarClearance()
    {
        var grid=GameObject.Find("RaceVehicles").GetComponentsInChildren<CarController>();
        var largest=Vector3.zero;
        foreach(var driver in grid)
        {
            var box=driver.GetComponent<BoxCollider>();
            largest=Vector3.Max(largest,Vector3.Scale(box.size,driver.transform.lossyScale));
        }
        const float laneSpacing = 10f;
        if (grid.Length<3 || largest.x>=laneSpacing)
            throw new InvalidOperationException("The grid does not fit three cars side by side.");
        float minimumWidth=float.PositiveInfinity;
        for(int i=0;i<stations.Count;i++)
        {
            var s=stations[i];
            var width=FlatDistance(s.Edge[0],s.Edge[1])-2*PavedShoulderWidth;
            minimumWidth=Mathf.Min(minimumWidth,width);
            var across=Outward(s,1);
            var forward=Vector3.Cross(Vector3.up,across);
            for(int lane=-1;lane<=1;lane++)
            foreach(float x in new[]{-.5f,.5f})
            foreach(float z in new[]{-.5f,.5f})
            {
                Vector3 corner=s.Center+across*(lane*laneSpacing+x*largest.x)+forward*(z*largest.z);
                if(!road.Raycast(Down(corner),out var contact,130) ||
                   (Physics.Raycast(Down(corner),out var top,130,~0,QueryTriggerInteraction.Ignore) &&
                    top.point.y>contact.point.y+.12f && !top.collider.GetComponentInParent<CarController>()))
                    throw new InvalidOperationException($"Side-by-side car clearance fails at station {i}, lane {lane}.");
            }
        }
        Debug.Log($"Minimum asphalt width {minimumWidth:F2} m. Three car footprints fit at all {stations.Count} stations.");
    }
}
