using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class TeamPage : MonoBehaviour
{
    [Serializable]
    public struct Member
    {
        public string title, id, initial, status, role, points;
        public Color color, statusColor;
        public Sprite flag;
        public bool self, offline;
    }

    [Serializable]
    private struct MemberRow
    {
        public GameObject root;
        public Image backdrop, avatar, statusDot, flag;
        public Text initial, title, status, role, points, inviteLabel;
        public Button chat, invite;
    }

    [Serializable]
    private struct ChatRow
    {
        public GameObject root, incoming, outgoing;
        public Image avatar;
        public Text initial, sender, text, ownSender, ownText;
    }

    [Serializable]
    public struct Message
    {
        public string sender, initial, body, time;
        public Color color;
        public bool own, localize;
    }

    [SerializeField] private RectTransform layout;
    [SerializeField] private Button back, teamTab, friendsTab, previousMode, nextMode, teamChannel, dmChannel, send;
    [SerializeField] private Button[] phrases;
    [SerializeField] private InputField search, composer;
    [SerializeField] private Text memberTitle, emptyMembers, modeTitle, modeDescription, dmLabel, emptyChat;
    [SerializeField] private Image[] modeSlots;
    [SerializeField] private Sprite gold, blue, green, dark, regularMember, selectedMember;
    [SerializeField] private Member[] members, friends;
    [SerializeField] private MemberRow[] rows;
    [SerializeField] private ChatRow[] chatRows;
    [SerializeField] private Message[] teamExamples, friendExamples;

    private static readonly string[] ModeNames = { "2 对 2", "4 对 4", "接力赛" };
    private static readonly string[] ModeDescriptions = {
        "两队各两人，总分高者获胜。", "两队各四人，总分高者获胜。", "四位车手各跑一圈，用时最短者获胜。"
    };
    private static readonly string[] QuickMessages = { "GG!", "加入我的比赛吗？", "漂亮的漂移！", "准备好了！" };
    private readonly Dictionary<string, List<Message>> conversations = new Dictionary<string, List<Message>>();
    private readonly HashSet<string> invited = new HashSet<string>();
    private readonly List<Member> visible = new List<Member>();
    private const string TeamChannel = "TEAM";
    private const string DefaultDm = "SOFIA";
    private string dm = DefaultDm;
    private string channel = TeamChannel;
    private bool showFriends;
    private int mode;
    private Action returnToProfile;
    private bool bound;

    public void Bind()
    {
        if (bound) return;
        bound = true;
        conversations[TeamChannel] = new List<Message>(teamExamples);
        conversations[DefaultDm] = new List<Message>(friendExamples);
        back.onClick.AddListener(Close);
        teamTab.onClick.AddListener(() => SetList(false));
        friendsTab.onClick.AddListener(() => SetList(true));
        previousMode.onClick.AddListener(() => MoveMode(-1));
        nextMode.onClick.AddListener(() => MoveMode(1));
        teamChannel.onClick.AddListener(() => SelectChannel(TeamChannel));
        dmChannel.onClick.AddListener(() => SelectChannel(dm));
        search.onValueChanged.AddListener(_ => RefreshMembers());
        send.onClick.AddListener(() => Post(composer.text));
        for (int i = 0; i < phrases.Length; i++)
        {
            int index = i;
            phrases[i].onClick.AddListener(() => Post(UiLanguage.Text(QuickMessages[index])));
        }
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            rows[i].chat.onClick.AddListener(() =>
            {
                if (index >= visible.Count) return;
                var member = visible[index];
                SelectChannel(member.self ? TeamChannel : member.title);
            });
            rows[i].invite.onClick.AddListener(() =>
            {
                if (index >= visible.Count) return;
                var member = visible[index];
                if (!member.self && !member.offline) invited.Add(member.id);
                RefreshMembers();
            });
        }
    }

    public void Open(Action onBack)
    {
        returnToProfile = onBack;
        gameObject.SetActive(true);
        search.SetTextWithoutNotify("");
        composer.SetTextWithoutNotify("");
        SetList(false);
        MoveMode(0);
        SelectChannel(TeamChannel);
        back.Select();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        returnToProfile?.Invoke();
        returnToProfile = null;
    }

    private void SetList(bool friendsSelected)
    {
        showFriends = friendsSelected;
        teamTab.image.sprite = showFriends ? blue : gold;
        friendsTab.image.sprite = showFriends ? gold : blue;
        RefreshMembers();
    }

    private void MoveMode(int direction)
    {
        mode = (mode + direction + ModeNames.Length) % ModeNames.Length;
        modeTitle.text = UiLanguage.Text(ModeNames[mode]);
        modeDescription.text = UiLanguage.Text(ModeDescriptions[mode]);
        for (int i = 2; i < modeSlots.Length; i++)
            modeSlots[i].color = new Color(1f, 1f, 1f, mode == 0 ? .54f : 1f);
    }

    private void RefreshMembers()
    {
        var source = showFriends ? friends : members;
        var query = search.text.Trim();
        visible.Clear();
        foreach (var member in source)
        {
            string name = member.self ? RaceDriverNames.Get(0) : member.title;
            if (query.Length == 0 || name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                member.id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) visible.Add(member);
        }
        memberTitle.text = UiLanguage.Format(showFriends ? "好友 · {0}" : "成员 · {0}/20", source.Length);
        emptyMembers.gameObject.SetActive(visible.Count == 0);
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            row.root.SetActive(i < visible.Count);
            if (i >= visible.Count) continue;
            var member = visible[i];
            bool hasInvite = invited.Contains(member.id);
            row.backdrop.sprite = member.self ? selectedMember : regularMember;
            row.avatar.color = member.color;
            row.statusDot.color = member.statusColor;
            row.flag.sprite = member.flag;
            row.initial.text = member.initial;
            row.title.text = member.self ? UiLanguage.Text("你") : member.title;
            row.status.text = UiLanguage.Text(member.status);
            row.status.color = member.statusColor;
            row.role.text = UiLanguage.Text(member.role);
            row.role.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(member.role));
            row.points.text = member.points;
            row.invite.interactable = !member.self && !member.offline && !hasInvite;
            row.invite.image.sprite = row.invite.interactable ? green : dark;
            row.inviteLabel.text = UiLanguage.Text(member.self ? "你" : hasInvite ? "已模拟" : "邀请");
        }
    }

    private void SelectChannel(string selected)
    {
        channel = selected;
        if (channel != TeamChannel) dm = selected;
        if (!conversations.ContainsKey(channel)) conversations.Add(channel, new List<Message>());
        dmLabel.text = dm;
        teamChannel.image.sprite = channel == TeamChannel ? gold : blue;
        dmChannel.image.sprite = channel == TeamChannel ? blue : gold;
        composer.SetTextWithoutNotify("");
        RefreshChat();
    }

    private void Post(string body)
    {
        body = body.Trim();
        if (body.Length == 0) return;
        var messages = conversations[channel];
        messages.Add(new Message { body = body, own = true, time = DateTime.Now.ToString("HH:mm") });
        if (messages.Count > 60) messages.RemoveAt(0);
        composer.SetTextWithoutNotify("");
        RefreshChat();
    }

    private void RefreshChat()
    {
        var messages = conversations[channel];
        int start = Mathf.Max(0, messages.Count - chatRows.Length);
        emptyChat.gameObject.SetActive(messages.Count == 0);
        for (int i = 0; i < chatRows.Length; i++)
        {
            int index = i + start;
            var row = chatRows[i];
            row.root.SetActive(index < messages.Count);
            if (index >= messages.Count) continue;
            var message = messages[index];
            row.incoming.SetActive(!message.own);
            row.outgoing.SetActive(message.own);
            string body = message.localize ? UiLanguage.Text(message.body) : message.body;
            if (message.own)
            {
                row.ownSender.text = UiLanguage.Text("你") + " · " + message.time;
                row.ownText.text = body;
            }
            else
            {
                row.sender.text = message.sender + " · " + message.time;
                row.initial.text = message.initial;
                row.avatar.color = message.color;
                row.text.text = body;
            }
        }
    }

    private void Update()
    {
        if (Application.isPlaying && returnToProfile != null && !search.isFocused && !composer.isFocused &&
            PcPlayerWindow.BackPressed) Close();
    }

    private void OnEnable() => Fit();
    private void OnRectTransformDimensionsChange() => Fit();
    private void Fit()
    {
        if (!layout || !(transform is RectTransform viewport)) return;
        var area = viewport.rect.size;
        var design = layout.sizeDelta;
        if (area.x <= 0 || area.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(area.x / design.x, area.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1);
    }
}
