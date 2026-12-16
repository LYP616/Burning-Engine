using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopTrackSelection
{
    public const string PrefabPath = "Assets/UI/Prefabs/TrackSelectionPage.prefab";
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string RankingArt = "Assets/UI/Ranking/Textures/";
    private const string ShopArt = "Assets/UI/Shop/Textures/";
    private const string GarageArt = "Assets/UI/Garage/Textures/";
    private const string SettingsArt = "Assets/UI/Settings/Textures/";
    private const string Art = "Assets/UI/TrackSelection/Textures/";
    private static readonly Color Ink = new Color32(18, 12, 44, 255);
    private static readonly Color Soft = new Color32(228, 233, 255, 255);
    private static readonly Color Gold = new Color32(255, 225, 92, 255);

    [MenuItem("Tools/NitroTop/Install Track Selection")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = GameObject.Find("CanvasUI").GetComponent<CanvasScreenSwitcher>();
        var instances = menu.GetComponentsInChildren<TrackSelectionPage>(true);
        if (instances.Length > 1) throw new InvalidOperationException("Multiple TrackSelectionPage instances.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab || !prefab.transform.Find("Layout/TrackGrid/Card_Alder/Cover"))
            prefab = Bake();
        if (instances.Length != 0) return;
        PrefabUtility.InstantiatePrefab(prefab, menu.transform);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(ScenePath);
    }

    private static GameObject Bake()
    {
        var root = new GameObject("TrackSelectionPage", typeof(RectTransform), typeof(TrackSelectionPage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var background = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, new Color32(42, 120, 215, 255));
        Stretch(background.rectTransform);
        background.raycastTarget = true;
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        Image("Background_Diagonal", layout, 0, 0, 1280, 720, Sprite("Background_Diagonal", ShopArt));
        var fields = new SerializedObject(root.GetComponent<TrackSelectionPage>());
        Bind(fields, "layout", layout);
        Header(layout, fields);
        Grid(layout, fields);
        Footer(layout, fields);
        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException(PrefabPath);
        return prefab;
    }

    private static void Header(Transform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 24, 18, 1232, 66);
        var back = StyledButton("Button_Back", header, 0, 0, 62, 64, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 12, 32, 32, "ArrowLeft");
        Bind(fields, "back", back);
        Label("Text_Title", header, 76, 0, 534, 57, "选择赛道", 45, TextAnchor.MiddleLeft);
        var selector = Panel("ModeSelector", header, 918, 0, 314, 62,
            Sprite("Panel_Indigo", ShopArt)).transform;
        var buttons = fields.FindProperty("tabs");
        string[] ids = { "Race", "Pole", "Ranked" };
        string[] titles = { "竞速赛", "计时赛", "排位赛" };
        buttons.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            int width = i == 2 ? 113 : 88;
            var button = StyledButton("Button_" + ids[i], selector, 8 + 92 * i, 6, width, 47, i == 0 ? "Gold" : "Blue");
            Label("Text_Label", button.transform, 4, 0, width - 8, 39, titles[i], 19);
            buttons.GetArrayElementAtIndex(i).objectReferenceValue = button;
        }
        Bind(fields, "activeTab", Sprite("Button_Gold", SettingsArt));
        Bind(fields, "inactiveTab", Sprite("Button_Blue", SettingsArt));
    }

    private static void Grid(Transform layout, SerializedObject fields)
    {
        var grid = Rect("TrackGrid", layout, 26, 104, 1228, 438);
        var cards = fields.FindProperty("cards");
        string[] ids = { "Alder", "Indianapolis", "Daytona", "MonteCarlo", "LeMans", "Baja" };
        string[] titles = { "ALDER CIRCUIT", "INDIANAPOLIS", "DAYTONA", "MONTE CARLO", "LE MANS", "BAJA" };
        string[] types = { "森林环道", "椭圆赛道", "高速椭圆赛道", "山地拉力", "耐力赛道", "沙漠越野" };
        string[] categories = { "方程式", "印地赛车", "房车", "拉力", "耐力", "越野" };
        string[] flags = { "", "US", "US", "MC", "FR", "MX" };
        string[] skins = { "Coral", "Blue", "Gold", "Green", "Purple", "Coral" };
        cards.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            var card = cards.GetArrayElementAtIndex(i);
            var plate = Panel("Card_" + ids[i], grid, i % 3 * 416, i / 3 * 228, 395, 205,
                Sprite("Panel_Indigo", ShopArt));
            var button = Clickable(plate);
            Bind(card, "button", button);

            var cover = Rect("Cover", plate.transform, 5, 4, 385, 140);
            Raw("Image_TrackCover", cover, 0, 0, 385, 140, Art + "Cover_" + ids[i] + ".png");
            var badge = Skin("Badge_Category", cover, 11, 8, i == 2 ? 109 : 91, 27, skins[i]);
            Label("Text_Category", badge.transform, 3, 0, badge.rectTransform.sizeDelta.x - 6, 22, categories[i], 13);

            var locked = Image("Overlay_Unavailable", cover, 0, 0, 385, 140, Sprite("Cover_Shade", Art));
            Bind(card, "availabilityOverlay", locked.gameObject);
            var lockIcon = Image("Icon_Lock", locked.transform, 176, 38, 32, 37, Sprite("Icon_Lock", GarageArt));
            lockIcon.preserveAspect = true;
            Label("Text_Unavailable", locked.transform, 12, 75, 361, 28, "未开放", 16);
            locked.gameObject.SetActive(i != 0);

            var info = Rect("TrackInfo", plate.transform, 12, 146, 371, 48);
            var flag = Image(i == 0 ? "Icon_Circuit" : "Icon_CountryFlag", info, 6, 10, 36, 26,
                i == 0 ? Sprite("Icon_RaceFlag", ShopArt) : Sprite("Flag_" + flags[i], RankingArt));
            flag.preserveAspect = true;
            Bind(card, "title", Label("Text_TrackName", info, 54, 0, 260, 30, titles[i], 22, TextAnchor.MiddleLeft));
            Label("Text_TrackType", info, 55, 25, 237, 18, types[i], 13, TextAnchor.MiddleLeft).color = Soft;
            if (i == 0)
            {
                var lap = Label("Text_BestLap", info, 248, 11, 116, 28, "暂无圈速", 14, TextAnchor.MiddleRight);
                lap.color = Gold;
                Bind(card, "bestLap", lap);
            }
            var frame = Panel("Frame_Selected", plate.transform, -2, -2, 399, 207, Sprite("Frame_Selected", ShopArt));
            Bind(card, "selectedFrame", frame.gameObject);
            frame.gameObject.SetActive(i == 0);
        }
    }

    private static void Footer(Transform layout, SerializedObject fields)
    {
        var footer = Rect("Footer", layout, 24, 619, 1232, 91);
        var car = Panel("SelectedVehicle", footer, 0, 7, 350, 78, Sprite("Panel_Indigo", ShopArt)).transform;
        Raw("Image_VehiclePreview", car, 11, 6, 123, 63, "Assets/UI/Elements/LobbyCar.renderTexture");
        Label("Text_VehicleName", car, 147, 10, 190, 32, "MYCAR", 23, TextAnchor.MiddleLeft);
        Bind(fields, "paint", Label("Text_Paint", car, 148, 38, 190, 23, "经典红", 15, TextAnchor.MiddleLeft));
        Bind(fields, "summary", Label("Text_Selection", footer, 370, 12, 594, 38, "ALDER CIRCUIT", 24));
        var details = Label("Text_ModeDetails", footer, 370, 50, 594, 24, "短赛季 · 连续三场", 16);
        details.color = Soft;
        Bind(fields, "details", details);
        var go = StyledButton("Button_Go", footer, 991, 0, 241, 91, "Gold");
        Label("Text_Label", go.transform, 10, 1, 221, 71, "开跑！", 53);
        Bind(fields, "go", go);
    }

    private static RawImage Raw(string name, Transform parent, int x, int y, int width, int height, string path)
    {
        var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
        if (!image.texture) throw new InvalidOperationException(path);
        return image;
    }

    private static Button StyledButton(string name, Transform parent, int x, int y, int w, int h, string type) =>
        Clickable(Panel(name, parent, x, y, w, h, Sprite("Button_" + type, SettingsArt)));

    private static Button Clickable(Image target)
    {
        target.raycastTarget = true;
        var button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        var colors = button.colors;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color32(202, 213, 245, 255);
        colors.disabledColor = new Color32(119, 127, 166, 255);
        button.colors = colors;
        return button;
    }

    private static Image Panel(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    private static void Bind(SerializedObject target, string name, Object value) =>
        target.FindProperty(name).objectReferenceValue = value;
    private static void Bind(SerializedProperty target, string name, Object value) =>
        target.FindPropertyRelative(name).objectReferenceValue = value;
}
