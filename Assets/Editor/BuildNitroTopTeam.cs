using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static BuildNitroTopLobby;
using Object = UnityEngine.Object;

public static class BuildNitroTopTeam
{
    private const string ScenePath = "Assets/Scenes/MenuScene.unity";
    private const string ProfilePath = "Assets/UI/Prefabs/PlayerProfilePage.prefab";
    private const string PrefabPath = "Assets/UI/Prefabs/TeamPage.prefab";
    private const string ProfileArt = "Assets/UI/Profile/Textures/";
    private const string DailyArt = "Assets/UI/DailyRewards/Textures/";
    private const string AchievementArt = "Assets/UI/Achievements/Textures/";
    private const string ShopArt = "Assets/UI/Shop/Textures/";
    private static readonly Color Ink = new Color32(18,12,43,255);
    private static readonly Color Gold = new Color32(255,228,94,255);
    private static readonly Color Soft = new Color32(222,227,255,255);
    private static readonly Color Cyan = new Color32(143,240,255,255);
    private static readonly Color Lime = new Color32(134,230,94,255);
    private static readonly Color Muted = new Color32(158,151,204,255);
    private static readonly Color Red = new Color32(224,62,40,255);
    private static readonly Color[] Palette = { Red, new Color32(255,176,0,255), new Color32(34,182,232,255),
        new Color32(47,170,42,255), new Color32(111,69,214,255), new Color32(255,111,177,255) };

    [MenuItem("Tools/NitroTop/Install Team Page")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("CanvasUI");
        if (!canvas.GetComponentInChildren<PlayerProfilePage>(true)) throw new InvalidOperationException("Profile page is required.");
        var profile = PrefabUtility.LoadPrefabContents(ProfilePath);
        try
        {
            var banner = profile.transform.Find("Layout/Header/TeamBanner").GetComponent<Image>();
            var fields = new SerializedObject(profile.GetComponent<PlayerProfilePage>());
            if (!fields.FindProperty("teamEntry").objectReferenceValue)
            {
                Set(fields, "teamEntry", MakeProfileEntry(banner));
                fields.ApplyModifiedPropertiesWithoutUndo();
                var subtitle = banner.transform.Find("Text_TeamState").GetComponent<Text>();
                subtitle.text = "团队 · 好友 · 聊天 ›";
                subtitle.fontSize = subtitle.resizeTextMaxSize = 12;
                subtitle.resizeTextMinSize = 9;
                if (!PrefabUtility.SaveAsPrefabAsset(profile, ProfilePath)) throw new InvalidOperationException(ProfilePath);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(profile); }
        if (!canvas.GetComponentInChildren<TeamPage>(true))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) prefab = Bake();
            PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException(ScenePath);
        Debug.Log("NITROTOP_TEAM_INSTALLED");
    }

    internal static Button MakeProfileEntry(Image banner)
    {
        banner.raycastTarget = true;
        var button = banner.GetComponent<Button>() ?? banner.gameObject.AddComponent<Button>();
        button.targetGraphic = banner;
        return button;
    }

    private static GameObject Bake()
    {
        var root = new GameObject("TeamPage", typeof(RectTransform), typeof(TeamPage)) { layer = 5 };
        Stretch((RectTransform)root.transform);
        var fill = Image("Background_Fill", root.transform, 0, 0, 1280, 720, null, Ink);
        Stretch(fill.rectTransform);
        fill.raycastTarget = true;
        var layout = Rect("Layout", root.transform, 0, 0, 1280, 720);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        Raw("Background_Circuit", layout, DailyArt + "Background_DailyCircuit.jpg", Color.white);
        Image("Background_Tint", layout, 0, 0, 1280, 720, null, new Color32(13,9,32,91));
        Raw("Decoration_TrackAccents", layout, "Assets/UI/MainMenu/Textures/Decoration_TrackAccents.png", new Color(1,1,1,.8f));
        var fields = new SerializedObject(root.GetComponent<TeamPage>());
        Set(fields, "layout", layout);
        Set(fields, "gold", Sprite("Button_Gold"));
        Set(fields, "blue", Sprite("Button_Blue"));
        Set(fields, "green", Sprite("Button_Green"));
        Set(fields, "dark", Sprite("Button_Dark"));
        Set(fields, "regularMember", Sprite("Panel_Pending", AchievementArt));
        Set(fields, "selectedMember", Sprite("Panel_Ready", AchievementArt));
        BuildHeader(layout, fields);
        BuildOverview(layout, fields);
        BuildRoster(layout, fields);
        BuildChat(layout, fields);
        BuildSampleData(fields);
        fields.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        if (!prefab) throw new InvalidOperationException(PrefabPath);
        return prefab;
    }

