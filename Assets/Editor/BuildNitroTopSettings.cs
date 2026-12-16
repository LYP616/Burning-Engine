using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopSettings
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string PrefabPath = "Assets/UI/Prefabs/SettingsPage.prefab";
    private const string DailyArt = "Assets/UI/DailyRewards/Textures/";
    private const string AchievementArt = "Assets/UI/Achievements/Textures/";
    private const string SettingsArt = "Assets/UI/Settings/Textures/";
    private const string ProfileArt = "Assets/UI/Profile/Textures/";
    private static readonly Color Ink = new Color32(18, 12, 43, 255);
    private static readonly Color Gold = new Color32(255, 229, 102, 255);
    private static readonly Color Soft = new Color32(223, 228, 255, 255);
    private static readonly Color Green = new Color32(149, 242, 113, 255);

    [MenuItem("Tools/NitroTop/Install Settings")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        var existing = canvas.GetComponentsInChildren<RaceSettings>(true);
        if (existing.Length > 1) throw new InvalidOperationException("More than one settings page.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        bool keepInstance = existing.Length == 1 &&
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(existing[0].gameObject) == PrefabPath;
        var headerBack = prefab ? prefab.transform.Find("Layout/Header/Button_Back") : null;
        if (!headerBack || AssetDatabase.GetAssetPath(headerBack.GetComponent<Image>().sprite) != SettingsArt + "Button_Blue.png")
        {
            prefab = Bake();
        }
        if (!keepInstance)
        {
            int index = existing.Length == 0 ? canvas.transform.childCount : existing[0].transform.GetSiblingIndex();
            if (existing.Length != 0) Object.DestroyImmediate(existing[0].gameObject);
            ((GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform)).transform.SetSiblingIndex(index);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(ScenePath);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("NITROTOP_SETTINGS_INSTALLED");
    }

    private static GameObject Bake()
    {
        var root = new GameObject("SettingsPage", typeof(RectTransform), typeof(RaceSettings)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var fill = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, Ink);
        fill.raycastTarget = true;
        Stretch(fill.rectTransform);
        var layout = Centered("Layout", root.transform);
        var controls = layout.gameObject.AddComponent<CanvasGroup>();
        AddBackdrop(layout);
        var fields = new SerializedObject(root.GetComponent<RaceSettings>());
        Set(fields, "controls", controls);
        Set(fields, "musicSample", Sample(root.transform, "Preview_Music", "MusicPreview", AudioChannelVolume.Channel.Music));
        Set(fields, "sample", Sample(root.transform, "Preview_Effects", "SettingsPreview", AudioChannelVolume.Channel.Effects));
        BuildHeader(layout, fields);
        BuildAudio(layout, fields);
        BuildPreferences(layout, fields);
        BuildControls(layout, fields);
        BuildFooter(layout, fields);
        BuildResetDialog(root.transform, fields);
        fields.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException(PrefabPath);
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 34, 19, 1210, 87);
        var back = SettingsButton("Button_Back", header, 0, 3, 79, 73, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 21, 13, 37, 37, "ArrowLeft");
        Set(fields, "back", back);
        Icon("Icon_Settings", header, 101, 5, 56, 56, "Settings");
        Label("Text_Title", header, 168, 4, 445, 55, "游戏设置", 46, TextAnchor.MiddleLeft);
        ArtIcon("Image_Logo", header, 1018, -12, 192, 106, Sprite("Logo_NitroTop"));
    }

    private static void BuildAudio(RectTransform layout, SerializedObject fields)
    {
        var panel = SettingsPanel("AudioPanel", layout, 38, 132, 537, 211);
        Section(panel.transform, "Audio", "Headphones", "Gold", "音频");
        Inset(panel.transform, 8, 63, 521, 139);
        Volume(panel.transform, fields, "Music", 70, "音乐", "volume", "volumeValue", "minus", "plus", "Fill_Gold", "Music", "Purple");
        Volume(panel.transform, fields, "Effects", 135, "音效", "effectsVolume", "effectsValue", "effectsMinus", "effectsPlus", "Fill_Blue", "Speaker", "Blue");
    }

    private static void Volume(Transform parent, SerializedObject fields, string id, int y, string caption,
        string sliderKey, string valueKey, string minusKey, string plusKey, string fillSprite, string icon, string skin)
    {
        var row = Rect("Row_" + id, parent, 15, y, 506, 59);
        Badge("Badge_" + id, row, 6, 2, 54, 54, skin, icon);
        Label("Text_Label", row, 72, 2, 113, 49, caption, 21, TextAnchor.MiddleLeft);
        var value = Label("Text_Value", row, 440, 4, 61, 45, "100%", 21, TextAnchor.MiddleCenter);
        Set(fields, valueKey, value);
        Set(fields, minusKey, Action("Button_Decrease", row, 186, 5, 43, 44, "Blue", "−", 23));
        Set(fields, plusKey, Action("Button_Increase", row, 387, 5, 43, 44, "Blue", "+", 23));
        var slider = MakeSlider(row, 232, 8, 153, 37, fillSprite);
        Set(fields, sliderKey, slider);
    }

    private static VolumeSlider MakeSlider(Transform parent, int x, int y, int w, int h, string fillSprite)
    {
        var hit = Image("Slider_Volume", parent, x, y, w, h, null, Color.clear);
        hit.raycastTarget = true;
        Image("Track", hit.transform, 12, 10, w - 24, 16, Sprite("Bar_Track", AchievementArt));
        var fillArea = Rect("FillArea", hit.transform, 14, 12, w - 28, 12);
        var color = Image("Fill", fillArea, 0, 0, w - 28, 12, Sprite(fillSprite, AchievementArt));
        Stretch(color.rectTransform);
        color.type = UnityEngine.UI.Image.Type.Filled;
        color.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        var handles = Rect("HandleArea", hit.transform, 13, 3, w - 26, 29);
        var handle = ArtIcon("Handle", handles, 0, 0, 28, 28, Sprite("Marker_Circle", ProfileArt));
        handle.rectTransform.pivot = new Vector2(.5f, .5f);
        handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0f, .5f);
        handle.rectTransform.anchoredPosition = Vector2.zero;
        handle.raycastTarget = true;
        var slider = hit.gameObject.AddComponent<VolumeSlider>();
        slider.targetGraphic = handle;
        slider.fillRect = color.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.wholeNumbers = true;
        slider.minValue = 0f;
        slider.maxValue = 20f;
        slider.value = 20f;
        return slider;
    }

    private static void BuildPreferences(RectTransform layout, SerializedObject fields)
    {
        var panel = SettingsPanel("PreferencesPanel", layout, 38, 354, 537, 258);
        Section(panel.transform, "Preferences", "Helmet", "Gold", "驾驶与资料");
        Inset(panel.transform, 8, 63, 521, 186);
        var toggle = Rect("Row_AutoThrottle", panel.transform, 15, 65, 506, 59);
        Badge("Badge_Throttle", toggle, 6, 4, 50, 50, "Purple", "Throttle");
        Label("Text_Label", toggle, 71, 2, 203, 31, "自动油门", 22, TextAnchor.MiddleLeft);
        var hint = Label("Text_Hint", toggle, 71, 30, 202, 22, "按住 W 加速", 14, TextAnchor.MiddleLeft);
        hint.color = Soft;
        Set(fields, "throttleHint", hint);
        var throttle = SettingsButton("Button_Toggle", toggle, 359, 8, 139, 43, "PillDark");
        Label("Text_Label", throttle.transform, 51, 1, 76, 35, "关", 18);
        Set(fields, "throttle", throttle);
        Set(fields, "throttleKnob", ArtIcon("Knob", throttle.transform, 10, 4, 30, 30, Sprite("Marker_Circle", ProfileArt)).rectTransform);
        Set(fields, "throttleOnSkin", Sprite("Button_PillGold", SettingsArt));
        Set(fields, "throttleOffSkin", Sprite("Button_PillDark", SettingsArt));

        var nickname = Rect("Row_Nickname", panel.transform, 15, 126, 506, 57);
        Badge("Badge_Player", nickname, 6, 1, 50, 50, "Blue", "Player");
        Label("Text_Label", nickname, 71, 1, 203, 46, "参赛昵称", 22, TextAnchor.MiddleLeft);
        Set(fields, "nickname", NicknameInput(nickname));
        var language = Rect("Row_Language", panel.transform, 15, 186, 506, 57);
        Badge("Badge_Language", language, 6, 1, 50, 50, "Purple", "Globe");
        Label("Text_Label", language, 71, 1, 203, 46, "语言", 22, TextAnchor.MiddleLeft);
        var languageButton = SettingsButton("Button_Language", language, 269, 5, 229, 45, "Blue");
        Label("Text_Label", languageButton.transform, 15, 0, 158, 36, "English", 20, TextAnchor.MiddleLeft);
        SettingIcon("Icon_SwitchLanguage", languageButton.transform, 184, 5, 32, 30, "SwitchLanguage");
        Set(fields, "language", languageButton);
    }

    private static InputField NicknameInput(Transform parent)
    {
        var plate = SettingsSkin("Input_Nickname", parent, 269, 5, 229, 45, "Blue");
        plate.raycastTarget = true;
        var input = plate.gameObject.AddComponent<InputField>();
        input.targetGraphic = plate;
        input.characterLimit = RaceDriverNames.NicknameLimit;
        input.textComponent = Plain("Text_Input", plate.transform, 15, 2, 161, 34, "", Color.white);
        input.textComponent.resizeTextForBestFit = false;
        input.placeholder = Plain("Text_Placeholder", plate.transform, 15, 2, 161, 34, "默认玩家", Soft);
        input.caretColor = Color.white;
        input.selectionColor = new Color32(94, 171, 255, 130);
        SettingIcon("Icon_Edit", plate.transform, 183, 4, 32, 32, "Pencil");
        return input;
    }

    private static void BuildControls(RectTransform layout, SerializedObject fields)
    {
        var panel = SettingsPanel("ControlsPanel", layout, 600, 132, 642, 480);
        Section(panel.transform, "Controls", "Keyboard", "Gold", "键盘控制");
        Inset(panel.transform, 8, 63, 626, 408);
        string[] keys = { "W", "A / D", "S", "空格键", "R", "T", "S + A / D", "C", "E", "1 / 2", "P", "Q" };
        string[] labels = { "给油", "转向", "刹车", "氮气键位", "长按复位", "自动油门",
            "漂移", "镜头", "进入维修区", "选维修卡", "暂停比赛", "返回大厅" };
        for (int i = 0; i < keys.Length; i++)
        {
            var row = Rect($"Binding_{i + 1:00}", panel.transform, 25 + i / 6 * 304, 79 + i % 6 * 63, 285, 57);
            bool wide = i == 6;
            var chip = SettingsSkin("Keycap", row, 0, 4, wide ? 108 : 92, 46, "Blue");
            var key = Label("Text_Key", chip.transform, 4, 0, wide ? 100 : 84, 37, keys[i], wide ? 17 : 19);
            if (i == 10) Set(fields, "pauseKey", key);
            Label("Text_Action", row, 114, i == 11 ? 1 : 2, 165, i == 11 ? 32 : 44, labels[i], 21, TextAnchor.MiddleLeft);
            if (i == 11) Label("Text_Condition", row, 114, 29, 165, 21, "暂停时", 15, TextAnchor.MiddleLeft).color = Soft;
        }
    }

    private static void BuildFooter(RectTransform layout, SerializedObject fields)
    {
        var footer = Rect("Footer", layout, 38, 633, 1204, 64);
        var reset = SettingsButton("Button_ResetDefaults", footer, 0, 0, 317, 62, "Blue");
        SettingIcon("Icon_Reset", reset.transform, 15, 8, 41, 38, "Reset");
        Label("Text_Label", reset.transform, 65, 0, 240, 52, "恢复默认", 25, TextAnchor.MiddleLeft);
        Set(fields, "reset", reset);
        var status = Label("Text_SaveStatus", footer, 338, 2, 603, 49, "", 19, TextAnchor.MiddleLeft);
        status.color = Green;
        Set(fields, "saved", status);
    }

    private static void BuildResetDialog(Transform root, SerializedObject fields)
    {
        var dialog = Centered("ResetDialog", root);
        var shade = Image("Overlay", dialog, 0, 0, 1280, 720, null, new Color32(12, 8, 29, 202));
        shade.raycastTarget = true;
        var panel = SettingsPanel("Panel_Confirm", dialog, 374, 226, 532, 268);
        Label("Text_Title", panel.transform, 20, 16, 492, 62, "恢复默认设置？", 34).color = Gold;
        Label("Text_Explanation", panel.transform, 36, 82, 460, 69,
            "音量恢复到 100%，关闭自动油门，语言恢复为英文。保留昵称。", 20).color = Soft;
        Set(fields, "cancel", Action("Button_Cancel", panel.transform, 37, 174, 219, 59, "Blue", "取消", 22));
        Set(fields, "confirm", Action("Button_Confirm", panel.transform, 276, 174, 219, 59, "Gold", "恢复", 22));
        Set(fields, "dialog", dialog.gameObject);
        dialog.gameObject.SetActive(false);
    }

    private static AudioSource Sample(Transform parent, string name, string clip, AudioChannelVolume.Channel channel)
    {
        var node = new GameObject(name, typeof(AudioSource));
        node.transform.SetParent(parent, false);
        var source = node.GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + clip + ".wav");
        if (!source.clip) throw new InvalidOperationException(clip);
        node.AddComponent<AudioChannelVolume>().channel = channel;
        return source;
    }

    private static void AddBackdrop(RectTransform layout)
    {
        var background = Rect("Background_Circuit", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        background.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DailyArt + "Background_DailyCircuit.jpg");
        background.raycastTarget = false;
        Image("Background_Tint", layout, 0, 0, 1280, 720, null, new Color32(13, 9, 32, 44));
        var accents = Rect("Decoration_TrackAccents", layout, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        accents.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/MainMenu/Textures/Decoration_TrackAccents.png");
        accents.color = new Color(1, 1, 1, .8f);
        accents.raycastTarget = false;
    }

    private static void Section(Transform parent, string id, string icon, string skin, string title)
    {
        Badge("SectionBadge_" + id, parent, 19, 9, 62, 56, skin, icon);
        Label("Text_Title", parent, 97, 7, 424, 51, title, 31, TextAnchor.MiddleLeft);
    }
    private static Image SettingsPanel(string name, Transform parent, float x, float y, float w, float h) =>
        Panel(name, parent, x, y, w, h, Sprite("Panel_Settings", SettingsArt));
    private static void Inset(Transform parent, float x, float y, float w, float h) =>
        Panel("Panel_Content", parent, x, y, w, h, Sprite("Panel_Inset", SettingsArt)).transform.SetAsFirstSibling();
    private static void Badge(string name, Transform parent, int x, int y, int w, int h, string skin, string icon)
    {
        var badge = SettingsSkin(name, parent, x, y, w, h, skin);
        SettingIcon("Icon_" + icon, badge.transform, (w - 36) / 2f, (h - 42) / 2f, 36, 36, icon);
    }
    private static Image SettingIcon(string name, Transform parent, float x, float y, float w, float h, string icon) =>
        ArtIcon(name, parent, x, y, w, h, Sprite("Icon_" + icon, SettingsArt));
    private static Image SettingsSkin(string name, Transform parent, float x, float y, float w, float h, string skin) =>
        Panel(name, parent, x, y, w, h, Sprite("Button_" + skin, SettingsArt));
    private static Button SettingsButton(string name, Transform parent, float x, float y, float w, float h, string skin)
    {
        var image = SettingsSkin(name, parent, x, y, w, h, skin);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color32(200, 211, 239, 255);
        button.colors = colors;
        return button;
    }
    private static RectTransform Centered(string name, Transform parent)
    {
        var rect = Rect(name, parent, 0, 0, 1280, 720);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }
    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.type = UnityEngine.UI.Image.Type.Sliced;
        return image;
    }
    private static Image ArtIcon(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var image = Image(name, parent, x, y, w, h, sprite);
        image.preserveAspect = true;
        return image;
    }
    private static Button Action(string name, Transform parent, int x, int y, int w, int h, string skin, string caption, int size)
    {
        var button = SettingsButton(name, parent, x, y, w, h, skin);
        Label("Text_Label", button.transform, 3, 1, w - 6, h - 7, caption, size);
        return button;
    }
    private static Text Plain(string name, Transform parent, int x, int y, int w, int h, string value, Color color)
    {
        var label = Label(name, parent, x, y, w, h, value, 18, TextAnchor.MiddleLeft);
        label.color = color;
        label.supportRichText = false;
        label.GetComponent<Outline>().effectDistance = new Vector2(1.4f, -1.4f);
        return label;
    }
    private static void Set(SerializedObject so, string key, Object item) => so.FindProperty(key).objectReferenceValue = item;
}
