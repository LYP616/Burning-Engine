using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopProfile
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string LobbyPath = "Assets/UI/Prefabs/MainMenuLobby.prefab";
    private const string PrefabPath = "Assets/UI/Prefabs/PlayerProfilePage.prefab";
    private const string Art = "Assets/UI/Profile/Textures/";
    private const string AchievementArt = "Assets/UI/Achievements/Textures/";
    private static readonly Color Ink = new Color32(18, 12, 43, 255);
    private static readonly Color Gold = new Color32(255, 228, 94, 255);
    private static readonly Color Soft = new Color32(221, 227, 255, 255);
    private static readonly Color32[] PartColors =
    {
        new Color32(255,122,92,255), new Color32(255,228,94,255), new Color32(143,240,255,255),
        new Color32(134,230,94,255), new Color32(255,159,134,255), new Color32(184,144,255,255)
    };
    private static readonly string[] Ids = { "Engine", "Fuel", "Turbo", "Tires", "Brakes", "FrontWing" };
    private static readonly string[] Titles = { "引擎", "燃油", "涡轮增压器", "轮胎", "刹车", "前翼" };
    private static readonly string[] CrewIds = { "Chen", "Nina", "Dex", "Rosa", "Omar", "Yuki" };
    private static readonly string[] Crew = { "陈", "妮娜", "德克斯", "罗莎", "奥马尔", "由纪" };
    private static readonly string[] Roles = { "引擎主管", "燃油工程师", "涡轮技师", "轮胎技师", "制动技师", "空气动力工程师" };
    private static readonly string[] Details = {
        "引擎负责为直道加速提供动力。", "燃油状况会影响车辆的速度与操控。", "在出弯后使用氮气加速。",
        "轮胎状态影响弯道抓地力。", "入弯前减速有助于控制车身。", "前翼用于引导气流并提供下压力。"
    };
    private static readonly string[] Advice = {
        "等车身摆正，再在直道上全油门。", "平稳驾驶，留意燃油状态。", "出弯再开氮气，别在弯心猛加速。",
        "路肩会影响抓地，注意轮胎状态。", "先制动，再转向。", "入弯时留一点余量，出弯再加速。"
    };
    private static readonly Vector2[] Pins = {
        new Vector2(681,385), new Vector2(606,481), new Vector2(807,482),
        new Vector2(417,527), new Vector2(768,544), new Vector2(551,577)
    };

    [MenuItem("Tools/NitroTop/Install Player Profile")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        var lobby = canvas.GetComponentInChildren<LobbyShowcase>(true);
        var contents = PrefabUtility.LoadPrefabContents(LobbyPath);
        try
        {
            var profileHeader = (RectTransform)contents.transform.Find("Layout/Header/Player_Profile");
            if (!profileHeader.Find("Button_Profile"))
            {
                AddLobbyEntry(profileHeader);
                if (!PrefabUtility.SaveAsPrefabAsset(contents, LobbyPath)) throw new InvalidOperationException(LobbyPath);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }

        var page = canvas.GetComponentInChildren<PlayerProfilePage>(true);
        if (!page)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) prefab = Bake();
            page = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform)).GetComponent<PlayerProfilePage>();
        }
        BindEntry(page, lobby.transform.Find("Layout/Header/Player_Profile/Button_Profile").GetComponent<Button>());
        page.transform.SetAsLastSibling();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(ScenePath);
        Debug.Log("NITROTOP_PROFILE_INSTALLED");
    }

    internal static void AddLobbyEntry(RectTransform parent)
    {
        var view = Image("Button_Profile", parent, 0, 0, 304, 68, null, Color.clear);
        view.raycastTarget = true;
        var button = view.gameObject.AddComponent<Button>();
        button.targetGraphic = view;
        button.transition = Selectable.Transition.None;
        var caption = Label("Text_Profile", view.transform, 232, 31, 72, 26, "资料 ›", 14, TextAnchor.MiddleLeft);
        caption.resizeTextMinSize = 10;
        caption.color = Soft;
    }

    internal static void BindEntry(PlayerProfilePage page, Button entry)
    {
        var fields = new SerializedObject(page);
        Set(fields, "entry", entry);
        fields.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(page);
    }

    private static GameObject Bake()
    {
        var root = new GameObject("PlayerProfilePage", typeof(RectTransform), typeof(PlayerProfilePage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var fill = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, Ink);
        Stretch(fill.rectTransform);
        fill.raycastTarget = true;
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        var garage = Rect("Background_Garage", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        garage.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Background_ProfileGarage.jpg");
        garage.raycastTarget = false;
        Label("Text_GarageSign", layout, 476, 128, 270, 61, "APEX RACING", 37);
        Label("Text_GarageSignTag", layout, 745, 138, 59, 40, "PIT\nBOX", 16).color = Gold;
        var fields = new SerializedObject(root.GetComponent<PlayerProfilePage>());
        Set(fields, "layout", layout);
        Set(fields, "selectedRow", Sprite("Panel_Ready", AchievementArt));
        Set(fields, "idleRow", Sprite("Panel_Pending", AchievementArt));
        var parts = fields.FindProperty("parts"); parts.arraySize = Titles.Length;
        BuildHeader(layout, fields);
        BuildPlayer(layout, fields, parts);
        BuildShowcase(layout, fields, parts);
        BuildDetails(layout, fields);
        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException(PrefabPath);
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 20, 16, 1240, 67);
        var back = Button("Button_Back", header, 0, 6, 62, 61, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 11, 32, 32, "ArrowLeft");
        Set(fields, "back", back);
        Label("Text_Title", header, 75, 3, 339, 56, "个人资料", 43, TextAnchor.MiddleLeft);
        var wallet = Skin("Wallet", header, 889, 13, 146, 43, "Dark");
        DrawIcon("Icon_Coin", wallet.transform, -9, -1, 47, 44, Sprite("Icon_Coin"));
        Set(fields, "wallet", Label("Text_Balance", wallet.transform, 36, 0, 101, 38, "0", 23));
        var team = Skin("TeamBanner", header, 1046, 1, 194, 69, "Coral");
        Set(fields, "teamEntry", BuildNitroTopTeam.MakeProfileEntry(team));
        Skin("Flag_Backplate", team.transform, 11, 9, 50, 47, "Dark");
        DrawIcon("Icon_Flag", team.transform, 22, 16, 31, 31, Sprite("Icon_TeamFlag", Art));
        Label("Text_TeamName", team.transform, 66, 7, 121, 30, "APEX RACING", 18);
        Label("Text_TeamState", team.transform, 66, 34, 121, 22, "团队 · 好友 · 聊天 ›", 12);
    }

    private static void BuildPlayer(RectTransform layout, SerializedObject fields, SerializedProperty parts)
    {
        var left = Rect("PlayerSidebar", layout, 20, 94, 270, 598);
        var identity = Skin("IdentityCard", left, 0, 0, 270, 94, "Purple");
        DrawIcon("LevelBadge", identity.transform, 12, 11, 71, 71, Sprite("Marker_Circle", Art));
        DrawIcon("LevelBadge_Fill", identity.transform, 12, 11, 71, 71, Sprite("Marker_Fill", Art)).color = Gold;
        Set(fields, "level", Label("Text_Level", identity.transform, 16, 16, 62, 59, "1", 33));
        Set(fields, "playerName", Label("Text_PlayerName", identity.transform, 91, 16, 166, 35, "玩家", 24, TextAnchor.MiddleLeft));
        Label("Text_RecordType", identity.transform, 91, 49, 166, 24, "本地车手档案", 14, TextAnchor.MiddleLeft);

        string[] ids = { "Finishes", "Wins", "Podiums", "PoleWins", "BestFinish", "BestLap" };
        string[] names = { "累计完赛", "胜场", "登台次数", "杆位获胜", "最佳完赛名次", "最佳圈速" };
        var values = fields.FindProperty("stats"); values.arraySize = names.Length;
        var stats = Rect("CareerStats", left, 0, 104, 270, 201);
        for (int i = 0; i < names.Length; i++)
        {
            var card = Panel("Stat_" + ids[i], stats, i % 2 * 140, i / 2 * 69, 130, 65, Sprite("Panel_Pending", AchievementArt));
            Label("Text_Label", card.transform, 11, 7, 111, 19, names[i], 13, TextAnchor.MiddleLeft).color = Soft;
            var number = Label("Text_Value", card.transform, 11, 22, 111, 30, i < 4 ? "0" : "—", 24, TextAnchor.MiddleLeft);
            number.color = i == 1 ? Gold : i == 4 ? PartColors[0] : i == 5 ? PartColors[2] : Color.white;
            values.GetArrayElementAtIndex(i).objectReferenceValue = number;
        }

        var list = Panel("PartList", left, 0, 314, 270, 280, Sprite("Panel_Streak", "Assets/UI/DailyRewards/Textures/"));
        Label("Text_Hint", list.transform, 14, 5, 242, 27, "点击赛车上的部件", 14, TextAnchor.MiddleLeft).color = Soft;
        for (int i = 0; i < parts.arraySize; i++)
        {
            var part = parts.GetArrayElementAtIndex(i);
            part.FindPropertyRelative("title").stringValue = Titles[i];
            part.FindPropertyRelative("detail").stringValue = Details[i];
            part.FindPropertyRelative("mechanic").stringValue = Crew[i];
            part.FindPropertyRelative("role").stringValue = Roles[i];
            part.FindPropertyRelative("advice").stringValue = Advice[i];
            part.FindPropertyRelative("color").colorValue = PartColors[i];
            Slot(part, "portrait", Sprite("Crew_" + CrewIds[i], Art));
            var plate = Panel("Button_" + Ids[i], list.transform, 14, 33 + i * 39, 240, 34,
                Sprite(i == 0 ? "Panel_Ready" : "Panel_Pending", AchievementArt));
            var row = Clickable(plate);
            Slot(part, "row", row);
            NumberMarker(row.transform, 8, 3, 26, i, PartColors[i]);
            Label("Text_PartName", row.transform, 42, 0, 132, 29, Titles[i], 15, TextAnchor.MiddleLeft);
            Label("Text_CrewName", row.transform, 162, 0, 68, 29, Crew[i], 13, TextAnchor.MiddleRight).color = Soft;
        }
    }

    private static void BuildShowcase(RectTransform layout, SerializedObject fields, SerializedProperty parts)
    {
        var stage = Rect("VehicleShowcase", layout, 0, 0, 1280, 720);
        DrawIcon("Image_BlazeF", stage, 325, 361, 580, 246, Sprite("Car_BlazeF"));
        for (int i = 0; i < parts.arraySize; i++)
        {
            var data = parts.GetArrayElementAtIndex(i);
            var marker = NumberMarker(stage, Pins[i].x - 16, Pins[i].y - 16, 32, i, PartColors[i]);
            marker.name = "Button_Pin_" + Ids[i];
            Slot(data, "pin", Clickable(marker));
            var chip = Skin("PartLabel", marker.transform, 37, 0, 115, 34, "Gold");
            Label("Text_PartName", chip.transform, 4, 1, 107, 27, Titles[i], 16);
            chip.gameObject.SetActive(i == 0);
            Slot(data, "pinLabel", chip.gameObject);
        }
        var controls = Rect("Actions", stage, 458, 652, 300, 59);
        Set(fields, "garage", Action("Button_Garage", controls, 0, 0, 140, 55, "Purple", "换车"));
        Set(fields, "shop", Action("Button_Shop", controls, 150, 0, 146, 55, "Green", "前往商店"));
    }

    private static void BuildDetails(RectTransform layout, SerializedObject fields)
    {
        var side = Rect("DetailsSidebar", layout, 958, 94, 300, 505);
        var part = Panel("PartDetail", side, 0, 0, 300, 206, Sprite("Panel_Pending", AchievementArt));
        var emblem = DrawIcon("Image_NumberPlate", part.transform, 15, 13, 43, 43, Sprite("Marker_Circle", Art));
        Set(fields, "detailMarker", DrawIcon("Image_Color", emblem.transform, 0, 0, 43, 43, Sprite("Marker_Fill", Art)));
        Set(fields, "detailNumber", Label("Text_Number", emblem.transform, 2, -1, 39, 41, "1", 20));
        Label("Text_Section", part.transform, 64, 11, 194, 18, "赛车部件", 13, TextAnchor.MiddleLeft).color = Soft;
        Set(fields, "detailTitle", Label("Text_Title", part.transform, 64, 25, 214, 35, Titles[0], 27, TextAnchor.MiddleLeft));
        var levels = Rect("LevelSlots", part.transform, 15, 65, 270, 19);
        for (int i = 0; i < 5; i++)
            Image("Slot_" + (i + 1), levels, i * 55, 1, 50, 16, Sprite("Bar_Track", AchievementArt));
        Label("Text_LevelStatus", part.transform, 15, 86, 267, 20, "部件等级暂未开放", 13, TextAnchor.MiddleLeft).color = Gold;
        Set(fields, "detailDescription", Label("Text_Description", part.transform, 15, 108, 267, 25, Details[0], 15, TextAnchor.MiddleLeft));
        Set(fields, "partShop", Action("Button_PartShop", part.transform, 15, 140, 270, 52, "Gold", "查看改装配件"));

        var crew = Skin("CrewDetail", side, 0, 216, 300, 288, "Blue");
        Label("Text_Section", crew.transform, 15, 13, 270, 21, "部件技师", 15, TextAnchor.MiddleLeft);
        Set(fields, "crewPortrait", DrawIcon("Image_Portrait", crew.transform, 18, 42, 96, 113, Sprite("Crew_Chen", Art)));
        Set(fields, "crewName", Label("Text_Name", crew.transform, 121, 59, 162, 37, Crew[0], 26, TextAnchor.MiddleLeft));
        Set(fields, "crewRole", Label("Text_Role", crew.transform, 121, 97, 162, 27, Roles[0], 16, TextAnchor.MiddleLeft));
        Label("Text_CrewMode", crew.transform, 121, 125, 162, 20, "技师展示", 14, TextAnchor.MiddleLeft).color = Gold;
        var bubble = Skin("AdviceBubble", crew.transform, 15, 159, 270, 59, "Dark");
        Set(fields, "crewAdvice", Label("Text_Advice", bubble.transform, 11, 3, 248, 47, Advice[0], 15, TextAnchor.MiddleLeft));
        Skin("TrainingDisabled", crew.transform, 15, 224, 270, 48, "Dark");
        Label("Text_TrainingStatus", crew.transform, 23, 224, 254, 41, "技师训练暂未开放", 16).color = Soft;
    }

    private static Image NumberMarker(Transform parent, float x, float y, int size, int index, Color tint)
    {
        var frame = DrawIcon("NumberMarker", parent, x, y, size, size, Sprite("Marker_Circle", Art));
        DrawIcon("Image_Color", frame.transform, 0, 0, size, size, Sprite("Marker_Fill", Art)).color = tint;
        var label = Label("Text_Number", frame.transform, 1, -1, size - 2, size - 1, (index + 1).ToString(), Mathf.Min(19, size - 10));
        label.color = Ink;
        Object.DestroyImmediate(label.GetComponent<Outline>());
        return frame;
    }

    private static Image DrawIcon(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.preserveAspect = true;
        return image;
    }

    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    private static Button Clickable(Image image)
    {
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        return button;
    }

    private static Button Action(string name, Transform parent, int x, int y, int w, int h, string skin, string caption)
    {
        var button = Button(name, parent, x, y, w, h, skin);
        Label("Text_Label", button.transform, 4, 1, w - 8, h - 9, caption, 19);
        return button;
    }

    private static void Set(SerializedObject obj, string key, Object item) => obj.FindProperty(key).objectReferenceValue = item;
    private static void Slot(SerializedProperty prop, string key, Object item) => prop.FindPropertyRelative(key).objectReferenceValue = item;
}