    private static void BuildHeader(RectTransform layout, SerializedObject fields)
    {
        var header = Rect("Header", layout, 23, 18, 1233, 66);
        var back = Button("Button_Back", header, 0, 1, 61, 62, "Blue");
        Icon("Icon_ArrowLeft", back.transform, 14, 11, 32, 32, "ArrowLeft");
        Set(fields, "back", back);
        Label("Text_Title", header, 74, 4, 124, 54, "车队", 38, TextAnchor.MiddleLeft);
        var tabs = Panel("ListTabs", header, 185, 3, 316, 57, Sprite("Panel_Streak", DailyArt));
        Set(fields, "teamTab", Action("Button_MyTeam", tabs.transform, 8, 6, 126, 43, "Gold", "我的团队", 17));
        Set(fields, "friendsTab", Action("Button_Friends", tabs.transform, 139, 6, 170, 43, "Blue", "好友 · 4 在线", 16));
        var badge = Panel("PreviewBadge", header, 962, 17, 130, 28, Sprite("Panel_Streak", DailyArt));
        Label("Text_Status", badge.transform, 4, 0, 122, 25, "离线演示", 14).color = Gold;
        ArtIcon("Image_Logo", header, 1104, -3, 129, 65, Sprite("Logo_NitroTop"));
    }

    private static void BuildOverview(RectTransform layout, SerializedObject fields)
    {
        var overview = Rect("TeamOverview", layout, 23, 91, 369, 546);
        var identity = Skin("IdentityCard", overview, 0, 0, 369, 111, "Coral");
        var flag = Skin("Flag_Backplate", identity.transform, 12, 16, 79, 77, "Dark");
        ArtIcon("Icon_TeamFlag", flag.transform, 15, 12, 49, 49, Sprite("Icon_TeamFlag", ProfileArt));
        Label("Text_TeamName", identity.transform, 102, 10, 256, 32, "APEX RACING", 27, TextAnchor.MiddleLeft);
        Label("Text_League", identity.transform, 102, 43, 256, 23, "队伍等级 7 · 5/20 成员 · 黄金联赛", 13, TextAnchor.MiddleLeft);
        Icon("Icon_Trophy", identity.transform, 102, 67, 25, 24, "Trophy");
        Label("Text_Trophies", identity.transform, 128, 64, 69, 29, "18,420", 19, TextAnchor.MiddleLeft);
        Bar(identity.transform, 194, 73, 159, 13, .7f);

        var modes = Panel("TeamMode", overview, 0, 119, 369, 340, Sprite("Panel_Pending", AchievementArt));
        Label("Text_ModeSection", modes.transform, 15, 8, 210, 27, "团队模式", 15, TextAnchor.MiddleLeft).color = Soft;
        var previous = Button("Button_PreviousMode", modes.transform, 15, 45, 43, 47, "Blue");
        var next = Button("Button_NextMode", modes.transform, 309, 45, 43, 47, "Blue");
        Icon("Icon_ArrowLeft", previous.transform, 8, 8, 26, 26, "ArrowLeft");
        Icon("Icon_ArrowRight", next.transform, 8, 8, 26, 26, "ArrowRight");
        Set(fields, "previousMode", previous);
        Set(fields, "nextMode", next);
        Set(fields, "modeTitle", Label("Text_Mode", modes.transform, 60, 37, 247, 42, "2 对 2", 31));
        ((Text)fields.FindProperty("modeTitle").objectReferenceValue).color = Gold;
        Set(fields, "modeDescription", Label("Text_ModeDescription", modes.transform, 64, 77, 240, 29, "两队各两人，总分高者获胜。", 13));
        var slots = fields.FindProperty("modeSlots"); slots.arraySize = 4;
        for (int i = 0; i < 4; i++)
        {
            var slot = Panel("Slot_" + (i + 1), modes.transform, 16 + i * 85, 110, 79, 104,
                Sprite(i < 2 ? "Panel_Claimed" : "Panel_Pending", AchievementArt));
            slots.GetArrayElementAtIndex(i).objectReferenceValue = slot;
            if (i < 2)
            {
                var avatar = Avatar("Avatar", slot.transform, 18, 4, 44, Palette[i == 0 ? 1 : 0]);
                Label("Text_Initial", avatar.transform, 1, 1, 42, 41, i == 0 ? "Y" : "R", 21);
                Label("Text_Player", slot.transform, 1, 48, 77, 22, i == 0 ? "你" : "RAFA", 15);
                Label("Text_Ready", slot.transform, 1, 69, 77, 19, "就绪", 12).color = Lime;
            }
        }
        var race = Action("Button_TeamRace_Disabled", modes.transform, 16, 223, 336, 72, "Gold", "团队赛  ▶", 30);
        race.interactable = false;
        race.transition = Selectable.Transition.None;
        Label("Text_MatchmakingStatus", modes.transform, 13, 296, 342, 27, "联机匹配暂未开放", 15).color = Soft;

        var goal = Panel("WeeklyGoal", overview, 0, 466, 369, 72, Sprite("Panel_Pending", AchievementArt));
        Label("Icon_Star", goal.transform, 12, 9, 43, 47, "★", 32).color = Gold;
        Label("Text_Goal", goal.transform, 64, 10, 227, 26, "每周团队目标", 19, TextAnchor.MiddleLeft);
        Label("Text_Progress", goal.transform, 64, 35, 235, 22, "赢得 50 场团队赛 · 34/50", 13, TextAnchor.MiddleLeft).color = Soft;
        Label("Text_Percent", goal.transform, 302, 15, 55, 32, "68%", 20).color = Gold;
    }

