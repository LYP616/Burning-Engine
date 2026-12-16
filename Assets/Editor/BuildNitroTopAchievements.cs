using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;
using Category = AchievementsPage.Category;
using Route = AchievementsPage.Destination;
using Stat = AchievementProgress.Stat;

public static class BuildNitroTopAchievements
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/AchievementsPage.prefab";
    private const string LobbyPath = "Assets/UI/Prefabs/MainMenuLobby.prefab";
    private const string Art = "Assets/UI/Achievements/Textures/";
    private const string DailyArt = "Assets/UI/DailyRewards/Textures/";
    private static readonly Color Ink = new Color32(18, 12, 43, 255);
    private static readonly Color Gold = new Color32(255, 228, 94, 255);
    private static readonly Color SoftWhite = new Color32(223, 227, 255, 255);
    private static readonly string[] CategoryLabels = { "全部", "竞速", "赛车", "车队", "世界" };
    private static readonly Color[] CategoryColors =
    {
        Color.white, new Color32(255,159,134,255), new Color32(143,240,255,255),
        new Color32(134,230,94,255), Gold
    };

    private readonly struct Spec
    {
        public readonly string Id, Title, Detail;
        public readonly Category Category;
        public readonly Stat Stat;
        public readonly int Target, Coins;
        public Spec(string id, string title, string detail, Category category, int target, int coins, Stat stat = Stat.Unavailable)
        { Id = id; Title = title; Detail = detail; Category = category; Target = target; Coins = coins; Stat = stat; }
    }

    private static readonly Spec[] Specs =
    {
        new Spec("FirstWin", "首场胜利", "赢得 1 场比赛", Category.Racing, 1, 2000, Stat.Wins),
        new Spec("SpeedDemon", "速度恶魔", "赢得 25 场比赛", Category.Racing, 25, 10000, Stat.Wins),
        new Spec("Champion", "赛道冠军", "赢得 100 场比赛", Category.Racing, 100, 50000, Stat.Wins),
        new Spec("PoleMaster", "杆位大师", "从第一位发车并获胜 10 次", Category.Racing, 10, 10000, Stat.PoleWins),
        new Spec("CleanLap", "干净一圈", "无碰撞完成 1 圈", Category.Racing, 1, 3000),
        new Spec("DriftKing", "漂移之王", "累计漂移 5 公里", Category.Racing, 5000, 15000),
        new Spec("NitroRush", "氮气狂飙", "成功使用氮气 200 次", Category.Racing, 200, 8000, Stat.NitroUses),
        new Spec("Comeback", "绝地反击", "从最后一位发车并获胜", Category.Racing, 1, 20000, Stat.Comebacks),
        new Spec("GarageStarter", "新手车库", "拥有 3 辆赛车", Category.Cars, 3, 10000),
        new Spec("FullGarage", "车库收藏家", "拥有全部 6 辆赛车", Category.Cars, 6, 100000),
        new Spec("MaxEngine", "引擎满级", "将引擎升至 5 级", Category.Cars, 5, 25000),
        new Spec("Tuner", "改装达人", "购买 20 件改装配件", Category.Cars, 20, 15000, Stat.UpgradePurchases),
        new Spec("PitStopPro", "进站高手", "3 秒内完成一次停车维修", Category.Cars, 1, 5000, Stat.FastPitStops),
        new Spec("TeamPlayer", "车队成员", "加入一支车队", Category.Team, 1, 2000),
        new Spec("TeamSpirit", "团队精神", "赢得 20 场车队比赛", Category.Team, 20, 20000),
        new Spec("BestFriends", "最佳好友", "添加 10 位好友", Category.Team, 10, 5000),
        new Spec("CrewBoss", "技师主管", "训练技师 15 次", Category.Team, 15, 15000),
        new Spec("WorldTour", "世界巡回赛", "在全部 6 条赛道参赛", Category.World, 6, 20000),
        new Spec("Millionaire", "百万富翁", "累计获得 1,000,000 金币", Category.World, 1000000, 50000, Stat.CoinsEarned),
        new Spec("RankedHero", "排位英雄", "达到黄金联赛 2,000 分", Category.World, 2000, 30000)
    };

    [MenuItem("Tools/NitroTop/Install Achievements")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        EnsureLobbyButton();
        var lobby = canvas.GetComponentInChildren<LobbyShowcase>(true);
        var entry = lobby.transform.Find("Layout/Navigation_Right/Button_Achievements").GetComponent<Button>();
        var page = canvas.GetComponentInChildren<AchievementsPage>(true);
        if (!page)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? Bake();
            page = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform)).GetComponent<AchievementsPage>();
        }
        BindEntry(page, entry);
        page.transform.SetAsLastSibling();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the achievements entry.");
        Debug.Log("NITROTOP_ACHIEVEMENTS_INSTALLED");
    }

    internal static void BindEntry(AchievementsPage page, Button entry)
    {
        var fields = new SerializedObject(page);
        Set(fields, "entry", entry);
        fields.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(page);
    }

    private static void EnsureLobbyButton()
    {
        var root = PrefabUtility.LoadPrefabContents(LobbyPath);
        try
        {
            var right = (RectTransform)root.transform.Find("Layout/Navigation_Right");
            if (right.Find("Button_Achievements")) return;
            BuildAchievementsNavButton(right);
            if (!PrefabUtility.SaveAsPrefabAsset(root, LobbyPath))
                throw new InvalidOperationException("Could not save the lobby button.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static GameObject Bake()
    {
        var root = new GameObject("AchievementsPage", typeof(RectTransform), typeof(AchievementsPage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var background = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, Ink);
        Stretch(background.rectTransform);
        background.raycastTarget = true;
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        Raw("Background_Circuit", layout, DailyArt + "Background_DailyCircuit.jpg", Color.white);
        Image("Background_Tint", layout, 0, 0, 1280, 720, null, new Color32(13, 9, 32, 91));
        Raw("Decoration_TrackAccents", layout, "Assets/UI/MainMenu/Textures/Decoration_TrackAccents.png", new Color(1, 1, 1, .8f));
        var fields = new SerializedObject(root.GetComponent<AchievementsPage>());
        Set(fields, "layout", layout);
        Set(fields, "pendingPlate", Asset("Panel_Pending"));
        Set(fields, "readyPlate", Asset("Panel_Ready"));
        Set(fields, "claimedPlate", Asset("Panel_Claimed"));
        Set(fields, "goldMedal", Asset("Icon_MedalGold"));
        Set(fields, "mutedMedal", Asset("Icon_MedalLocked"));
        Set(fields, "blueFill", Asset("Fill_Blue"));
        Set(fields, "greenFill", Asset("Fill_Green"));
        Set(fields, "blueButton", Sprite("Button_Blue"));
        Set(fields, "goldButton", Sprite("Button_Gold"));
        Set(fields, "darkButton", Sprite("Button_Dark"));
        BuildHeader(layout, fields);
        BuildCards(layout, fields);
        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException("Could not save the achievements prefab.");
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 0, 0, 1280, 152);
        var back = Button("Button_Back", header, 20, 15, 62, 62, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 12, 32, 32, "ArrowLeft");
        Set(fields, "back", back);
        Set(fields, "wallet", Currency(header, "Coins", 982, 153, Sprite("Icon_Coin"), "0"));
        Set(fields, "energy", Currency(header, "Energy", 1143, 116, Sprite("Icon_Energy", DailyArt), "0/10"));
        DrawIcon("Icon_Medal", header, 24, 85, 49, 51, Asset("Icon_MedalGold"));
        var title = Label("Text_Title", header, 81, 85, 275, 56, "成就", 32, TextAnchor.MiddleLeft);
        title.color = Gold;
        title.resizeTextMinSize = 25;
        var filters = Panel("CategoryTabs", header, 368, 86, 413, 55, Sprite("Panel_Streak", DailyArt));
        var tabs = fields.FindProperty("filters");
        tabs.arraySize = CategoryLabels.Length;
        int[] widths = { 57, 85, 75, 75, 88 };
        int x = 8;
        for (int i = 0; i < tabs.arraySize; i++)
        {
            var button = Button("Button_" + (Category)i, filters.transform, x, 8, widths[i], 39, i == 0 ? "Gold" : "Blue");
            Label("Text_Label", button.transform, 2, 0, widths[i] - 4, 34, CategoryLabels[i], 16);
            tabs.GetArrayElementAtIndex(i).objectReferenceValue = button;
            x += widths[i] + 4;
        }
        var overall = Rect("OverallProgress", header, 937, 98, 317, 30);
        Set(fields, "completion", Label("Text_Completed", overall, 0, 0, 107, 28, "0/20", 20, TextAnchor.MiddleRight));
        Set(fields, "completionFill", ProgressBar("Progress_Total", overall, 116, 5, 201, 18, Asset("Fill_Gold")));
    }

    private static void BuildCards(RectTransform layout, SerializedObject fields)
    {
        var grid = Rect("AchievementCards", layout, 22, 156, 1236, 531);
        var cards = fields.FindProperty("cards");
        cards.arraySize = Specs.Length;
        for (int i = 0; i < Specs.Length; i++)
        {
            var spec = Specs[i];
            var data = cards.GetArrayElementAtIndex(i);
            data.FindPropertyRelative("id").stringValue = spec.Id;
            data.FindPropertyRelative("category").enumValueIndex = (int)spec.Category;
            data.FindPropertyRelative("stat").enumValueIndex = (int)spec.Stat;
            data.FindPropertyRelative("destination").enumValueIndex = (int)(spec.Stat == Stat.UpgradePurchases ? Route.Shop : Route.Race);
            data.FindPropertyRelative("target").intValue = spec.Target;
            data.FindPropertyRelative("coins").intValue = spec.Coins;
            var panel = Panel($"Card_{i + 1:00}_{spec.Id}", grid, i % 4 * 311, i / 4 * 108, 301, 100, Asset("Panel_Pending"));
            var card = panel.transform;
            Slot(data, "root", panel.rectTransform);
            Slot(data, "plate", panel);
            Slot(data, "medal", DrawIcon("Icon_Medal", card, 14, 17, 48, 53, Asset("Icon_MedalLocked")));
            var badge = Image("CategoryBadge", card, 10, 66, 58, 17, Asset("Bar_Track"));
            var color = Image("Image_CategoryColor", badge.transform, 3, 2, 52, 13, Asset("Tag_White"), CategoryColors[(int)spec.Category]);
            var category = Label("Text_Category", color.transform, 0, -2, 52, 17, CategoryLabels[(int)spec.Category], 11);
            category.color = Ink;
            Object.DestroyImmediate(category.GetComponent<Outline>());
            var title = Label("Text_Name", card, 74, 16, 149, 24, spec.Title, 16, TextAnchor.MiddleLeft);
            title.resizeTextMinSize = 11;
            var detail = Label("Text_Description", card, 74, 38, 144, 22, spec.Detail, 12, TextAnchor.UpperLeft);
            detail.resizeTextMinSize = 9;
            detail.color = SoftWhite;
            Slot(data, "fill", ProgressBar("Progress_Objective", card, 74, 64, 88, 12, Asset("Fill_Blue")));
            Slot(data, "value", Label("Text_Progress", card, 165, 59, 48, 22,
                spec.Stat == Stat.Unavailable ? "—" : "0/" + spec.Target, 12));
            DrawIcon("Icon_RewardCoin", card, 224, 22, 17, 17, Sprite("Icon_Coin"));
            Slot(data, "reward", Label("Text_Reward", card, 241, 20, 47, 21, (spec.Coins / 1000) + "K", 14, TextAnchor.MiddleLeft));
            var action = Button("Button_Action", card, 216, 44, 73, 33, spec.Stat == Stat.Unavailable ? "Dark" : "Blue");
            action.transition = Selectable.Transition.None;
            action.interactable = spec.Stat != Stat.Unavailable;
            Slot(data, "action", action);
            Slot(data, "actionLabel", Label("Text_Label", action.transform, 2, 1, 69, 27,
                spec.Stat == Stat.Unavailable ? "未开放" : "前往", 13));
        }
    }

    private static Text Currency(Transform parent, string id, int x, int w, Sprite icon, string value)
    {
        var root = Rect("Currency_" + id, parent, x, 21, w, 45);
        Panel("Image_Backplate", root, 12, 0, w - 12, 45, Sprite("Panel_Streak", DailyArt));
        DrawIcon("Icon_" + id, root, 0, -1, 48, 48, icon);
        return Label("Text_Balance", root, 43, 0, w - 48, 39, value, 23);
    }

    private static Image ProgressBar(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
    {
        var track = Image(name, parent, x, y, w, h, Asset("Bar_Track"));
        var fill = Image("Image_Fill", track.transform, 2, 2, w - 4, h - 4, sprite);
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillAmount = 0;
        return fill;
    }

    private static void Raw(string name, Transform parent, string path, Color color)
    {
        var image = Rect(name, parent, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        image.color = color;
        image.raycastTarget = false;
    }

    private static Image DrawIcon(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.preserveAspect = true;
        return image;
    }

    private static Sprite Asset(string id) => Sprite(id, Art);
    private static Image Panel(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }
    private static void Set(SerializedObject obj, string key, Object item) => obj.FindProperty(key).objectReferenceValue = item;
    private static void Slot(SerializedProperty prop, string key, Object item) => prop.FindPropertyRelative(key).objectReferenceValue = item;
}
