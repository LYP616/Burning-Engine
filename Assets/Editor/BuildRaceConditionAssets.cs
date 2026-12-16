using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildRaceConditionAssets
{
    private const string ScenePath = "Assets/Scenes/AlderIntegrated.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/RaceConditionHUD.prefab";
    private const string Data = "Assets/Scenes/AlderIntegrated/";
    private const float PanelWidth = 430f, PanelHeight = RaceConditionView.PanelHeight;
    private static readonly Color Ink = new Color32(242, 247, 255, 255);
    private static Font font;

    [MenuItem("Tools/Alder Circuit/Refresh Race Condition HUD and Flag")]
    public static void Refresh()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Install();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the race condition scene.");
        Debug.Log("ALDER_CONDITION_ASSETS_BAKED");
    }

    internal static void Install()
    {
        var session = Object.FindObjectOfType<AlderRaceHud>();
        var hud = Object.FindObjectOfType<RaceHudController>();
        var nitro = (RectTransform)hud.transform.Find("NitroCharge");
        font = nitro.GetComponentInChildren<Text>(true).font;
        if (!font) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab || !prefab.transform.Find("MaintenanceNotice")) prefab = BakeHudPrefab();
        var oldHud = nitro.Find("RaceConditionHUD");
        if (!oldHud) PrefabUtility.InstantiatePrefab(prefab, nitro);
        // Stack the new panel above the speed display and anchor to the right edge
        // rather than to the 16:9 centre offset used by the original Boost group.
        var speed = hud.transform.Find("SpeedReadout") as RectTransform;
        float speedTop = speed && speed.anchorMax.y == 0f
            ? speed.anchoredPosition.y + speed.rect.height * (1f - speed.pivot.y) : 139f;
        float rightMargin = speed && speed.anchorMin.x == 1f
            ? -speed.anchoredPosition.x - speed.rect.width * (1f - speed.pivot.x) : 40f;
        nitro.anchorMin = nitro.anchorMax = new Vector2(1f, 0f);
        nitro.anchoredPosition = new Vector2(-rightMargin - nitro.rect.width * (1f - nitro.pivot.x),
            speedTop + 14f + PanelHeight + 6f + nitro.rect.height * nitro.pivot.y);
        var pylon = GameObject.Find("SM_Paddock_TimingPylon208").transform;
        var existingFlag = pylon.Find("PitMaintenanceFlag");
        session.BindMaintenanceFlag(existingFlag ? existingFlag.gameObject : InstallFlag(pylon));
        EditorUtility.SetDirty(session);
    }

    private static GameObject BakeHudPrefab()
    {
        var root = new GameObject("RaceConditionHUD", typeof(RectTransform), typeof(RaceConditionView));
        var rect = (RectTransform)root.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
        rect.pivot = new Vector2(.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -6f);
        rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        root.layer = 5;

        var notice = Block("MaintenanceNotice", rect, 0f, 0f, PanelWidth, 40f, new Color32(43, 32, 22, 239));
        Block("Accent", notice.rectTransform, 0f, 0f, 4f, 40f, new Color32(255, 174, 47, 255));
        var noticeText = Label("NoticeText", notice.rectTransform, 13f, 0f, 407f, 40f, 15, TextAnchor.MiddleLeft);
        noticeText.text = "PIT NOW!";
        noticeText.color = new Color32(255, 218, 148, 255);
        notice.gameObject.SetActive(false);
        var settings = new SerializedObject(root.GetComponent<RaceConditionView>());
        settings.FindProperty("notice").objectReferenceValue = notice.gameObject;
        settings.FindProperty("noticeText").objectReferenceValue = noticeText;
        settings.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static RectTransform Rect(string name, RectTransform parent, float x, float y, float w, float h)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = 5;
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static Image Block(string name, RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(string name, RectTransform parent, float x, float y, float w, float h, int size, TextAnchor align)
    {
        var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = align;
        text.color = Ink;
        text.raycastTarget = false;
        return text;
    }

    private static GameObject InstallFlag(Transform pylon)
    {
        var oldFlag = pylon.Find("PitMaintenanceFlag");
        if (oldFlag) Object.DestroyImmediate(oldFlag.gameObject);
        var renderers = pylon.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) throw new InvalidOperationException("Timing pylon has no visible model.");
        Bounds tower = renderers[0].bounds;
        foreach (var renderer in renderers) tower.Encapsulate(renderer.bounds);
        var flag = new GameObject("PitMaintenanceFlag");
        flag.transform.SetParent(pylon, true);
        flag.transform.SetPositionAndRotation(new Vector3(tower.center.x + 4.8f, tower.max.y, tower.center.z), Quaternion.identity);

        var backing = MaterialFor("Alder_PitFlagBorder", new Color32(52, 42, 32, 255));
        var amber = MaterialFor("Alder_PitFlagAmber", new Color32(255, 153, 23, 255));
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pole.name = "Mount";
        pole.transform.SetParent(flag.transform, false);
        pole.transform.localPosition = new Vector3(-4.8f, 2.98f, 0);
        pole.transform.localScale = new Vector3(.32f, 6.4f, .32f);
        Object.DestroyImmediate(pole.GetComponent<BoxCollider>());
        pole.GetComponent<Renderer>().sharedMaterial = backing;

        var banner = new GameObject("Swallowtail", typeof(MeshFilter), typeof(MeshRenderer));
        banner.transform.SetParent(flag.transform, false);
        banner.transform.localPosition = new Vector3(0f, 3.8f, 0f);
        banner.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        banner.GetComponent<MeshFilter>().sharedMesh = BakeFlagMesh();
        banner.GetComponent<MeshRenderer>().sharedMaterials = new[] { backing, amber };

        var wrench = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/TuningWrench.png");
        if (!wrench) throw new InvalidOperationException("Missing tuning wrench sprite.");
        for (int side = -1; side <= 1; side += 2)
        {
            var face = new GameObject(side > 0 ? "WrenchFront" : "WrenchBack", typeof(SpriteRenderer));
            face.transform.SetParent(banner.transform, false);
            face.transform.localPosition = new Vector3(-.42f, 0f, .035f * side);
            face.transform.localRotation = Quaternion.Euler(0f, side < 0 ? 180f : 0f, 0f);
            face.transform.localScale = Vector3.one * (3.6f / Mathf.Max(wrench.bounds.size.x, wrench.bounds.size.y));
            face.GetComponent<SpriteRenderer>().sprite = wrench;
        }
        flag.SetActive(false);
        return flag;
    }

    private static Mesh BakeFlagMesh()
    {
        const string path = Data + "Alder_PitMaintenanceFlag.asset";
        var vertices = new List<Vector3>();
        var border = new List<int>();
        var field = new List<int>();
        Vector2[] outline = { new Vector2(-4.8f,-2.4f), new Vector2(5.4f,-2.4f), new Vector2(3.8f,0),
            new Vector2(5.4f,2.4f), new Vector2(-4.8f,2.4f) };
        Vector2[] inner = { new Vector2(-4.50f,-2.10f), new Vector2(4.84f,-2.10f), new Vector2(3.42f,0),
            new Vector2(4.84f,2.10f), new Vector2(-4.50f,2.10f) };
        foreach (var p in outline) vertices.Add(p);
        foreach (var p in inner) vertices.Add(p);
        int count = outline.Length;
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count;
            Triangle(border, i, j, count + i);
            Triangle(border, count + i, j, count + j);
            if (i > 0 && i < count - 1)
                Triangle(field, count, count + i, count + i + 1);
        }

        void Triangle(List<int> triangles, int a, int b, int c)
        {
            // Keep the flag legible from both sides of the track.
            triangles.AddRange(new[] { a, b, c, a, c, b });
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) { mesh = new Mesh { name = "Alder_PitMaintenanceFlag" }; AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(border, 0);
        mesh.SetTriangles(field, 1);
        mesh.normals = new Vector3[vertices.Count];
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Material MaterialFor(string name, Color color)
    {
        string path = Data + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Unlit/Color")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }
}
