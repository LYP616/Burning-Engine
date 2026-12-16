using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class RaceSettings : MonoBehaviour
{
    public VolumeSlider volume, effectsVolume;
    public Button effectsMinus, effectsPlus;
    public Text effectsValue;
    public AudioSource musicSample;
    public Button minus, plus, throttle, reset, back, cancel, confirm;
    public Text volumeValue, throttleHint, saved;
    public CanvasGroup controls;
    public GameObject dialog;
    public AudioSource sample;
    [SerializeField] private InputField nickname;
    [SerializeField] private Button language;
    [SerializeField] private Text pauseKey;
    [SerializeField] private RectTransform throttleKnob;
    [SerializeField] private Sprite throttleOnSkin, throttleOffSkin;
    private MainLobby lobby;
    private CanvasScreenSwitcher menu;
    private bool automatic;
    private float hideSaved;

    private void OnEnable() => FitLayout();
    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!isActiveAndEnabled || !controls || !dialog) return;
        var available = ((RectTransform)transform).rect.size;
        var design = ((RectTransform)controls.transform).sizeDelta;
        if (available.x <= 0 || available.y <= 0 || design.x <= 0 || design.y <= 0) return;
        float scale = Mathf.Min(available.x / design.x, available.y / design.y);
        controls.transform.localScale = dialog.transform.localScale = new Vector3(scale, scale, 1f);
    }

    public void Bind(MainLobby home, CanvasScreenSwitcher owner)
    {
        lobby = home;
        menu = owner;
        home.settings.onClick.AddListener(Open);
        BindVolume(volume, volumeValue, minus, plus, musicSample, AudioChannelVolume.Channel.Music);
        BindVolume(effectsVolume, effectsValue, effectsMinus, effectsPlus, sample, AudioChannelVolume.Channel.Effects);
        throttle.onClick.AddListener(() => {
            automatic=!automatic;
            PlayerPrefs.SetInt("Alder.AutoThrottle",automatic?1:0);
            Draw(); Save();
        });
        back.onClick.AddListener(Close);
        reset.onClick.AddListener(() => Modal(true));
        cancel.onClick.AddListener(() => Modal(false));
        confirm.onClick.AddListener(Defaults);
        language.onClick.AddListener(() =>
        {
            UiLanguage.SetEnglish(!UiLanguage.IsEnglish);
            Draw();
            Save();
        });
        nickname.onEndEdit.AddListener(value =>
        {
            if (value.Trim() == RaceDriverNames.Nickname) return;
            RaceDriverNames.SetNickname(value);
            nickname.SetTextWithoutNotify(RaceDriverNames.Nickname);
            Save();
        });
    }

    private void Open()
    {
        menu.Show(-1);
        gameObject.SetActive(true);
        controls.gameObject.SetActive(true);
        controls.interactable=true;
        controls.blocksRaycasts=true;
        dialog.SetActive(false);
        saved.text="";
        nickname.SetTextWithoutNotify(RaceDriverNames.Nickname);
        automatic=PlayerPrefs.GetInt("Alder.AutoThrottle",0)!=0;
        volume.SetValueWithoutNotify(Mathf.RoundToInt(AudioChannelVolume.Get(AudioChannelVolume.Channel.Music)*20));
        effectsVolume.SetValueWithoutNotify(Mathf.RoundToInt(AudioChannelVolume.Get(AudioChannelVolume.Channel.Effects)*20));
        Draw();
        if (pauseKey) pauseKey.text = PcPlayerWindow.PauseKeyLabel;
        volume.Select();
    }

    private void Draw()
    {
        ShowVolume(volume, volumeValue);
        ShowVolume(effectsVolume, effectsValue);
        var toggleText = throttle.GetComponentInChildren<Text>();
        toggleText.text = UiLanguage.Text(automatic ? "开" : "关");
        if (throttleKnob)
        {
            throttleKnob.anchoredPosition = new Vector2(automatic ? 99 : 10, -4);
            toggleText.rectTransform.anchoredPosition = new Vector2(automatic ? 9 : 51, -1);
        }
        var throttleSkin = automatic ? throttleOnSkin : throttleOffSkin;
        if (throttleSkin) throttle.image.sprite = throttleSkin;
        throttleHint.text = UiLanguage.Text(automatic ? "发车后自动加速" : "按住 W 加速");
        language.GetComponentInChildren<Text>().text = UiLanguage.IsEnglish ? "English" : "简体中文";
    }

    private static void ShowVolume(VolumeSlider slider, Text label)
    {
        label.text = slider.value == 0 ? UiLanguage.Text("静音") : $"{slider.value * 5:0}%";
    }

    private void BindVolume(VolumeSlider slider, Text label, Button decrease, Button increase,
                            AudioSource preview, AudioChannelVolume.Channel channel)
    {
        slider.onValueChanged.AddListener(value => {
            AudioChannelVolume.Set(channel, value / 20f);
            ShowVolume(slider, label);
            if (value == 0) preview.Stop();
            else if (preview.isActiveAndEnabled && !preview.isPlaying) preview.Play();
            if (!slider.Dragging) Save();
        });
        slider.Released = Save;
        decrease.onClick.AddListener(() => slider.value--);
        increase.onClick.AddListener(() => slider.value++);
    }

    private void Save()
    {
        PlayerPrefs.Save();
        saved.text=UiLanguage.Text("设置已保存");
        hideSaved=Time.unscaledTime+1.5f;
    }

    private void Modal(bool open)
    {
        controls.interactable=!open;
        controls.blocksRaycasts=!open;
        dialog.SetActive(open);
        if(open)cancel.Select();else reset.Select();
    }

    private void Defaults()
    {
        AudioChannelVolume.Set(AudioChannelVolume.Channel.Music, 1f);
        AudioChannelVolume.Set(AudioChannelVolume.Channel.Effects, 1f);
        effectsVolume.SetValueWithoutNotify(20);
        volume.SetValueWithoutNotify(20);
        automatic=false;
        PlayerPrefs.SetInt("Alder.AutoThrottle",0);
        UiLanguage.SetEnglish(true);
        Save();
        Modal(false);
        Draw();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        menu.Show(0);
        lobby.settings.Select();
    }

    private void Update()
    {
        if (!Application.isPlaying || !menu) return;
        if(saved.text.Length>0 && Time.unscaledTime>=hideSaved) saved.text="";
        var keys=Keyboard.current;
        if(keys==null) return;
        if(PcPlayerWindow.BackPressed)
        {
            if(dialog.activeSelf) Modal(false); else Close();
        }
        else if(keys.tabKey.wasPressedThisFrame)
        {
            Selectable[] order=dialog.activeSelf ? new Selectable[]{cancel,confirm} :
                new Selectable[]{volume,minus,plus,effectsVolume,effectsMinus,effectsPlus,throttle,nickname,language,reset,back};
            int i=System.Array.FindIndex(order,s=>s.gameObject==EventSystem.current.currentSelectedGameObject);
            int step=keys.leftShiftKey.isPressed||keys.rightShiftKey.isPressed?-1:1;
            order[(i+step+order.Length)%order.Length].Select();
        }
    }
}
