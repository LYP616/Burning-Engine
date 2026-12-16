using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class BuildNitroTopLobby
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/MainMenuLobby.prefab";
    private const string Art = "Assets/UI/MainMenu/Textures/";
    private static readonly Color Ink = new Color32(19, 12, 43, 255);
    private static Font font;

    [MenuItem("Tools/NitroTop/Install Main Menu")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = GameObject.Find("CanvasUI").GetComponent<CanvasScreenSwitcher>();
        var nav = new SerializedObject(menu);
        var home = menu.GetComponent<MainLobby>();
        var root = ObjectAt<GameObject>(nav.FindProperty("screens"), 0);
        if (!root) throw new InvalidOperationException("Menu scene has no lobby screen.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab || !prefab.GetComponent<LobbyShowcase>()) prefab = BakePrefab();

        if (root.name != prefab.name)
        {
            var replacement = (GameObject)PrefabUtility.InstantiatePrefab(prefab, menu.transform);
            replacement.transform.SetSiblingIndex(root.transform.GetSiblingIndex());
            BindScene(menu, nav, home, root, replacement);
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save MenuScene.");
        Debug.Log("NITROTOP_LOBBY_INSTALLED");
    }

    private static void BindScene(CanvasScreenSwitcher menu, SerializedObject nav, MainLobby home,
        GameObject previous, GameObject replacement)
    {
        var layout = replacement.transform.Find("Layout");
        T Find<T>(string path) where T : Component => layout.Find(path).GetComponent<T>();
        Button Choose(string path) => Find<Button>(path);

        var start = Choose("RaceActions/Button_Play");
        var flow = nav.FindProperty("flowButtons");
        var routes = nav.FindProperty("destinations");
        bool boundPlay = false;
        for (int i = 0; i < flow.arraySize; i++)
        {
            int route = routes.GetArrayElementAtIndex(i).intValue;
            if (!Inside(ObjectAt<Button>(flow, i), previous) || (route != -4 && route != -3)) continue;
            flow.GetArrayElementAtIndex(i).objectReferenceValue = start;
            boundPlay = true;
        }
        if (!boundPlay) throw new InvalidOperationException("Original PLAY binding was not found.");
        nav.FindProperty("screens").GetArrayElementAtIndex(0).objectReferenceValue = replacement;
        nav.ApplyModifiedPropertiesWithoutUndo();

        home.single = null;
        home.series = null;
        home.reward = Choose("Navigation_Right/Button_Daily");
        home.settings = Choose("Header/Button_Settings");
        home.inventory = Choose("Navigation_Left/Button_Garage");
        home.wallet = Find<Text>("Header/Currency_Coins/Text_Balance");
        home.gems = Find<Text>("Header/Currency_Gems/Text_Balance");
        home.playerLevel = Find<Text>("Header/Player_Profile/Text_PlayerName");
        home.stats = Find<Text>("Progress_Badge/Text_Progress");
        home.vehicle = Find<Text>("Showcase/LivePreview/Text_Paint");
        var bindings = new SerializedObject(home);
        Bind(bindings, "modePrevious", Choose("RaceActions/ModePicker/Button_PreviousMode"));
        Bind(bindings, "modeNext", Choose("RaceActions/ModePicker/Button_NextMode"));
        Bind(bindings, "modeName", Find<Text>("RaceActions/ModePicker/Text_ModeName"));
        Bind(bindings, "modeDescription", Find<Text>("RaceActions/ModePicker/Text_ModeDescription"));
        Bind(bindings, "levelBadge", Find<Text>("Header/Player_Profile/Badge_Level/Text_Level"));
        Bind(bindings, "levelProgress", Find<Image>("Header/Player_Profile/Progress_Track/Progress_Fill"));
        bindings.ApplyModifiedPropertiesWithoutUndo();

        var shop = menu.GetComponentInChildren<UpgradeShop>(true);
        bool boundShop = false;
        for (int i = 0; i < shop.entrances.Length; i++)
        {
            if (!Inside(shop.entrances[i], previous)) continue;
            shop.entrances[i] = Choose("Navigation_Left/Button_Shop");
            boundShop = true;
        }
        if (!boundShop) throw new InvalidOperationException("Original Shop binding was not found.");
        EditorUtility.SetDirty(shop);
        var inventory = new SerializedObject(menu.GetComponentInChildren<InventoryPage>(true));
        Bind(inventory, "badge", home.inventory.transform.Find("NewPaintDot").gameObject);
        inventory.ApplyModifiedPropertiesWithoutUndo();

        var lobbyDisplay = new SerializedObject(Object.FindObjectOfType<LobbyVehicleSwitcher>());
        Bind(lobbyDisplay, "previousButton", null);
        Bind(lobbyDisplay, "nextButton", null);
        lobbyDisplay.ApplyModifiedPropertiesWithoutUndo();
        var drag = new SerializedObject(Find<LobbyVehicleDrag>("Showcase/LivePreview/CameraView"));
        Bind(drag, "previewCamera", GameObject.Find("LobbyCarCamera").GetComponent<Camera>());
        drag.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(drag.targetObject);
        var ranking = menu.GetComponentInChildren<RankingPage>(true);
        if (ranking) BuildNitroTopRanking.BindEntry(ranking, Choose("Navigation_Left/Button_Ranking"));
        var achievements = menu.GetComponentInChildren<AchievementsPage>(true);
        if (achievements) BuildNitroTopAchievements.BindEntry(achievements, Choose("Navigation_Right/Button_Achievements"));
        var profile = menu.GetComponentInChildren<PlayerProfilePage>(true);
        if (profile) BuildNitroTopProfile.BindEntry(profile, Choose("Header/Player_Profile/Button_Profile"));
        EditorUtility.SetDirty(home);
    }

    private static bool Inside(Component component, GameObject root) =>
        component && component.transform.IsChildOf(root.transform);

    private static T ObjectAt<T>(SerializedProperty array, int i) where T : Object =>
        (T)array.GetArrayElementAtIndex(i).objectReferenceValue;

    private static void Bind(SerializedObject obj, string name, Object value) =>
        obj.FindProperty(name).objectReferenceValue = value;

    private static GameObject BakePrefab()
    {
        font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var root = new GameObject("MainMenuLobby", typeof(RectTransform), typeof(CanvasGroup)) { layer = 5 };
        var canvas = (RectTransform)root.transform;
        Stretch(canvas);
        Image("Background_Fill", canvas, 0, 0, 1280, 720, null, Ink);
        Stretch((RectTransform)canvas.GetChild(0));

        var layout = Rect("Layout", canvas, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        var view = root.AddComponent<LobbyShowcase>();
        view.layout = layout;
        var bg = Rect("Background_RaceCircuit", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        bg.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Background_RaceCircuit.jpg");
        bg.uvRect = new UnityEngine.Rect(.1f, 0, .8f, 1);
        bg.raycastTarget = false;
        var accents = Rect("Decoration_TrackAccents", layout, 0, 440, 1280, 280).gameObject.AddComponent<RawImage>();
        accents.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Decoration_TrackAccents.png");
        accents.uvRect = new UnityEngine.Rect(0, 0, 1, 280f / 720f);
        accents.raycastTarget = false;

        BuildHeader(layout);
        BuildNavigation(layout);
        BuildShowcase(layout, view);
        BuildRaceActions(layout);
        var progress = Rect("Progress_Badge", layout, 22, 624, 233, 69);
        Skin("Image_Backplate", progress, 0, 0, 233, 69, "Blue");
        Icon("Icon_Trophy", progress, 11, 11, 45, 45, "Trophy");
        Label("Text_Progress", progress, 62, 7, 162, 49, "累计完赛 0　底盘 1/3", 17, TextAnchor.MiddleLeft);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void BuildHeader(RectTransform layout)
    {
        var header = Rect("Header", layout, 0, 0, 1280, 130);
        Image("Image_Logo", header, 500, 1, 280, 130, Sprite("Logo_NitroTop")).preserveAspect = true;
        var profile = Rect("Player_Profile", header, 20, 12, 304, 68);
        var badge = Image("Badge_Level", profile, 0, 0, 67, 67, Sprite("Badge_Level")).rectTransform;
        Label("Text_Level", badge, 4, 0, 59, 61, "1", 32);
        Label("Text_PlayerName", profile, 76, 3, 222, 29, "玩家", 25, TextAnchor.MiddleLeft);
        var track = Image("Progress_Track", profile, 79, 40, 146, 13, null, Ink).rectTransform;
        var fill = Image("Progress_Fill", track, 2, 2, 142, 9, Sprite("Button_Cyan"));
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillAmount = 0f;
        BuildNitroTopProfile.AddLobbyEntry(profile);
        Currency(header, "Coins", 860, 164, Sprite("Icon_Coin"));
        Currency(header, "Gems", 1041, 142, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/Diamond.png"));
        var settings = Button("Button_Settings", header, 1206, 14, 52, 54, "Blue");
        Icon("Icon_Settings", settings.transform, 8, 7, 36, 36, "Settings");
    }

    private static void Currency(RectTransform header, string suffix, float x, float width, Sprite icon)
    {
        var box = Rect("Currency_" + suffix, header, x, 16, width, 45);
        Skin("Image_Backplate", box, 12, 3, width - 12, 42, "Dark");
        if (!icon && suffix == "Gems")
        {
            foreach (var guid in AssetDatabase.FindAssets("Diamond t:Sprite", new[] { "Assets/UI" }))
            {
                icon = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid));
                if (icon) break;
            }
        }
        Image("Icon_" + suffix, box, 0, 0, 47, 45, icon).preserveAspect = true;
        Label("Text_Balance", box, 45, 4, width - 55, 35, "0", 23);
    }

    private static void BuildNavigation(RectTransform layout)
    {
        var left = Rect("Navigation_Left", layout, 20, 122, 102, 390);
        var right = Rect("Navigation_Right", layout, 1158, 122, 102, 260);
        NavButton(left, "Shop", "商店", 0, "Gold", Sprite("Icon_Shop"), null);
        NavButton(left, "Garage", "车库", 132, "Purple", Sprite("Icon_Garage"), "NewPaintDot");
        NavButton(left, "Ranking", "排行榜", 264, "Coral", Sprite("Icon_Ranking"), null);
        NavButton(right, "Daily", "每日奖励", 0, "Green", Sprite("Icon_Daily"), "RewardDot");
        BuildAchievementsNavButton(right);
    }

    internal static void BuildAchievementsNavButton(RectTransform right)
    {
        NavButton(right, "Achievements", "成就", 124, "Blue", Sprite("Icon_Achievements"), "RewardDot");
        var label = right.Find("Button_Achievements/Text_Label").GetComponent<Text>();
        label.rectTransform.anchoredPosition = new Vector2(-20, -96);
        label.rectTransform.sizeDelta = new Vector2(138, 24);
        label.fontSize = 16;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 16;
    }

    private static void NavButton(RectTransform parent, string id, string caption, float y, string skin, Sprite icon, string badge)
    {
        var button = Button("Button_" + id, parent, 2, y, 98, 94, skin);
        Image("Icon_" + id, button.transform, 17, 11, 64, 64, icon).preserveAspect = true;
        Label("Text_Label", button.transform, -7, 96, 112, 24, caption, 20).raycastTarget = true;
        if (badge == null) return;
        var marker = Image(badge, button.transform, 75, -9, 32, 32, Sprite("Badge_Level"), new Color32(255, 102, 87, 255));
        Label("Text_Alert", marker.transform, 1, 0, 30, 29, "!", 18);
        marker.gameObject.SetActive(false);
    }

    private static void BuildShowcase(RectTransform layout, LobbyShowcase view)
    {
        var stage = Rect("Showcase", layout, 0, 0, 1280, 720);
        Skin("Tab_Backplate", stage, 475, 132, 225, 59, "Dark");
        view.carsTab = Button("Button_Cars", stage, 484, 140, 102, 42, "Gold");
        view.pilotsTab = Button("Button_Pilots", stage, 591, 140, 100, 42, "Blue");
        Label("Text_Label", view.carsTab.transform, 4, 0, 94, 36, "赛车", 18);
        Label("Text_Label", view.pilotsTab.transform, 4, 0, 92, 36, "车手展示", 18);
        view.selectedTab = Sprite("Button_Gold");
        view.idleTab = Sprite("Button_Blue");

        Image("Image_Podium", stage, 371, 500, 430, 81, Sprite("Display_Podium"));
        view.artwork = Image("Image_ShowcaseArt", stage, 325, 258, 523, 278, Sprite("Car_BlazeF_Perspective_HD"));
        view.artwork.preserveAspect = true;
        view.artwork.rectTransform.pivot = new Vector2(.5f, 0f);
        view.artwork.rectTransform.anchoredPosition = new Vector2(586.5f, -532f);
        var live = Rect("LivePreview", stage, 320, 226, 533, 328);
        var raw = Rect("CameraView", live, 0, 0, 533, 328);
        raw.anchorMin = raw.anchorMax = raw.pivot = new Vector2(.5f, .5f);
        raw.anchoredPosition = Vector2.zero;
        var cameraImage = raw.gameObject.AddComponent<RawImage>();
        cameraImage.texture = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/UI/Elements/LobbyCar.renderTexture");
        var drag = new SerializedObject(raw.gameObject.AddComponent<LobbyVehicleDrag>());
        drag.FindProperty("manageCamera").boolValue = false;
        drag.ApplyModifiedPropertiesWithoutUndo();
        Label("Text_Paint", live, 5, 297, 523, 26, "MyCar", 16);
        live.gameObject.SetActive(false);
        view.livePreview = live.gameObject;

        view.previous = Button("Button_PreviousShowcase", stage, 264, 343, 62, 76, "Blue");
        view.next = Button("Button_NextShowcase", stage, 849, 343, 62, 76, "Blue");
        Icon("Icon_ArrowLeft", view.previous.transform, 14, 18, 34, 34, "ArrowLeft");
        Icon("Icon_ArrowRight", view.next.transform, 14, 18, 34, 34, "ArrowRight");
        view.itemTitle = Label("Text_ShowcaseName", stage, 371, 586, 430, 40, "BLAZE F", 31);
        Skin("Category_Backplate", stage, 459, 630, 108, 27, "Dark");
        view.itemCategory = Label("Text_ShowcaseCategory", stage, 461, 630, 104, 25, "方程式", 15);
        view.cars = new[]
        {
            Entry("BLAZE F", "方程式", "Car_BlazeF_Perspective_HD"), Entry("INDY STAR", "印地赛车", "Car_IndyStar_Perspective_HD"),
            Entry("THUNDER 48", "房车", "Car_Thunder48_Perspective_HD"), Entry("DUST RUNNER", "拉力", "Car_DustRunner"),
            Entry("NIGHT LMP", "耐力", "Car_NightLmp"), Entry("ROCK HOPPER", "越野", "Car_RockHopper"),
            new LobbyShowcase.Entry { title = "MYCAR", category = "当前车辆" }
        };
        view.pilots = new[]
        {
            Entry("MAX", "新秀", "Pilot_Max"), Entry("LUNA", "漂移车手", "Pilot_Luna"),
            Entry("ROCCO", "对抗型", "Pilot_Rocco"), Entry("KAI", "速度型", "Pilot_Kai")
        };
        view.pagination = new Image[view.cars.Length];
        for (int i = 0; i < view.pagination.Length; i++)
        {
            view.pagination[i] = Image("PageDot_" + (i + 1), stage, 581 + i * 18, 635, 12, 12, null,
                i == 0 ? new Color32(255, 218, 68, 255) : new Color32(124, 116, 160, 255));
        }
    }

    private static LobbyShowcase.Entry Entry(string title, string category, string sprite) =>
        new LobbyShowcase.Entry { title = title, category = category, art = Sprite(sprite) };

    private static void BuildRaceActions(RectTransform layout)
    {
        var actions = Rect("RaceActions", layout, 911, 500, 344, 195);
        var picker = Rect("ModePicker", actions, 0, 0, 344, 73);
        Skin("Image_Backplate", picker, 0, 0, 344, 73, "Dark");
        var prev = Button("Button_PreviousMode", picker, 11, 12, 46, 46, "Blue");
        var next = Button("Button_NextMode", picker, 287, 12, 46, 46, "Blue");
        Icon("Icon_ArrowLeft", prev.transform, 10, 8, 26, 26, "ArrowLeft");
        Icon("Icon_ArrowRight", next.transform, 10, 8, 26, 26, "ArrowRight");
        Label("Text_ModeName", picker, 59, 4, 226, 36, "短赛季", 28);
        Label("Text_ModeDescription", picker, 59, 38, 226, 22, "连续三场比赛", 14);
        var play = Button("Button_Play", actions, 0, 81, 344, 112, "Gold");
        Label("Text_Play", play.transform, 48, 7, 182, 89, "PLAY", 62);
        Icon("Icon_Play", play.transform, 234, 31, 51, 49, "Play");
    }

    internal static Sprite Sprite(string name, string folder = Art)
    {
        string path = folder + name + ".png";
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            throw new InvalidOperationException("Missing menu sprite " + path);
        bool sliced = name.StartsWith("Button_", StringComparison.Ordinal) ||
            name.StartsWith("Panel_", StringComparison.Ordinal) || name.StartsWith("Frame_", StringComparison.Ordinal);
        Vector4 border = sliced ? new Vector4(29, 31, 29, 28) : Vector4.zero;
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
            importer.mipmapEnabled || importer.spriteBorder != border || !importer.alphaIsTransparency)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static Image Image(string name, Transform parent, float x, float y, float w, float h,
        Sprite sprite, Color? color = null)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color ?? Color.white;
        image.raycastTarget = false;
        return image;
    }

    internal static Image Skin(string name, Transform parent, float x, float y, float w, float h, string type)
    {
        var image = Image(name, parent, x, y, w, h, Sprite("Button_" + type));
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    internal static void Icon(string name, Transform parent, float x, float y, float w, float h, string id) =>
        Image(name, parent, x, y, w, h, Sprite("Icon_" + id)).preserveAspect = true;

    internal static Button Button(string name, Transform parent, float x, float y, float w, float h, string skin)
    {
        var image = Skin(name, parent, x, y, w, h, skin);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color32(202, 185, 143, 255);
        button.colors = colors;
        return button;
    }

    internal static Text Label(string name, Transform parent, float x, float y, float w, float h, string text,
        int size, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var rect = Rect(name, parent, x, y, w, h);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font ? font : Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = align;
        label.text = text;
        label.color = Color.white;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = Mathf.Max(10, size - 5);
        label.resizeTextMaxSize = size;
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2f, -2f);
        return label;
    }
}
