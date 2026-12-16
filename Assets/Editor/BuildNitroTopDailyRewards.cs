using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopDailyRewards
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/DailyRewardsPage.prefab";
    private const string Art = "Assets/UI/DailyRewards/Textures/";
    private static readonly Color Ink = new Color32(18, 12, 43, 255);
    private static readonly Color Green = new Color32(138, 233, 96, 255);
    private static readonly Color Gold = new Color32(255, 228, 93, 255);

    [MenuItem("Tools/NitroTop/Install Daily Rewards")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI").transform;
        var lobby = canvas.GetComponentInChildren<LobbyShowcase>(true);
        var ranking = canvas.GetComponentInChildren<RankingPage>(true);
        if (!lobby || !ranking) throw new InvalidOperationException("Install the NitroTop lobby and ranking first.");
        BuildNitroTopRanking.EnsureLobbyEntry();
        BuildNitroTopRanking.BindEntry(ranking, BuildNitroTopRanking.FindLobbyEntry(lobby));
        var page = canvas.GetComponentInChildren<DailyRewardsPage>(true);
        if (!page)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) prefab = BakePrefab();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas);
            page = root.GetComponent<DailyRewardsPage>();
        }

        var legacy = canvas.Find("DailyRewardPopup");
        if (legacy) Object.DestroyImmediate(legacy.gameObject);
        page.transform.SetAsLastSibling();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save daily rewards.");
        Debug.Log("NITROTOP_DAILY_REWARDS_INSTALLED");
    }

    private static GameObject BakePrefab()
    {
        var root = new GameObject("DailyRewardsPage", typeof(RectTransform), typeof(DailyRewardsPage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var fill = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, Ink);
        Stretch(fill.rectTransform);
        fill.raycastTarget = true;
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        var background = Rect("Background_Circuit", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        background.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Background_DailyCircuit.jpg");
        background.raycastTarget = false;
        Image("Background_Tint", layout, 0, 0, 1280, 720, null, new Color32(13, 9, 32, 91));
        var accents = Rect("Decoration_TrackAccents", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        accents.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/MainMenu/Textures/Decoration_TrackAccents.png");
        accents.color = new Color(1, 1, 1, .8f);
        accents.raycastTarget = false;

        var fields = new SerializedObject(root.GetComponent<DailyRewardsPage>());
        Assign(fields, "layout", layout);
        Assign(fields, "lockedSkin", ArtSprite("Panel_DayLocked"));
        Assign(fields, "claimedSkin", ArtSprite("Panel_DayClaimed"));
        Assign(fields, "availableSkin", ArtSprite("Panel_DayAvailable"));
        BuildHeader(layout, fields);
        BuildCards(layout, fields);
        BuildStreak(layout, fields);
        BuildReceipt(layout, fields);
        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException("Could not save the daily rewards prefab.");
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 0, 0, 1280, 173);
        var back = Button("Button_Back", header, 20, 16, 63, 64, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 12, 32, 32, "ArrowLeft");
        Assign(fields, "back", back);
        Assign(fields, "coins", Currency(header, "Coins", 980, 148, Sprite("Icon_Coin"), "0"));
        Assign(fields, "energy", Currency(header, "Energy", 1142, 116, ArtSprite("Icon_Energy"), "0/10"));
        var title = Rect("DailyTitle", header, 445, 88, 390, 60);
        ArtIcon("Icon_Calendar", title, 16, 7, 47, 49, ArtSprite("Icon_Calendar"));
        Label("Text_Title", title, 70, 0, 310, 60, "每日登录", 43).color = Green;
        Label("Text_Subtitle", header, 335, 143, 610, 29, "每天登录领取奖励，第 7 天有大奖！", 17);
    }

    private static Text Currency(RectTransform header, string id, int x, int width, Sprite icon, string value)
    {
        var box = Rect("Currency_" + id, header, x, 23, width, 44);
        Panel("Image_Backplate", box, 13, 0, width - 13, 44, ArtSprite("Panel_Streak"));
        ArtIcon("Icon_" + id, box, 0, -2, 48, 48, icon);
        return Label("Text_Balance", box, 45, 1, width - 51, 37, value, 23);
    }

    private static void BuildCards(RectTransform layout, SerializedObject fields)
    {
        var days = fields.FindProperty("dayCards");
        days.arraySize = 7;
        var grid = Rect("RewardCards", layout, 70, 180, 658, 432);
        string[] amounts = { "5,000", "2", "10,000", "1", "25,000", "5" };
        string[] units = { "金币", "能量", "金币", "氮气道具", "金币", "能量" };
        var coin = Sprite("Icon_Coin");
        var energy = ArtSprite("Icon_Energy");
        var nitro = ArtSprite("Icon_Nitro");
        var locked = ArtSprite("Panel_DayLocked");
        var ready = ArtSprite("Panel_DayAvailable");
        for (int i = 0; i < 6; i++)
        {
            int day = i + 1;
            var properties = days.GetArrayElementAtIndex(i);
            var card = Image($"Card_Day{day:00}", grid, i % 3 * 226, i / 3 * 224, 208, 208, day == 1 ? ready : locked);
            AssignChild(properties, "background", card);
            Label("Text_Day", card.transform, 6, 11, 196, 38, $"第 {day} 天", 24);
            var art = Rect("RewardArt", card.transform, 0, 49, 208, 139);
            var dim = art.gameObject.AddComponent<CanvasGroup>();
            dim.alpha = day == 1 ? 1f : .72f;
            AssignChild(properties, "rewardArt", dim);
            var icon = i == 3 ? nitro : i == 1 || i == 5 ? energy : coin;
            bool pair = i != 1 && i != 3;
            ArtIcon("Icon_Reward", art, pair ? 50 : 69, 10, 68, 68, icon);
            if (pair) ArtIcon("Icon_RewardStack", art, 91, 1, 70, 70, icon);
            AssignChild(properties, "amount", Label("Text_Amount", art, 0, 82, 208, 31, amounts[i], 24));
            AssignChild(properties, "unit", Label("Text_Unit", art, 0, 111, 208, 21, units[i], 15));
            FinishCard(card.transform, properties, day, false);
        }

        var grand = days.GetArrayElementAtIndex(6);
        var prize = Image("Card_Day07_GrandPrize", layout, 758, 180, 452, 432, ArtSprite("Card_GrandPrize"));
        AssignChild(grand, "background", prize);
        var selection = Panel("Image_TodayOutline", prize.transform, 0, 0, 452, 432, ArtSprite("Panel_GrandOutline"));
        selection.enabled = false;
        AssignChild(grand, "selection", selection);
        Label("Text_Day", prize.transform, 56, 15, 340, 56, "第 7 天", 43);
        Label("Text_GrandPrize", prize.transform, 65, 72, 322, 30, "大奖", 18);
        var prizes = Rect("RewardArt", prize.transform, 0, 104, 452, 282);
        AssignChild(grand, "rewardArt", prizes.gameObject.AddComponent<CanvasGroup>());
        ArtIcon("Icon_CoinsSmall", prizes, 96, 64, 104, 104, coin);
        ArtIcon("Icon_CoinsLarge", prizes, 155, 12, 134, 134, coin);
        ArtIcon("Icon_Energy", prizes, 250, 56, 108, 108, energy);
        AssignChild(grand, "amount", Label("Text_Coins", prizes, 18, 189, 416, 49, "100,000 金币", 38));
        var bonus = Label("Text_Energy", prizes, 18, 232, 416, 42, "+10 能量", 27);
        bonus.color = new Color32(218, 255, 196, 255);
        AssignChild(grand, "bonus", bonus);
        FinishCard(prize.transform, grand, 7, true);
    }

    private static void FinishCard(Transform parent, SerializedProperty properties, int day, bool grand)
    {
        var lockIcon = ArtIcon("Icon_Locked", parent, grand ? 392 : 168, 13, grand ? 42 : 27,
            grand ? 42 : 27, ArtSprite("Icon_Lock"));
        lockIcon.enabled = day != 1;
        AssignChild(properties, "lockIcon", lockIcon);
        var check = ArtIcon("Icon_Claimed", parent, grand ? 185 : 68, grand ? 160 : 65,
            grand ? 82 : 72, grand ? 82 : 72, ArtSprite("Icon_Claimed"));
        check.enabled = false;
        AssignChild(properties, "checkIcon", check);
        var claim = Button("Button_Claim", parent, grand ? 110 : 17, grand ? 377 : 181, grand ? 232 : 174,
            grand ? 46 : 42, "Gold");
        Label("Text_Label", claim.transform, 4, 1, grand ? 224 : 166, 38, "领取", 23);
        claim.gameObject.SetActive(day == 1);
        AssignChild(properties, "claim", claim);
    }

    private static void BuildStreak(RectTransform layout, SerializedObject fields)
    {
        var bar = Panel("StreakPanel", layout, 230, 638, 820, 64, ArtSprite("Panel_Streak"));
        Assign(fields, "streak", Label("Text_Streak", bar.transform, 11, 5, 128, 50, "连续 · 0 天", 17));
        var segments = Rect("Progress_Segments", bar.transform, 143, 20, 430, 18);
        var properties = fields.FindProperty("streakSegments");
        properties.arraySize = 7;
        for (int i = 0; i < 7; i++)
        {
            var segment = Image($"Segment_Day{i + 1:00}", segments, i * 63, 1, 55, 14, null,
                i == 0 ? Gold : new Color32(49, 40, 99, 255));
            properties.GetArrayElementAtIndex(i).objectReferenceValue = segment;
        }
        Label("Text_ResetRule", bar.transform, 579, 7, 218, 22, "漏签一天，回到第 1 天", 14, TextAnchor.MiddleRight);
        var countdown = Label("Text_Countdown", bar.transform, 579, 25, 218, 24,
            "本次奖励剩余 00:00:00", 15, TextAnchor.MiddleRight);
        countdown.color = Gold;
        Assign(fields, "nextReward", countdown);
    }

    private static void BuildReceipt(RectTransform layout, SerializedObject fields)
    {
        var overlay = Image("RewardReceipt", layout, 0, 0, 1280, 720, null, new Color32(12, 8, 26, 204));
        overlay.raycastTarget = true;
        var dismiss = overlay.gameObject.AddComponent<Button>();
        dismiss.targetGraphic = overlay;
        dismiss.transition = Selectable.Transition.None;
        Assign(fields, "dismissReceipt", dismiss);
        var panel = Panel("Panel_Receipt", overlay.transform, 419, 246, 442, 228, ArtSprite("Panel_Streak"));
        var content = Rect("RewardItems", panel.transform, 14, 15, 414, 192);
        var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.childAlignment = TextAnchor.MiddleCenter;
        row.spacing = 4f;
        row.childControlHeight = row.childControlWidth = false;
        row.childForceExpandHeight = row.childForceExpandWidth = false;
        ReceiptItem(content, fields.FindProperty("coinReceipt"), "Coins", Sprite("Icon_Coin"));
        ReceiptItem(content, fields.FindProperty("energyReceipt"), "Energy", ArtSprite("Icon_Energy"));
        ReceiptItem(content, fields.FindProperty("nitroReceipt"), "Nitro", ArtSprite("Icon_Nitro"));
        overlay.gameObject.SetActive(false);
    }

    private static void ReceiptItem(Transform parent, SerializedProperty properties, string id, Sprite icon)
    {
        var item = Rect("Reward_" + id, parent, 0, 0, 132, 160);
        ArtIcon("Icon_" + id, item, 13, 7, 106, 106, icon);
        AssignChild(properties, "root", item.gameObject);
        AssignChild(properties, "amount", Label("Text_Amount", item, 0, 111, 132, 42, "+", 29));
    }

    private static Sprite ArtSprite(string id) => Sprite(id, Art);

    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    private static Image ArtIcon(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.preserveAspect = true;
        return image;
    }

    private static void Assign(SerializedObject fields, string key, Object value) =>
        fields.FindProperty(key).objectReferenceValue = value;

    private static void AssignChild(SerializedProperty fields, string key, Object value) =>
        fields.FindPropertyRelative(key).objectReferenceValue = value;
}