    private static void BuildRoster(RectTransform layout, SerializedObject fields)
    {
        var panel = Panel("MemberPanel", layout, 410, 91, 418, 614, Sprite("Panel_Pending", AchievementArt));
        Set(fields, "memberTitle", Label("Text_Title", panel.transform, 13, 11, 290, 36, "成员 · 5/20", 23, TextAnchor.MiddleLeft));
        var recruit = Action("Button_Recruit_Disabled", panel.transform, 318, 12, 86, 43, "Green", "+ 招募", 16);
        recruit.interactable = false;
        recruit.transition = Selectable.Transition.None;
        Set(fields, "search", Input("Input_MemberSearch", panel.transform, 13, 58, 391, 42, "搜索玩家名称或 ID…", false, 40));
        var list = Rect("Roster", panel.transform, 13, 108, 391, 476);
        var rows = fields.FindProperty("rows"); rows.arraySize = 6;
        for (int i = 0; i < rows.arraySize; i++)
        {
            var data = rows.GetArrayElementAtIndex(i);
            var row = Panel($"Row_Player{i + 1:00}", list, 0, i * 66, 391, 63, Sprite("Panel_Pending", AchievementArt));
            Slot(data, "root", row.gameObject);
            Slot(data, "backdrop", row);
            var avatar = Avatar("Avatar", row.transform, 10, 7, 46, Palette[i]);
            Slot(data, "avatar", avatar);
            Slot(data, "initial", Label("Text_Initial", avatar.transform, 1, 1, 44, 43, "", 19));
            Slot(data, "statusDot", Avatar("StatusDot", row.transform, 42, 39, 16, Cyan));
            Slot(data, "flag", ArtIcon("Icon_Flag", row.transform, 65, 10, 30, 23, null));
            Slot(data, "title", Label("Text_Name", row.transform, 99, 5, 84, 30, "", 16, TextAnchor.MiddleLeft));
            Slot(data, "status", Label("Text_Status", row.transform, 66, 30, 127, 24, "", 12, TextAnchor.MiddleLeft));
            var role = Skin("RoleBadge", row.transform, 181, 12, 66, 24, "Gold");
            Slot(data, "role", Label("Text_Role", role.transform, 2, 0, 62, 19, "", 10));
            Icon("Icon_Trophy", row.transform, 203, 33, 16, 17, "Trophy");
            Slot(data, "points", Label("Text_Trophies", row.transform, 218, 28, 49, 25, "", 14, TextAnchor.MiddleLeft));
            var chat = Action("Button_Message", row.transform, 267, 14, 53, 36, "Blue", "聊天", 13);
            var invite = Action("Button_Invite", row.transform, 324, 14, 55, 36, "Green", "邀请", 13);
            invite.transition = Selectable.Transition.None;
            Slot(data, "chat", chat);
            Slot(data, "invite", invite);
            Slot(data, "inviteLabel", invite.GetComponentInChildren<Text>());
            row.gameObject.SetActive(i < 5);
        }
        var empty = Label("Text_NoResults", list, 9, 54, 371, 42, "未找到玩家", 19);
        empty.gameObject.SetActive(false);
        Set(fields, "emptyMembers", empty);
    }

