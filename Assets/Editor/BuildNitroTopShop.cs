using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopShop
{
    private const string PrefabPath = "Assets/UI/Prefabs/UpgradeShop.prefab";
    private const string Art = "Assets/UI/Shop/Textures/";
    private static readonly Color Ink = new Color32(19, 12, 43, 255);
    private static readonly Color Gold = new Color32(255, 226, 95, 255);

    private static readonly string[] PartIds = {
        "SlipstreamCoil", "DriftGenerator", "LightweightKit", "HeavyBumper",
        "EfficiencyController", "QuickReleaseKit"
    };
    private static readonly string[] PartSkins = { "Blue", "Blue", "Purple", "Purple", "Coral", "Coral" };

    [MenuItem("Tools/NitroTop/Rebuild Shop Layout")]
    public static void Bake()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var shop = root.GetComponent<UpgradeShop>();
            if (!shop || shop.catalogue.Length != PartIds.Length)
                throw new InvalidOperationException("The existing shop catalogue does not match the layout.");
            foreach (var child in root.transform.GetComponentsInChildren<RectTransform>(true))
            {
                if (child && child.parent == root.transform) Object.DestroyImmediate(child.gameObject);
            }

            var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f, .5f);
            layout.anchoredPosition = Vector2.zero;
            shop.layout = layout;
            var backdrop = Image("Background_Screen", root.transform, 0, 0, 1280, 720, null, new Color32(32, 104, 203, 255));
            backdrop.transform.SetAsFirstSibling();
            Stretch(backdrop.rectTransform);
            Image("Background_Diagonal", layout, 0, 0, 1280, 720, ShopSprite("Background_Diagonal"));

            BuildHeader(shop, layout);
            BuildCatalogue(shop, layout);
            BuildSlots(shop, layout);
            BuildMechanicPanel(shop, layout);
            if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                throw new InvalidOperationException("Could not save the shop prefab.");
            Debug.Log("NITROTOP_SHOP_BAKED");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildHeader(UpgradeShop shop, RectTransform layout)
    {
        var header = Rect("Header", layout, 24, 15, 1232, 64);
        shop.back = Button("Button_Back", header, 0, 1, 62, 62, "Blue");
        Icon("Icon_Back", shop.back.transform, 15, 13, 32, 32, "ArrowLeft");
        shop.heading = Label("Text_Title", header, 285, 0, 553, 60, "商店", 52);
        AddNitroOffer(shop, header);
        var wallet = Rect("Wallet", header, 1046, 8, 186, 48);
        Panel("Image_Backplate", wallet, 17, 1, 169, 46, "Panel_Indigo");
        Icon("Icon_Coin", wallet, 0, 0, 49, 46, "Coin");
        shop.balance = Label("Text_Balance", wallet, 49, 1, 124, 39, "0", 24);
    }

    internal static void AddNitroOffer(UpgradeShop shop, RectTransform header)
    {
        shop.buyNitro = Button("Button_BuyNitro", header, 88, 4, 340, 56, "Green");
        shop.nitroOffer = Label("Text_NitroOffer", shop.buyNitro.transform, 8, 3, 324, 42, "NITRO", 19);
        shop.nitroOffer.resizeTextForBestFit = true;
        shop.nitroOffer.resizeTextMinSize = 14;
        shop.nitroOffer.resizeTextMaxSize = 19;
    }

    private static void BuildCatalogue(UpgradeShop shop, RectTransform layout)
    {
        var catalog = Rect("Catalogue", layout, 24, 88, 932, 443);
        Banner(catalog, "Text_Heading", 0, 0, 205, "车辆配件");
        shop.offers = new Button[PartIds.Length];
        shop.offerHighlights = new Image[PartIds.Length];
        shop.partNames = new Text[PartIds.Length];
        shop.prices = new Text[PartIds.Length];
        shop.priceIcons = new Image[PartIds.Length];
        for (int i = 0; i < PartIds.Length; i++)
        {
            float x = 236 * (i % 4), y = 48 + 200 * (i / 4);
            var part = shop.catalogue[i];
            var card = Button("Button_" + PartIds[i], catalog, x, y, 224, 192, PartSkins[i]);
            shop.offers[i] = card;
            var border = Panel("Image_Selected", card.transform, 0, 0, 224, 192, "Frame_Selected");
            border.enabled = i == 0;
            shop.offerHighlights[i] = border;
            shop.partNames[i] = Label("Text_PartName", card.transform, 10, 9, 204, 30, part.displayName, 21);
            var medallion = Image("Image_IconDisc", card.transform, 75, 42, 74, 74, Sprite("Badge_Level"), new Color32(218, 217, 235, 108));
            Image("Icon_Part", medallion.transform, 12, 10, 50, 50, ShopSprite("Icon_" + PartIds[i])).preserveAspect = true;
            var price = Skin("Image_PricePlate", card.transform, 13, 132, 198, 46, "Green").rectTransform;
            shop.priceIcons[i] = Image("Icon_Coin", price, 43, 9, 25, 25, Sprite("Icon_Coin"));
            shop.prices[i] = Label("Text_Price", price, 25, 4, 153, 34, part.price.ToString(), 21);
        }

        shop.recommendation = Button("Button_Recommendation", catalog, 472, 248, 224, 192, "Gold");
        Image("Icon_Star", shop.recommendation.transform, 83, 34, 58, 56, ShopSprite("Icon_Star")).preserveAspect = true;
        Label("Text_Label", shop.recommendation.transform, 22, 95, 180, 62, "技师推荐", 24);
        shop.startRace = Button("Button_StartNextRace", catalog, 708, 248, 224, 192, "Green");
        Image("Icon_RaceFlag", shop.startRace.transform, 83, 34, 58, 56, ShopSprite("Icon_RaceFlag")).preserveAspect = true;
        shop.startLabel = Label("Text_Label", shop.startRace.transform, 22, 95, 180, 62, "开始比赛", 24);
    }

    private static void BuildSlots(UpgradeShop shop, RectTransform layout)
    {
        var section = Rect("EquipmentSlots", layout, 24, 543, 932, 147);
        Banner(section, "Text_Heading", 0, 0, 220, "装配槽位");
        shop.slots = new Button[3];
        shop.slotLabels = new Text[3];
        shop.slotHighlights = new Image[3];
        string[] slotNames = { "槽位一", "槽位二", "槽位三" };
        for (int i = 0; i < shop.slots.Length; i++)
        {
            var card = Button("Button_Slot" + (i + 1), section, 315 * i, 48, 302, 94, "Dark");
            card.image.sprite = ShopSprite("Panel_Indigo");
            shop.slots[i] = card;
            var border = Panel("Image_Selected", card.transform, 0, 0, 302, 94, "Frame_Selected");
            border.enabled = false;
            shop.slotHighlights[i] = border;
            Skin("Image_SlotPlate", card.transform, 13, 14, 66, 61, "Coral");
            Image("Icon_Slot", card.transform, 28, 24, 36, 36,
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/TuningWrench.png")).preserveAspect = true;
            Label("Text_SlotName", card.transform, 91, 14, 186, 24, slotNames[i], 17, TextAnchor.MiddleLeft);
            shop.slotLabels[i] = Label("Text_InstalledPart", card.transform, 91, 39, 196, 34, "空闲", 21, TextAnchor.MiddleLeft);
        }
    }

    private static void BuildMechanicPanel(UpgradeShop shop, RectTransform layout)
    {
        var right = Rect("MechanicPanel", layout, 975, 89, 281, 615);
        var summary = Panel("WalletSummary", right, 0, 0, 281, 89, "Panel_Indigo").rectTransform;
        shop.currencyName = Label("Text_CurrencyName", summary, 17, 13, 155, 26, "金币", 18, TextAnchor.MiddleLeft);
        shop.summaryBalance = Label("Text_CurrencyValue", summary, 166, 13, 97, 26, "0", 19, TextAnchor.MiddleRight);
        shop.summaryBalance.color = Gold;
        Label("Text_RacePrize", summary, 17, 43, 155, 26, "上场奖金", 18, TextAnchor.MiddleLeft);
        shop.racePrize = Label("Text_RacePrizeValue", summary, 166, 43, 97, 26, "—", 19, TextAnchor.MiddleRight);
        shop.racePrize.color = Gold;
        var assistant = Skin("MechanicAdvisor", right, 0, 98, 281, 517, "Purple").rectTransform;
        var bubble = Panel("PartDetails", assistant, 15, 16, 251, 144, "Panel_Paper").rectTransform;
        shop.selection = DarkLabel("Text_SelectedPart", bubble, 12, 12, 227, 30, shop.catalogue[0].displayName, 19);
        shop.description = DarkLabel("Text_PartDescription", bubble, 15, 45, 221, 83, shop.catalogue[0].description, 17);
        Image("Image_Mechanic", assistant, 49, 159, 184, 190, ShopSprite("Character_Mechanic")).preserveAspect = true;
        Label("Text_Mechanic", assistant, 21, 352, 239, 28, "技师", 21);
        shop.status = Label("Text_PurchaseStatus", assistant, 19, 383, 243, 50, "", 16);
        shop.purchase = Button("Button_Purchase", assistant, 16, 441, 249, 57, "Green");
        shop.purchaseLabel = Label("Text_Label", shop.purchase.transform, 8, 3, 233, 43, "购买并装配", 21);
    }

    private static Text DarkLabel(string name, Transform parent, float x, float y, float width, float height,
        string text, int size)
    {
        var label = Label(name, parent, x, y, width, height, text, size);
        label.color = Ink;
        Object.DestroyImmediate(label.GetComponent<Outline>());
        return label;
    }

    private static void Banner(Transform parent, string name, float x, float y, float width, string title)
    {
        var back = Skin("Image_HeadingPlate", parent, x, y, width, 38, "Coral").rectTransform;
        Label(name, back, 5, 1, width - 10, 31, title, 20);
    }

    private static Sprite ShopSprite(string name) => Sprite(name, Art);

    private static Image Panel(string name, Transform parent, float x, float y, float width, float height, string sprite)
    {
        var image = Image(name, parent, x, y, width, height, ShopSprite(sprite));
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }
}
