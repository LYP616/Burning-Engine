using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopGarage
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/InventoryPage.prefab";
    private const string ShopArt = "Assets/UI/Shop/Textures/";
    private const string GarageArt = "Assets/UI/Garage/Textures/";
    private static readonly Color Ink = new Color32(19, 12, 43, 255);
    private static readonly Color Faded = new Color32(239, 229, 255, 255);

    [MenuItem("Tools/NitroTop/Rebuild Garage Layout")]
    public static void Bake()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            foreach (var child in root.GetComponentsInChildren<RectTransform>(true))
                if (child && child.parent == root.transform) Object.DestroyImmediate(child.gameObject);

            var backdrop = Image("Background_Screen", root.transform, 0, 0, 1280, 720, null, new Color32(32, 104, 203, 255));
            Stretch(backdrop.rectTransform);
            var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
            layout.anchoredPosition = Vector2.zero;
            Image("Background_Diagonal", layout, 0, 0, 1280, 720, Sprite("Background_Diagonal", ShopArt));
            var fields = new SerializedObject(root.GetComponent<InventoryPage>());
            Bind(fields, "layout", layout);
            Bind(fields, "selectedSkin", Sprite("Button_Gold"));
            Bind(fields, "idleSkin", Sprite("Button_Blue"));
            BuildHeader(layout, fields);
            BuildCatalogue(layout, fields);
            BuildPaintPage(layout, fields).SetActive(false);
            BuildChassisPage(layout, fields).SetActive(false);
            BuildPlayerPanel(layout, fields).SetActive(false);
            fields.ApplyModifiedPropertiesWithoutUndo();

            if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                throw new InvalidOperationException("Could not save the garage prefab.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        var inventory = canvas.GetComponentInChildren<InventoryPage>(true);
        var sceneOverrides = PrefabUtility.GetPropertyModifications(inventory.gameObject);
        if (sceneOverrides != null)
            PrefabUtility.SetPropertyModifications(inventory.gameObject,
                Array.FindAll(sceneOverrides, item => item.target && item.propertyPath != "previewCamera"));
        var inventoryFields = new SerializedObject(inventory);
        Bind(inventoryFields, "badge", canvas.GetComponent<MainLobby>().inventory.transform.Find("NewPaintDot").gameObject);
        inventoryFields.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(inventory);
        var drag = inventory.GetComponentInChildren<LobbyVehicleDrag>(true);
        var dragFields = new SerializedObject(drag);
        Bind(dragFields, "previewCamera", GameObject.Find("LobbyCarCamera").GetComponent<Camera>());
        dragFields.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(drag);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save garage scene bindings.");
        Debug.Log("NITROTOP_GARAGE_BAKED");
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 0, 0, 1280, 89);
        var back = Button("Button_Back", header, 24, 18, 62, 62, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 15, 13, 32, 32, "ArrowLeft");
        Bind(fields, "back", back);
        Label("Text_Title", header, 435, 11, 350, 66, "车库", 49);
        var tabs = Panel("Tabs", header, 105, 23, 324, 48, Sprite("Panel_Indigo", ShopArt));
        Bind(fields, "catalogueTab", Tab(tabs.rectTransform, 5, "Catalogue", "车型图鉴", "Gold"));
        Bind(fields, "paintTab", Tab(tabs.rectTransform, 111, "Paint", "涂装", "Blue"));
        Bind(fields, "chassisTab", Tab(tabs.rectTransform, 217, "Chassis", "底盘", "Blue"));
        AddModelSelector(header, fields);
        var count = Panel("CatalogueCount", header, 1127, 29, 129, 47, Sprite("Panel_Indigo", ShopArt));
        Bind(fields, "catalogueCount", Label("Text_Count", count.transform, 5, 3, 119, 34, "车型 6 款", 21));
    }

    internal static void AddModelSelector(RectTransform header, SerializedObject fields)
    {
        var toggle = Button("Button_SwitchModel", header, 820, 20, 285, 54, "Green");
        Bind(fields, "switchModel", toggle);
        Bind(fields, "switchLabel", Label("Text_Label", toggle.transform, 8, 3, 269, 40, "切换至方程式赛车", 21));
    }

    private static Button Tab(RectTransform parent, float x, string name, string label, string skin)
    {
        var tab = Button("Button_" + name, parent, x, 4, 101, 37, skin);
        Label("Text_Label", tab.transform, 4, 0, 93, 31, label, 17);
        return tab;
    }

    private static void BuildCatalogue(RectTransform layout, SerializedObject fields)
    {
        var catalogue = Rect("CatalogueView", layout, 0, 0, 1280, 720);
        Bind(fields, "cataloguePanel", catalogue.gameObject);
        var grid = Rect("VehicleGrid", catalogue, 24, 96, 830, 563);
        var buttons = new Button[6];
        var rings = new Image[6];
        string[] ids = { "BlazeF", "IndyStar", "Thunder48", "DustRunner", "NightLmp", "RockHopper" };
        string[] titles = { "BLAZE F", "INDY STAR", "THUNDER 48", "DUST RUNNER", "NIGHT LMP", "ROCK HOPPER" };
        string[] categories = { "方程式", "印地赛车", "房车", "拉力", "耐力", "越野" };
        string[] rarities = { "传说", "稀有", "普通", "普通", "史诗", "稀有" };
        int[] levels = { 3, 2, 1, 1, 1, 1 };
        Vector4[] stats = {
            new Vector4(.95f,.90f,.60f,.55f), new Vector4(.90f,.75f,.75f,.60f),
            new Vector4(.75f,.60f,.55f,.95f), new Vector4(.60f,.75f,.95f,.75f),
            new Vector4(.80f,.80f,.80f,.90f), new Vector4(.55f,.60f,.90f,.95f)
        };
        var entries = fields.FindProperty("catalogue");
        entries.arraySize = ids.Length;
        Sprite[] plates = {
            Sprite("Panel_Legendary", GarageArt), Sprite("Panel_Orange", GarageArt), Sprite("Button_Blue"),
            Sprite("Button_Blue"), Sprite("Button_Purple"), Sprite("Panel_Orange", GarageArt)
        };
        for (int i = 0; i < ids.Length; i++)
        {
            var vehicle = Sprite("Car_" + ids[i]);
            var slot = entries.GetArrayElementAtIndex(i);
            slot.FindPropertyRelative("title").stringValue = titles[i];
            slot.FindPropertyRelative("rarity").stringValue = rarities[i];
            slot.FindPropertyRelative("art").objectReferenceValue = vehicle;
            slot.FindPropertyRelative("plate").objectReferenceValue = plates[i];
            slot.FindPropertyRelative("ratings").vector4Value = stats[i];

            var card = Button("Button_" + ids[i], grid, 283 * (i % 3), 284 * (i / 3), 266, 270, "Blue");
            card.image.sprite = plates[i];
            buttons[i] = card;
            Label("Text_Rarity", card.transform, 12, 8, 138, 24, rarities[i], 16, TextAnchor.MiddleLeft);
            Skin("Image_LevelPlate", card.transform, 210, 8, 43, 22, "Dark");
            Label("Text_Level", card.transform, 210, 7, 43, 21, "LV " + levels[i], 15);
            Image("Image_PreviewWell", card.transform, 12, 38, 242, 161, null, new Color32(21, 14, 48, 67));
            ArtImage("Image_Car", card.transform, 22, 49, 222, 132, vehicle);
            var footer = Panel("Footer", card.transform, 3, 208, 260, 56, Sprite("Panel_Indigo", ShopArt));
            Label("Text_CarName", footer.transform, 7, 4, 246, 27, titles[i], 20);
            Label("Text_Category", footer.transform, 7, 29, 246, 20, categories[i], 15).color = Faded;
            rings[i] = Panel("Image_Selected", card.transform, -4, -3, 274, 277, Sprite("Frame_GarageSelected", GarageArt));
            rings[i].enabled = i == 0;
        }
        BindArray(fields, "catalogueButtons", buttons);
        BindArray(fields, "catalogueRings", rings);

        var detail = Skin("VehicleDetails", catalogue, 876, 96, 380, 610, "Purple").rectTransform;
        Bind(fields, "catalogueTitle", Label("Text_CarName", detail, 18, 15, 215, 39, titles[0], 30, TextAnchor.MiddleLeft));
        var rarity = Panel("RarityPlate", detail, 250, 19, 112, 32, plates[0]);
        Bind(fields, "rarityPlate", rarity);
        Bind(fields, "catalogueRarity", Label("Text_Rarity", rarity.transform, 4, 1, 104, 26, rarities[0], 15));
        var preview = Panel("PreviewWell", detail, 17, 63, 346, 167, Sprite("Panel_Indigo", ShopArt));
        Bind(fields, "catalogueArt", ArtImage("Image_Car", preview.transform, 9, 13, 328, 138, Sprite("Car_BlazeF")));
        var fills = new Image[4];
        string[] names = { "Speed", "Acceleration", "Grip", "Toughness" };
        string[] labels = { "最高速度", "加速", "抓地力", "耐久" };
        for (int i = 0; i < labels.Length; i++)
        {
            var stat = Rect("Stat_" + names[i], detail, 17, 244 + i * 29, 346, 24);
            Label("Text_Label", stat, 0, 0, 119, 24, labels[i], 16, TextAnchor.MiddleLeft);
            var track = Image("Image_Track", stat, 125, 2, 220, 20, null, Ink);
            var bar = Image("Image_Fill", track.transform, 3, 3, 214, 14, Sprite("Fill_StatGold", GarageArt));
            bar.type = UnityEngine.UI.Image.Type.Filled;
            bar.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            bar.fillAmount = stats[0][i];
            fills[i] = bar;
        }
        BindArray(fields, "statFills", fills);
        Label("Text_ShowcaseNote", detail, 17, 368, 346, 28, "展示规格", 15, TextAnchor.MiddleLeft).color = Faded;
        var openPaint = Button("Button_MyCar", detail, 17, 526, 346, 65, "Gold");
        Label("Text_Label", openPaint.transform, 8, 2, 330, 53, "我的赛车", 29);
        Bind(fields, "openPaint", openPaint);
    }

    internal static void BindPaintCards(Transform collection, SerializedObject fields)
    {
        var cards = collection.GetComponentsInChildren<Button>(true);
        var views = new Image[cards.Length];
        var stock = new Sprite[cards.Length];
        var formula = new Sprite[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            stock[i] = Sprite("MyCar" + i, GarageArt);
            formula[i] = Sprite("Formula" + i, GarageArt);
            views[i] = cards[i].transform.Find("PreviewWell/Image_Paint").GetComponent<Image>();
            views[i].sprite = stock[i];
            views[i].color = Color.white;
            views[i].rectTransform.sizeDelta = new Vector2(342f, 214f);
            views[i].rectTransform.anchoredPosition = new Vector2(201f, -52f);
        }
        BindArray(fields, "paintCards", views);
        BindArray(fields, "stockPaints", stock);
        BindArray(fields, "formulaPaints", formula);
    }

    private static GameObject BuildPaintPage(RectTransform layout, SerializedObject fields)
    {
        var root = Rect("PaintCollection", layout, 24, 96, 828, 563);
        Bind(fields, "paintPanel", root.gameObject);
        var paints = new Button[4];
        var rings = new Image[4];
        var states = new Text[4];
        string[] names = { "ClassicRed", "IceBlue", "GildedGold", "MintGreen" };
        string[] skins = { "Coral", "Blue", "Gold", "Green" };
        for (int i = 0; i < paints.Length; i++)
        {
            var card = Button("Button_" + names[i], root, 423 * (i % 2), 283 * (i / 2), 404, 267, skins[i]);
            var well = Panel("PreviewWell", card.transform, 15, 13, 374, 168, Sprite("Panel_Indigo", ShopArt));
            ArtImage("Image_Paint", well.transform, 26, 18, 322, 124, null);
            Label("Text_PaintName", card.transform, 12, 181, 380, 34, LobbyVehicleSwitcher.PaintNames[i], 24);
            states[i] = Label("Text_State", card.transform, 12, 216, 380, 25, i == 0 ? "已装备" : i == 3 ? "未解锁" : "可装备", 17);
            rings[i] = Panel("Image_Selected", card.transform, -3, -3, 410, 273, Sprite("Frame_GarageSelected", GarageArt));
            paints[i] = card;
        }
        var locked = ArtImage("Icon_Lock", paints[3].transform, 171, 63, 61, 61, Sprite("Icon_Lock", GarageArt));
        Bind(fields, "mintLock", locked.gameObject);
        var notification = Label("Text_NewPaint", paints[3].transform, 284, 18, 83, 28, "新涂装", 16);
        notification.gameObject.SetActive(false);
        Bind(fields, "newPaintLabel", notification.gameObject);
        BindPaintCards(root, fields);
        BindArray(fields, "paints", paints);
        BindArray(fields, "paintRings", rings);
        BindArray(fields, "paintStates", states);
        return root.gameObject;
    }

    private static GameObject BuildChassisPage(RectTransform layout, SerializedObject fields)
    {
        var root = Rect("ChassisCollection", layout, 24, 96, 828, 563);
        Bind(fields, "chassisPanel", root.gameObject);
        var states = new Text[3];
        string[] ids = { "Balanced", "Lightweight", "Heavy" };
        string[] colors = { "Blue", "Green", "Purple" };
        for (int i = 0; i < states.Length; i++)
        {
            var card = Skin("Card_" + ids[i], root, 0, i * 188, 828, 178, colors[i]);
            var illustration = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/TuningArt/" + ids[i] + ".png");
            ArtImage("Icon_Chassis", card.transform, 22, 40, 126, 91, illustration);
            Label("Text_ChassisName", card.transform, 158, 23, 360, 38, RacingSeries.ChassisNames[i], 26, TextAnchor.MiddleLeft);
            Label("Text_Description", card.transform, 158, 74, 628, 63, TuningPage.DescribeFrame(i), 19, TextAnchor.MiddleLeft);
            states[i] = Label("Text_State", card.transform, 562, 26, 235, 31, i == 0 ? "默认解锁" : "未解锁", 17, TextAnchor.MiddleRight);
        }
        BindArray(fields, "chassisStates", states);
        return root.gameObject;
    }

    private static GameObject BuildPlayerPanel(RectTransform layout, SerializedObject fields)
    {
        var panel = Skin("PlayerDetails", layout, 876, 96, 380, 610, "Purple").rectTransform;
        Bind(fields, "playerPanel", panel.gameObject);
        Bind(fields, "previewName", Label("Text_PlayerCarName", panel, 17, 15, 345, 46, "MyCar", 28));
        var well = Panel("PreviewWell", panel, 17, 74, 346, 275, Sprite("Panel_Indigo", ShopArt));
        var view = Rect("VehiclePreview", well.transform, 10, 22, 326, 215);
        view.anchorMin = view.anchorMax = view.pivot = new Vector2(.5f, .5f);
        view.anchoredPosition = Vector2.zero;
        var raw = view.gameObject.AddComponent<RawImage>();
        raw.texture = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/UI/Elements/LobbyCar.renderTexture");
        var drag = new SerializedObject(view.gameObject.AddComponent<LobbyVehicleDrag>());
        drag.FindProperty("manageCamera").boolValue = false;
        drag.ApplyModifiedPropertiesWithoutUndo();
        Label("Text_OrbitHint", panel, 17, 360, 346, 24, "拖动旋转车辆", 16);
        Bind(fields, "acquisition", Label("Text_Acquisition", panel, 20, 421, 340, 50, "", 18));
        var equip = Button("Button_EquipPaint", panel, 17, 526, 346, 65, "Gold");
        Bind(fields, "equip", equip);
        Bind(fields, "equipLabel", Label("Text_Label", equip.transform, 8, 2, 330, 53, "装备涂装", 26));
        return panel.gameObject;
    }

    private static Image ArtImage(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.preserveAspect = true;
        image.rectTransform.pivot = new Vector2(.5f, .5f);
        image.rectTransform.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
        return image;
    }

    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }

    private static void Bind(SerializedObject data, string field, Object value) =>
        data.FindProperty(field).objectReferenceValue = value;

    private static void BindArray(SerializedObject data, string field, Object[] values)
    {
        var array = data.FindProperty(field);
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