    private static void BuildChat(RectTransform layout, SerializedObject fields)
    {
        var panel = Panel("ChatPanel", layout, 846, 91, 412, 614, Sprite("Panel_Pending", AchievementArt));
        Label("Text_Title", panel.transform, 14, 8, 75, 36, "聊天", 22, TextAnchor.MiddleLeft);
        Set(fields, "teamChannel", Action("Button_TeamChannel", panel.transform, 79, 12, 64, 37, "Gold", "车队", 15));
        var direct = Action("Button_DirectChannel", panel.transform, 151, 12, 84, 37, "Blue", "SOFIA", 15);
        Set(fields, "dmChannel", direct);
        Set(fields, "dmLabel", direct.GetComponentInChildren<Text>());
        var history = Panel("MessageHistory", panel.transform, 13, 55, 386, 409, Sprite("Panel_Streak", DailyArt));
        var rows = fields.FindProperty("chatRows"); rows.arraySize = 5;
        for (int i = 0; i < rows.arraySize; i++)
        {
            var data = rows.GetArrayElementAtIndex(i);
            var row = Rect($"Message_{i + 1:00}", history.transform, 8, 11 + i * 77, 370, 72);
            Slot(data, "root", row.gameObject);
            var incoming = Rect("Incoming", row, 0, 0, 370, 72);
            var outgoing = Rect("Outgoing", row, 0, 0, 370, 72);
            Slot(data, "incoming", incoming.gameObject);
            Slot(data, "outgoing", outgoing.gameObject);
            outgoing.gameObject.SetActive(false);
            var avatar = Avatar("Avatar", incoming, 3, 21, 37, Red);
            Slot(data, "avatar", avatar);
            Slot(data, "initial", Label("Text_Initial", avatar.transform, 1, 0, 35, 35, "", 16));
            Slot(data, "sender", Label("Text_Sender", incoming, 47, 0, 288, 18, "", 12, TextAnchor.MiddleLeft));
            var bubble = Panel("Bubble", incoming, 47, 18, 279, 50, Sprite("Panel_Paper", ShopArt));
            Slot(data, "text", Plain("Text_Message", bubble.transform, 10, 3, 259, 40, "", 15));
            var self = Avatar("Avatar", outgoing, 328, 21, 37, Palette[1]);
            Label("Text_Initial", self.transform, 1, 0, 35, 35, "Y", 16);
            Slot(data, "ownSender", Label("Text_Sender", outgoing, 20, 0, 299, 18, "", 12, TextAnchor.MiddleRight));
            var ownBubble = Panel("Bubble", outgoing, 41, 18, 279, 50, Sprite("Panel_Paper", ShopArt));
            ownBubble.color = Gold;
            Slot(data, "ownText", Plain("Text_Message", ownBubble.transform, 10, 3, 259, 40, "", 15));
        }
        var empty = Label("Text_EmptyChat", history.transform, 13, 46, 360, 39, "暂无消息", 18);
        empty.gameObject.SetActive(false); Set(fields, "emptyChat", empty);
        string[] captions = { "GG!", "加入我的比赛吗？", "漂亮的漂移！", "准备好了！" };
        int[] lefts = { 14, 71, 213, 14 }, widths = { 53, 136, 128, 102 };
        var quick = fields.FindProperty("phrases"); quick.arraySize = captions.Length;
        for (int i = 0; i < captions.Length; i++)
            quick.GetArrayElementAtIndex(i).objectReferenceValue = Action("Button_Quick" + (i + 1), panel.transform,
                lefts[i], i == 3 ? 507 : 472, widths[i], 34, "Purple", captions[i], 13);
        Set(fields, "composer", Input("Input_Message", panel.transform, 13, 550, 305, 45, "输入本地测试消息…", true, 80));
        Set(fields, "send", Action("Button_Send", panel.transform, 325, 549, 74, 50, "Green", "发送", 16));
    }

