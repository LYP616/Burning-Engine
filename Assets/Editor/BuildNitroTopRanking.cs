using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopRanking
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/RankingPage.prefab";
    private const string LobbyPath = "Assets/UI/Prefabs/MainMenuLobby.prefab";
    private const string Art = "Assets/UI/Ranking/Textures/";
    private const string ShopArt = "Assets/UI/Shop/Textures/";
    private const string GarageArt = "Assets/UI/Garage/Textures/";
    private static readonly Color Gold = new Color32(255, 226, 95, 255);

    [MenuItem("Tools/NitroTop/Install Ranking")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureLobbyEntry();

        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        var ranking = canvas.GetComponentInChildren<RankingPage>(true);
        if (!ranking)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) prefab = BakePrefab();
            ranking = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform)).GetComponent<RankingPage>();
        }
        var lobby = canvas.GetComponentInChildren<LobbyShowcase>(true);
        var entry = FindLobbyEntry(lobby);
        BindEntry(ranking, entry);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.InvalidOperationException("Could not save the ranking entrance.");
        Debug.Log("NITROTOP_RANKING_INSTALLED");
    }

    internal static Button FindLobbyEntry(LobbyShowcase lobby) =>
        lobby.transform.Find("Layout/Navigation_Left/Button_Ranking").GetComponent<Button>();

    internal static void EnsureLobbyEntry()
    {
        var prefab = PrefabUtility.LoadPrefabContents(LobbyPath);
        try
        {
            var layout = prefab.transform.Find("Layout");
            var left = layout.Find("Navigation_Left");
            var oldButton = left.Find("Button_Tuning");
            var progress = layout.Find("Progress_Badge");
            var oldHitArea = progress.Find("Button_Ranking");
            var oldTitle = progress.Find("Text_Ranking");
            bool changed = oldButton || oldHitArea || oldTitle;
            if (oldButton)
            {
                oldButton.name = "Button_Ranking";
                var icon = oldButton.Find("Icon_Tuning").GetComponent<Image>();
                icon.name = "Icon_Ranking";
                icon.sprite = Sprite("Icon_Ranking");
                oldButton.Find("Text_Label").GetComponent<Text>().text = "排行榜";
            }
            if (oldHitArea) Object.DestroyImmediate(oldHitArea.gameObject);
            if (oldTitle)
            {
                Object.DestroyImmediate(oldTitle.gameObject);
                var summary = progress.Find("Text_Progress").GetComponent<Text>();
                summary.rectTransform.anchoredPosition = new Vector2(62, -7);
                summary.rectTransform.sizeDelta = new Vector2(162, 49);
                summary.fontSize = 17;
                summary.resizeTextMinSize = 12;
                summary.resizeTextMaxSize = 17;
            }
            if (changed && !PrefabUtility.SaveAsPrefabAsset(prefab, LobbyPath))
                throw new System.InvalidOperationException("Could not save the lobby ranking entry.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    internal static void BindEntry(RankingPage page, Button entry)
    {
        var fields = new SerializedObject(page);
        Bind(fields, "entry", entry);
        fields.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(page);
    }

    private static GameObject BakePrefab()
    {
        var root = new GameObject("RankingPage", typeof(RectTransform), typeof(RankingPage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var backdrop = Image("Background_Screen", root.transform, 0, 0, 1280, 720, null, new Color32(31, 102, 204, 255));
        Stretch(backdrop.rectTransform);
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
        layout.anchoredPosition = Vector2.zero;
        Image("Background_Diagonal", layout, 0, 0, 1280, 720, Sprite("Background_Diagonal", ShopArt));

        var fields = new SerializedObject(root.GetComponent<RankingPage>());
        Bind(fields, "layout", layout);
        BuildHeader(layout, fields);
        BuildTracks(layout, fields);
        BuildRows(layout, fields);
        BuildPodium(layout, fields);
        SetExampleCompetitors(fields);

        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new System.InvalidOperationException("Could not save the ranking layout.");
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 0, 0, 1280, 84);
        var back = Button("Button_Back", header, 24, 18, 62, 64, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 13, 32, 32, "ArrowLeft");
        Bind(fields, "back", back);
        Label("Text_Title", header, 100, 13, 240, 62, "排行榜", 47, TextAnchor.MiddleLeft);
        var sample = Panel("SampleDataBadge", header, 340, 30, 132, 30, Sprite("Panel_Indigo", ShopArt));
        Label("Text_SampleData", sample.transform, 4, 0, 124, 27, "排行榜示例数据", 14);
        var tabs = Panel("RankingTabs", header, 942, 19, 314, 60, Sprite("Panel_Indigo", ShopArt));
        string[] skins = { "Gold", "Blue", "Blue" };
        string[] titles = { "赛事积分榜", "圈速榜", "排位榜" };
        string[] ids = { "Race", "Pole", "Ranked" };
        var buttons = fields.FindProperty("tabs");
        buttons.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            var tab = Button("Button_" + ids[i], tabs.transform, 7 + 102 * i, 7, 97, 46, skins[i]);
            Label("Text_Label", tab.transform, 4, 0, 89, 39, titles[i], 20);
            buttons.GetArrayElementAtIndex(i).objectReferenceValue = tab;
        }
        Bind(fields, "activeTab", Sprite("Button_Gold"));
        Bind(fields, "idleTab", Sprite("Button_Blue"));
    }

    private static void BuildTracks(RectTransform layout, SerializedObject fields)
    {
        var selector = Panel("TrackSelector", layout, 24, 88, 420, 183, Sprite("Panel_Indigo", ShopArt)).rectTransform;
        var cover = Rect("Image_TrackCover", selector, 5, 5, 410, 129).gameObject.AddComponent<RawImage>();
        cover.raycastTarget = false;
        Bind(fields, "cover", cover);
        var previous = Button("Button_PreviousTrack", selector, 12, 42, 44, 50, "Blue");
        var next = Button("Button_NextTrack", selector, 365, 42, 44, 50, "Blue");
        Icon("Icon_ArrowLeft", previous.transform, 9, 10, 26, 27, "ArrowLeft");
        Icon("Icon_ArrowRight", next.transform, 9, 10, 26, 27, "ArrowRight");
        Bind(fields, "previousTrack", previous);
        Bind(fields, "nextTrack", next);
        Bind(fields, "trackFlag", Image("Icon_CountryFlag", selector, 14, 143, 38, 24, Flag("MC")));
        Bind(fields, "trackTitle", Label("Text_TrackName", selector, 62, 136, 241, 36, "MONACO", 24, TextAnchor.MiddleLeft));
        var plate = Skin("CategoryPlate", selector, 309, 143, 97, 28, "Coral");
        Bind(fields, "categoryPlate", plate);
        Bind(fields, "trackCategory", Label("Text_TrackCategory", plate.transform, 2, 1, 93, 23, "方程式", 14));

        string[] ids = { "Monaco", "Indianapolis", "Daytona", "MonteCarlo", "LeMans", "Baja" };
        string[] names = { "MONACO", "INDIANAPOLIS", "DAYTONA", "MONTE CARLO", "LE MANS", "BAJA" };
        string[] cars = { "BLAZE F", "INDY STAR", "THUNDER 48", "DUST RUNNER", "NIGHT LMP", "ROCK HOPPER" };
        string[] series = { "方程式", "印地赛车", "房车", "拉力", "耐力", "越野" };
        string[] colors = { "Coral", "Blue", "Gold", "Green", "Purple", "Coral" };
        string[] flags = { "MC", "US", "US", "MC", "FR", "MX" };
        float[] laps = { 72.4f, 41.9f, 45.2f, 88.7f, 96.3f, 79.5f };
        var tracks = fields.FindProperty("tracks");
        tracks.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Track_" + ids[i] + ".jpg");
            if (!texture) throw new System.InvalidOperationException("Missing ranking track image " + ids[i]);
            var track = tracks.GetArrayElementAtIndex(i);
            track.FindPropertyRelative("title").stringValue = names[i];
            track.FindPropertyRelative("category").stringValue = series[i];
            track.FindPropertyRelative("car").stringValue = cars[i];
            track.FindPropertyRelative("flag").objectReferenceValue = Flag(flags[i]);
            track.FindPropertyRelative("cover").objectReferenceValue = texture;
            track.FindPropertyRelative("categorySkin").objectReferenceValue = Sprite("Button_" + colors[i]);
            track.FindPropertyRelative("exampleLapSeconds").floatValue = laps[i];
            if (i == 0) cover.texture = texture;
        }
    }

    private static void BuildRows(RectTransform layout, SerializedObject fields)
    {
        var table = Rect("RankingTable", layout, 464, 87, 792, 620);
        Label("Text_Position", table, 14, 1, 40, 22, "#", 14, TextAnchor.MiddleLeft);
        Label("Text_DriverHeading", table, 106, 1, 260, 22, "玩家列名", 14, TextAnchor.MiddleLeft);
        Label("Text_CarHeading", table, 545, 1, 125, 22, "赛车列名", 14, TextAnchor.MiddleLeft);
        Bind(fields, "metricHeading", Label("Text_MetricHeading", table, 650, 1, 130, 22, "赛事积分", 14, TextAnchor.MiddleRight));

        const int rowCount = 7;
        var rows = fields.FindProperty("rows");
        rows.arraySize = rowCount;
        string[] flags = { "CN", "DE", "FR", "MX", "IT", "ES", "AR" };
        for (int i = 0; i < rowCount; i++)
        {
            int rank = i + 4;
            var row = Panel($"Row_Rank{rank:00}", table, 0, 26 + 61 * i, 792, 56, Sprite("Panel_Indigo", ShopArt)).rectTransform;
            Label("Text_Position", row, 14, 5, 44, 42, rank.ToString(), 22, TextAnchor.MiddleLeft);
            FillRow(rows.GetArrayElementAtIndex(i), row, flags[i], $"Racer_{rank:00}", $"{980 - (rank - 1) * 47} pts", false);
        }

        var player = Skin("Row_Player", table, 0, 552, 792, 69, "Gold").rectTransform;
        Label("Text_Position", player, 14, 9, 44, 43, "42", 24, TextAnchor.MiddleLeft);
        FillRow(fields.FindProperty("player"), player, "US", "YOU · PLAYER", "310 pts", true);
    }

    private static void FillRow(SerializedProperty fields, RectTransform row, string flagCode, string name, string result, bool player)
    {
        int offset = player ? 5 : 0;
        var flag = Image("Icon_CountryFlag", row, 62, 13 + offset, 38, 26, Flag(flagCode));
        var driver = Label("Text_Driver", row, 110, 4 + offset, 420, 42, name, player ? 23 : 19, TextAnchor.MiddleLeft);
        var car = Label("Text_Car", row, 544, 4 + offset, 130, 42, "BLAZE F", 14, TextAnchor.MiddleLeft);
        var value = Label("Text_Result", row, 665, 4 + offset, 108, 42, result, player ? 22 : 20, TextAnchor.MiddleRight);
        if (!player) value.color = Gold;
        BindRow(fields, flag, driver, car, value);
    }

    private static void BuildPodium(RectTransform layout, SerializedObject fields)
    {
        var podium = Rect("Podium", layout, 32, 444, 406, 263);
        string[] codes = { "JP", "BR", "US" };
        Sprite[] finishes = { Sprite("Panel_Silver", Art), Sprite("Button_Gold"), Sprite("Panel_Bronze", Art) };
        int[] places = { 2, 1, 3 };
        float[] heights = { 114, 154, 88 };
        var rows = fields.FindProperty("podium");
        rows.arraySize = 3;
        for (int i = 0; i < places.Length; i++)
        {
            int place = places[i];
            float y = 263 - heights[i] - 89;
            var dock = Rect("Place_" + place, podium, 138 * i, y, 128, heights[i] + 89);
            var flag = Image("Icon_CountryFlag", dock, 42, 0, 44, 31, Flag(codes[i]));
            var driver = Label("Text_Driver", dock, 1, 32, 126, 26, $"Racer_{place:00}", 17);
            var score = Label("Text_Result", dock, 1, 59, 126, 25, $"{980 - (place - 1) * 47} pts", 17);
            score.color = Gold;
            var stage = Panel("Image_Platform", dock, 0, 89, 128, heights[i], finishes[i]);
            Label("Text_Position", stage.transform, 4, 6, 120, 52, place.ToString(), 44);
            BindRow(rows.GetArrayElementAtIndex(i), flag, driver, null, score);
        }
    }

    private static void SetExampleCompetitors(SerializedObject fields)
    {
        string[] codes = { "BR", "JP", "US", "CN", "DE", "FR", "MX", "IT", "ES", "AR" };
        var records = fields.FindProperty("competitors");
        records.arraySize = codes.Length;
        for (int i = 0; i < codes.Length; i++)
        {
            var record = records.GetArrayElementAtIndex(i);
            record.FindPropertyRelative("name").stringValue = $"Racer_{i + 1:00}";
            record.FindPropertyRelative("flag").objectReferenceValue = Flag(codes[i]);
            record.FindPropertyRelative("racePoints").intValue = 980 - i * 47;
            record.FindPropertyRelative("trophies").intValue = 3420 - i * 96;
            record.FindPropertyRelative("lapOffset").floatValue = i * .37f;
        }
    }

    private static Sprite Flag(string code) => Sprite("Flag_" + code, Art);

    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    private static void Bind(SerializedObject data, string field, Object value) =>
        data.FindProperty(field).objectReferenceValue = value;

    private static void BindRow(SerializedProperty row, Image flag, Text driver, Text car, Text result)
    {
        row.FindPropertyRelative("flag").objectReferenceValue = flag;
        row.FindPropertyRelative("driver").objectReferenceValue = driver;
        row.FindPropertyRelative("car").objectReferenceValue = car;
        row.FindPropertyRelative("result").objectReferenceValue = result;
    }
}
