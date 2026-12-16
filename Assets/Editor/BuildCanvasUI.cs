using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static partial class BuildCanvasUI
{
    private static readonly Color Ink = Color.white;
    private static readonly Color Muted = new Color(0.87f, 0.90f, 0.94f);
    // Reference image: RGB 70/70/70, alpha 125 (hex #4646467D).
    private static readonly Color Card = new Color32(70, 70, 70, 125);
    private static readonly Color Accent = new Color32(70, 70, 70, 125);
    private static readonly Dictionary<string, string> UiNames = new Dictionary<string, string>
    {
        { "玩家", "PlayerName" }, { "金币 0000", "CoinBalance" }, { "奖杯 000", "TrophyCount" },
        { "设置", "Settings" }, { "每日挑战", "DailyChallengeTitle" }, { "挑战内容占位", "DailyChallengeDescription" },
        { "单场比赛", "SingleRace" }, { "短赛季", "ShortSeries" },
        { "车辆预览 / 底盘展示", "VehiclePreviewTitle" }, { "底盘属性与差异", "ChassisComparisonTitle" },
        { "均衡底盘", "BalancedChassis" }, { "速度底盘", "SpeedChassis" }, { "操控底盘", "HandlingChassis" },
        { "车库", "Garage" }, { "开始比赛", "StartRace" }, { "进站", "EnterPit" },
        { "完成比赛", "FinishRace" }, { "复位", "Reset" }, { "暂停", "Pause" },
        { "选择配件 01", "SelectPart01" }, { "选择配件 02", "SelectPart02" },
        { "选项 01", "Option01" }, { "选项 02", "Option02" },
        { "下一场", "NextRace" }, { "查看赛季结果", "ViewSeriesResults" }, { "重新开始", "Replay" },
        { "本场排名", "RaceRank" }, { "积分 / 资金", "PointsAndCash" }, { "商店", "Shop" },
        { "最终排名", "FinalStandings" }, { "解锁进度", "UnlockProgress" },
        { "赛道预览", "TrackPreview" }, { "赛道名称 / 长度", "TrackNameAndLength" },
        { "路面与天气", "SurfaceAndWeather" }, { "默认换装", "DefaultSwap" },
        { "当前底盘", "CurrentChassis" }, { "名次变化", "RankChange" },
        { "性能变化", "PerformanceChange" }, { "选择状态", "SelectionState" },
        { "配件名称 / 图标", "PartNameAndIcon" }, { "升级资源占位", "UpgradePlaceholder" },
        { "价格 / 拥有状态", "PriceAndOwnership" },
        { "新底盘 / 配件", "NewChassisOrPart" }, { "进度条占位", "ProgressPlaceholder" },
        { "赛季完成情况", "SeriesCompletion" },
        { "玩家 Lv.01", "PlayerLevel" }, { "赤焰 01 号", "VehicleName" },
        { "速度 80  操控 75  耐久 70", "VehicleStats" },
        { "赛季通行证", "SeasonPass" }, { "全局聊天", "GlobalChat" },
        { "社交", "Social" }, { "邮件", "Mail" }, { "通知", "Notifications" },
        { "钻石 0000", "GemBalance" }, { "活动通行证", "EventPass" },
        { "活动横幅占位", "EventBannerPlaceholder" }, { "限时礼包", "LimitedBundle" },
        { "付费入口占位", "PaidEntryPlaceholder" }, { "免费奖励", "FreeReward" },
        { "奖励图标占位", "RewardIconPlaceholder" },
        { "上一辆", "PreviousVehicle" }, { "下一辆", "NextVehicle" },
        { "改装", "Tuning" },
        { "仓库", "Inventory" },
        { "圈数 01/03", "LapCount" }, { "进站窗口  -- m", "PitDistance" },
        { "WASD  驾驶", "DriveHint" }, { "S  刹车漂移", "HandbrakeHint" },
        { "长按 R  复位", "ResetHint" }, { "氮气", "NitroLabel" },
        { "03 / 08 名", "PositionAndField" }, { "第 01 / 03 圈", "LapProgress" },
        { "车手排名", "StandingsTitle" },
        { "1  闪电      +0.0s", "FirstDriver" },
        { "2  旋风      +1.2s", "SecondDriver" },
        { "3  玩家      +2.4s", "PlayerStanding" },
        { "4  疾影      +3.1s", "FourthDriver" },
        { "赛道概览", "TrackOverviewTitle" }, { "方向 北 ↑", "DirectionAssist" },
        { "建议 60 km/h", "SuggestedSpeed" },
        { "车辆状态", "VehicleConditionTitle" }, { "车身正常", "BodyCondition" },
        { "轮胎正常", "TireCondition" }, { "燃油 100%", "FuelValue" },
        { "氮气 Space", "NitroAndKey" }, { "本圈 00:00.00", "CurrentLapTime" },
        { "最佳 --:--.--", "BestLapTime" },
        { "WASD 驾驶", "DriveKeys" }, { "S 刹车漂移", "HandbrakeKey" },
        { "长按 R 复位", "ResetKey" }, { "局部地图", "LocalMapTitle" },
        { "配件 01 / 引擎", "EngineOffer" },
        { "配件 02 / 轮胎", "TireOffer" }, { "配件 03 / 操控", "HandlingOffer" },
        { "资金：0000", "AvailableCash" }, { "名次  01 / 08", "PositionValue" },
        { "圈数  01 / 03", "LapValue" }, { "氮气  [==========]", "BoostGaugeText" },
        { "可进站维修 / 按 P 键", "PitPromptText" },
        { "请在倒计时结束前选择    00:10", "PitCountdownText" },
        { "默认选项：选项 01", "DefaultPitOption" },
        { "比赛结算 / 商店", "ResultsAndShopTitle" },
        { "完赛名次  01 / 08", "FinishPosition" }, { "比赛用时  00:00:00", "RaceTime" },
        { "获得积分  +00", "PointsEarned" }, { "获得资金  +000", "CashEarned" },
        { "资金总额  0000", "CashTotal" }, { "赛季结果", "SeriesResultsTitle" },
        { "01  玩家 / 000 分", "FirstPlace" }, { "02  对手 / 000 分", "SecondPlace" },
        { "03  对手 / 000 分", "ThirdPlace" },
        { "进站 / 选择配件", "PitSelectionTitle" },
        { "两张换装卡、默认选项和选择倒计时", "PitSelectionSubtitle" },
        { "查看本场排名、赛季积分、资金变动和下一场比赛", "ResultsSubtitle" },
        { "查看总排名、解锁进度并重新开始", "SeriesResultsSubtitle" }
    };
    private static Font font;
    private static int fallbackNameIndex;

    [MenuItem("Tools/Build Race Flow UI")]
    public static void Build()
    {
        const string gamePath = "Assets/Scenes/GameScene.unity";
        const string menuPath = "Assets/Scenes/MenuScene.unity";
        font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        var game = EditorSceneManager.OpenScene(gamePath);
        BuildRaceCanvas();
        EditorSceneManager.SaveScene(game, gamePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(menuPath, true),
            new EditorBuildSettingsScene("Assets/Scenes/AlderIntegrated.unity", true)
        };
        Debug.Log("GameScene race UI saved.");
    }

    private static void BuildRaceCanvas()
    {
        fallbackNameIndex = 0;
        var old = GameObject.Find("CanvasUI");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("CanvasUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        var screens = new List<GameObject>();
        var buttons = new List<Button>();
        var destinations = new List<int>();
        screens.Add(RaceScreen(root.transform));
        screens.Add(PitScreen(root.transform));
        AddFlow(screens[0], "进站", 1, buttons, destinations);
        AddFlow(screens[1], "选择配件 01", 0, buttons, destinations);
        AddFlow(screens[1], "选择配件 02", 0, buttons, destinations);

        var switcher = root.AddComponent<CanvasScreenSwitcher>();
        var so = new SerializedObject(switcher);
        SetArray(so.FindProperty("screens"), screens);
        SetArray(so.FindProperty("flowButtons"), buttons);
        var destinationsProperty = so.FindProperty("destinations");
        destinationsProperty.arraySize = destinations.Count;
        for (int i = 0; i < destinations.Count; i++)
            destinationsProperty.GetArrayElementAtIndex(i).intValue = destinations[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < screens.Count; i++)
            screens[i].SetActive(i == 0);

        ConfigureRaceHud(root, screens[0]);

        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetAsLastSibling();
        }
    }

    private static void AddFlow(GameObject screen, string title, int destination,
        List<Button> buttons, List<int> destinations)
    {
        foreach (var button in screen.GetComponentsInChildren<Button>(true))
            if (button.name == "Button_" + EnglishName(title))
            {
                buttons.Add(button);
                destinations.Add(destination);
                return;
            }
        Debug.LogError("Missing flow button: " + title);
    }

    private static GameObject RaceScreen(Transform root)
    {
        var page = Container("RaceHud", root);

        var standings = HudGroup("RacePosition", page, new Vector2(0, 1),
            new Vector2(0, 1), new Vector2(40, -32), 150, 104);
        var position = Label("P3", standings, 0, 0, 150, 104, 92, Ink);
        position.fontStyle = FontStyle.Bold;

        var laps = HudGroup("LapCounter", page, new Vector2(0.5f, 1),
            new Vector2(0.5f, 1), new Vector2(0, -32), 230, 60);
        var lapText = Label("01/03 圈", laps, 0, 0, 230, 60, 44, Ink);
        lapText.alignment = TextAnchor.MiddleCenter;

        var pit = HudGroup("PitApproachBanner", page, new Vector2(1, 0.5f),
            new Vector2(1, 0.5f), new Vector2(-38, 0), 250, 70);
        pit.gameObject.AddComponent<CanvasGroup>();
        var pitButton = Button("进站", pit, 0, 0, 250, 70);
        pitButton.GetComponentInChildren<Text>().text = "按 E 进站";
        pitButton.GetComponentInChildren<Text>().fontSize = 32;

        var controls = HudGroup("RaceControls", page, new Vector2(1, 1),
            new Vector2(1, 1), new Vector2(-38, -32), 154, 44);
        var resetButton = Button("复位", controls, 0, 0, 72, 44);
        resetButton.GetComponentInChildren<Text>().text = "R";
        resetButton.GetComponentInChildren<Text>().fontSize = 22;
        var pauseButton = Button("Esc", controls, 88, 0, 66, 44);
        pauseButton.GetComponentInChildren<Text>().fontSize = 20;

        var nitroGroup = HudGroup("NitroCharge", page, new Vector2(0.5f, 0),
            new Vector2(0.5f, 0), new Vector2(0, 34), 430, 72);
        Panel("NitroBackground", nitroGroup, Card, 0, 0, 430, 72);
        Label("氮气", nitroGroup, 16, 3, 140, 30, 24, Ink);
        Panel("NitroTrack", nitroGroup, new Color32(25, 35, 45, 220), 16, 40, 398, 20);
        var nitro = Panel("NitroFill", nitroGroup, new Color32(54, 218, 241, 255), 18, 42, 394, 16);
        nitro.GetComponent<Image>().type = Image.Type.Filled;
        nitro.GetComponent<Image>().fillMethod = Image.FillMethod.Horizontal;

        var map = HudGroup("MiniMap", page, new Vector2(0, 0),
            new Vector2(0, 0), new Vector2(40, 34), 250, 170);
        Panel("MapBackground", map, Card, 0, 0, 250, 170);
        Panel("MapRoadTop", map, Muted, 32, 37, 175, 7);
        Panel("MapRoadRight", map, Muted, 202, 37, 7, 90);
        Panel("MapRoadBottom", map, Muted, 42, 120, 167, 7);
        Panel("MapRoadLeft", map, Muted, 35, 45, 7, 82);
        Panel("MapPlayer", map, new Color32(255, 215, 57, 255), 181, 113, 18, 18);

        return page.gameObject;
    }

    // Bake controls into MenuScene. The runtime only binds events and updates state.
    private static GameObject PitScreen(Transform root)
    {
        var page = Page("Pit Selection", root, "进站 / 选择配件", "两张换装卡、默认选项和选择倒计时");
        Label("请在倒计时结束前选择    00:10", page, 500, 240, 920, 65, 40, Accent);
        CardBlock(page, "选项 01", 150, 350, 770, 450, "配件名称 / 图标", "性能变化", "选择状态");
        CardBlock(page, "选项 02", 1000, 350, 770, 450, "配件名称 / 图标", "性能变化", "选择状态");
        Label("默认选项：选项 01", page, 640, 855, 640, 50, 29, Muted);
        Button("选择配件 01", page, 410, 890, 300, 68);
        Button("选择配件 02", page, 1210, 890, 300, 68);
        foreach (RectTransform child in page)
        {
            if (child.name == "Backdrop") child.sizeDelta = new Vector2(1152, 648);
            else
            {
                child.anchoredPosition *= .6f;
                child.localScale = new Vector3(.6f, .6f, 1);
            }
        }
        return page.gameObject;
    }

    private static RectTransform Page(string name, Transform root, string title, string subtitle)
    {
        var page = Container(name, root);
        Panel("Backdrop", page, new Color(0.30f, 0.38f, 0.48f, 0.96f), 0, 0, 1920, 1080);
        Label(title, page, 70, 125, 1700, 75, 58, Ink);
        Label(subtitle, page, 73, 200, 1700, 45, 28, Muted);
        return page;
    }

    private static RectTransform Container(string name, Transform parent)
    {
        var rect = new GameObject(EnglishName(name), typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform HudGroup(string name, Transform parent, Vector2 anchor,
        Vector2 pivot, Vector2 position, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static void ConfigureRaceHud(GameObject canvas, GameObject raceScreen)
    {
        var hud = raceScreen.AddComponent<RaceHudController>();
        var serialized = new SerializedObject(hud);
        var car = GameObject.Find("Player Car");
        if (car != null)
            serialized.FindProperty("car").objectReferenceValue = car.GetComponent<CarController>();
        var pit = raceScreen.transform.Find("PitApproachBanner");
        serialized.FindProperty("pitBanner").objectReferenceValue = pit.GetComponent<CanvasGroup>();
        serialized.FindProperty("pitButton").objectReferenceValue = pit.GetComponentInChildren<Button>();
        serialized.FindProperty("nitroFill").objectReferenceValue =
            raceScreen.transform.Find("NitroCharge/NitroFill").GetComponent<Image>();
        serialized.FindProperty("resetButton").objectReferenceValue =
            raceScreen.transform.Find("RaceControls/Button_Reset").GetComponent<Button>();
        var pauseButton = raceScreen.transform.Find("RaceControls/Button_Esc").GetComponent<Button>();
        serialized.FindProperty("pauseButton").objectReferenceValue = pauseButton;
        serialized.FindProperty("pauseLabel").objectReferenceValue =
            pauseButton.GetComponentInChildren<Text>();
        serialized.ApplyModifiedPropertiesWithoutUndo();
        BuildSpeedReadout(hud);
        MountDesktopControlHint(raceScreen.transform);
    }

    private static Text FindText(Transform root, string value)
    {
        foreach (var label in root.GetComponentsInChildren<Text>(true))
            if (label.text == value) return label;
        Debug.LogError("Missing HUD text: " + value);
        return null;
    }

    private static RectTransform Panel(string name, Transform parent, Color color, float x, float y, float w, float h)
    {
        var rect = Rect(EnglishName(name), parent, x, y, w, h);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static void CardBlock(Transform parent, string heading, float x, float y, float w, float h, params string[] rows)
    {
        var card = Panel("Card_" + EnglishName(heading), parent, Card, x, y, w, h);
        Label(heading, card, 30, 25, w - 60, 60, 36, Ink);
        for (int i = 0; i < rows.Length; i++)
        {
            Panel("Placeholder_" + EnglishName(rows[i]), card, new Color32(70, 70, 70, 125), 30, 115 + i * 125, w - 60, 95);
            Label(rows[i], card, 52, 132 + i * 125, w - 105, 60, 29, Ink);
        }
    }

    private static Button Button(string title, Transform parent, float x, float y, float w, float h)
    {
        var rect = Panel("Button_" + EnglishName(title), parent, Accent, x, y, w, h);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var label = Label(title, rect, 0, 0, w, h, h >= 100 ? 48 : h >= 90 ? 42 : 27, Ink);
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private static Text Label(string value, Transform parent, float x, float y, float w, float h, int size, Color color)
    {
        var rect = Rect("Text_" + EnglishName(value), parent, x, y, w, h);
        var label = rect.gameObject.AddComponent<Text>();
        label.text = value;
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        return label;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static string EnglishName(string value)
    {
        if (UiNames.TryGetValue(value, out var mapped)) return mapped;
        foreach (var character in value)
            if (character > 127) return "Placeholder" + (++fallbackNameIndex).ToString("000");
        var parts = System.Text.RegularExpressions.Regex.Split(value, "[^A-Za-z0-9_]+");
        var result = "";
        foreach (var part in parts)
            if (part.Length > 0) result += char.ToUpperInvariant(part[0]) + part.Substring(1);
        return result.Length > 0 ? result : "Placeholder" + (++fallbackNameIndex).ToString("000");
    }

    private static void SetArray<T>(SerializedProperty property, List<T> values) where T : Object
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