    private static void BuildSampleData(SerializedObject fields)
    {
        string[] team = { "RAFA", "YOU", "MEI", "LUKAS", "ANA" };
        string[] friends = { "SOFIA", "KENJI", "LEO", "CAMILA", "MARCO", "ZHANG" };
        FillRoster(fields.FindProperty("members"), team,
            new[] { "BR", "US", "CN", "DE", "ES" }, new[] { "3,210", "1,240", "2,880", "2,150", "1,960" }, false);
        FillRoster(fields.FindProperty("friends"), friends,
            new[] { "AR", "JP", "FR", "MX", "IT", "CN" }, new[] { "2,440", "3,005", "1,180", "1,720", "2,600", "980" }, true);
        FillHistory(fields.FindProperty("teamExamples"),
            new[] { "RAFA", "MEI", "", "RAFA", "LUKAS" }, new[] { "R", "M", "", "R", "L" },
            new[] { "团队赛 5 分钟后开始，谁参加？", "我换上新轮胎了！", "算我一个。摩纳哥？", "是的，过隧道后再用氮气。", "上一场团队赛打得漂亮！" }, 14);
        FillHistory(fields.FindProperty("friendExamples"), new[] { "SOFIA", "" }, new[] { "S", "" },
            new[] { "待会儿想来一场单挑吗？", "好，团队赛结束后见。" }, 40);
        FillPrefabPreview(fields);
    }

    private static void FillPrefabPreview(SerializedObject fields)
    {
        var sample = fields.FindProperty("members");
        var rows = fields.FindProperty("rows");
        for (int i = 0; i < sample.arraySize; i++)
        {
            var member = sample.GetArrayElementAtIndex(i);
            var row = rows.GetArrayElementAtIndex(i);
            View<Text>(row, "initial").text = Value(member, "initial");
            View<Text>(row, "title").text = i == 1 ? "你" : Value(member, "title");
            View<Text>(row, "status").text = Value(member, "status");
            View<Text>(row, "status").color = member.FindPropertyRelative("statusColor").colorValue;
            View<Text>(row, "points").text = Value(member, "points");
            View<Image>(row, "flag").sprite = View<Sprite>(member, "flag");
            var role = View<Text>(row, "role");
            role.text = Value(member, "role");
            role.transform.parent.gameObject.SetActive(role.text.Length > 0);
        }
        var messages = fields.FindProperty("teamExamples");
        var chat = fields.FindProperty("chatRows");
        for (int i = 0; i < messages.arraySize; i++)
        {
            var sampleMessage = messages.GetArrayElementAtIndex(i);
            var row = chat.GetArrayElementAtIndex(i);
            bool own = sampleMessage.FindPropertyRelative("own").boolValue;
            View<GameObject>(row, "incoming").SetActive(!own);
            View<GameObject>(row, "outgoing").SetActive(own);
            View<Text>(row, own ? "ownSender" : "sender").text =
                (own ? "你" : Value(sampleMessage, "sender")) + " · " + Value(sampleMessage, "time");
            View<Text>(row, own ? "ownText" : "text").text = Value(sampleMessage, "body");
            View<Text>(row, "initial").text = Value(sampleMessage, "initial");
            View<Image>(row, "avatar").color = sampleMessage.FindPropertyRelative("color").colorValue;
        }
    }

    private static void FillRoster(SerializedProperty fields, string[] names, string[] flags, string[] points, bool friends)
    {
        fields.arraySize = names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            var item = fields.GetArrayElementAtIndex(i);
            bool self = !friends && i == 1, offline = i >= 4, racing = friends ? i == 1 : i == 3;
            Str(item, "title", names[i]); Str(item, "id", (10001 + i + (friends ? 10 : 0)).ToString());
            Str(item, "initial", names[i].Substring(0, 1)); Str(item, "points", points[i]);
            Str(item, "status", offline ? "离线" : racing ? "比赛中" : friends ? "在线" : "在团队大厅");
            Str(item, "role", !friends && i < 2 ? i == 0 ? "队长" : "副队长" : "");
            item.FindPropertyRelative("self").boolValue = self; item.FindPropertyRelative("offline").boolValue = offline;
            item.FindPropertyRelative("color").colorValue = Palette[(i + (friends ? 5 : 0)) % Palette.Length];
            item.FindPropertyRelative("statusColor").colorValue = offline ? Muted : racing ? Gold : friends ? Lime : Cyan;
            Slot(item, "flag", Sprite("Flag_" + flags[i], "Assets/UI/Ranking/Textures/"));
        }
    }

    private static void FillHistory(SerializedProperty fields, string[] senders, string[] initials, string[] bodies, int firstMinute)
    {
        fields.arraySize = senders.Length;
        for (int i = 0; i < senders.Length; i++)
        {
            var message = fields.GetArrayElementAtIndex(i);
            Str(message, "sender", senders[i]); Str(message, "initial", initials[i]); Str(message, "body", bodies[i]);
            Str(message, "time", $"{(firstMinute == 40 ? 19 : 20)}:{firstMinute + (i + 1) / 2:00}");
            message.FindPropertyRelative("own").boolValue = senders[i] == "";
            message.FindPropertyRelative("localize").boolValue = true;
            message.FindPropertyRelative("color").colorValue =
                senders[i] == "MEI" ? Palette[2] : senders[i] == "LUKAS" ? Palette[3] : senders[i] == "SOFIA" ? Palette[5] : Red;
        }
    }

    private static InputField Input(string name, Transform parent, int x, int y, int w, int h, string prompt, bool light, int limit)
    {
        var image = Panel(name, parent, x, y, w, h, Sprite(light ? "Panel_Paper" : "Panel_Streak", light ? ShopArt : DailyArt));
        image.raycastTarget = true;
        var input = image.gameObject.AddComponent<InputField>();
        input.targetGraphic = image;
        input.characterLimit = limit;
        input.textComponent = Plain("Text_Value", input.transform, 12, 1, w - 24, h - 4, "", 16, light ? Ink : Color.white);
        input.placeholder = Plain("Text_Placeholder", input.transform, 12, 1, w - 24, h - 4, prompt, 15,
            light ? new Color32(91,83,122,255) : Muted);
        input.textComponent.supportRichText = false;
        input.textComponent.resizeTextForBestFit = false;
        return input;
    }

    private static Text Plain(string name, Transform parent, int x, int y, int w, int h, string value, int size, Color? color = null)
    {
        var label = Label(name, parent, x, y, w, h, value, size, TextAnchor.MiddleLeft);
        label.color = color ?? Ink;
        label.supportRichText = false;
        Object.DestroyImmediate(label.GetComponent<Outline>());
        return label;
    }
    private static void Bar(Transform parent, int x, int y, int w, int h, float value)
    {
        var track = Image("Progress_Track", parent, x, y, w, h, Sprite("Bar_Track", AchievementArt));
        var fill = Image("Image_Fill", track.transform, 2, 2, w - 4, h - 4, Sprite("Fill_Gold", AchievementArt));
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        fill.fillAmount = value;
    }
    private static Image Avatar(string name, Transform parent, float x, float y, int size, Color color)
    {
        var frame = ArtIcon(name, parent, x, y, size, size, Sprite("Marker_Circle", ProfileArt));
        var tint = ArtIcon("Image_Color", frame.transform, 0, 0, size, size, Sprite("Marker_Fill", ProfileArt));
        tint.color = color;
        return tint;
    }
    private static Button Action(string name, Transform parent, int x, int y, int w, int h, string skin, string label, int size)
    {
        var button = Button(name, parent, x, y, w, h, skin);
        Label("Text_Label", button.transform, 2, 0, w - 4, h - 6, label, size);
        return button;
    }
    private static Image Panel(string name, Transform parent, int x, int y, int w, int h, Sprite sprite)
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
    private static void Raw(string name, Transform parent, string path, Color color)
    {
        var image = Rect(name, parent, 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
        image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        image.color = color; image.raycastTarget = false;
    }
    private static void Set(SerializedObject fields, string key, Object value) => fields.FindProperty(key).objectReferenceValue = value;
    private static void Slot(SerializedProperty fields, string key, Object value) => fields.FindPropertyRelative(key).objectReferenceValue = value;
    private static void Str(SerializedProperty fields, string key, string value) => fields.FindPropertyRelative(key).stringValue = value;
    private static string Value(SerializedProperty fields, string key) => fields.FindPropertyRelative(key).stringValue;
    private static T View<T>(SerializedProperty fields, string key) where T : Object =>
        (T)fields.FindPropertyRelative(key).objectReferenceValue;
}
