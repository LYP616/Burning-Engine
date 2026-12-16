using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class RaceHudController : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private CanvasGroup pitBanner;
    [SerializeField] private Text pitDistance;
    [SerializeField] private Button pitButton;
    [SerializeField] private Image nitroFill;
    [SerializeField] private Image fuelFill;
    [SerializeField] private Text fuelText;
    [SerializeField] private Text speedText;
    [SerializeField] private Text gearText;
    [SerializeField] private Text clockText;
    [SerializeField] private Text lapTimeText;
    [SerializeField] private Text directionText;
    [SerializeField] private Text conditionText;
    [SerializeField] private RectTransform overviewPlayerDot;
    [SerializeField] private Text resetHint;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Text pauseLabel;

    [SerializeField] private bool showTestTrackPit = true;

    private Text nitroLabel;
    private Button nitroButton;
    private RectTransform instruments;
    private float rightOffset;
    private bool leftSide;
    private Color nitroColor;
    private RaceStartCountdown countdown;
    private AlderRaceHud race;
    private bool pitTriggered;
    private float pitTimer;
    private bool paused;
    private float elapsed;

    private void Awake()
    {
        if (resetButton != null && car != null)
        {
            car.ResetIcon = resetButton.gameObject.AddComponent<HoldResetInput>();
            var label = resetButton.GetComponentInChildren<Text>();
            if (label) { label.text = UiLanguage.Text("长按复位"); label.resizeTextForBestFit = true; }
        }
        if (car != null) countdown = car.GetComponent<RaceStartCountdown>();
        race = FindObjectOfType<AlderRaceHud>();
        var conditionView = GetComponentInChildren<RaceConditionView>(true);
        if (conditionView) conditionView.Bind(car, race);
        var controls = GetComponentInChildren<DesktopControlHint>(true);
        if (controls) controls.Bind(car, race != null);
        if (race && pitDistance)
        {
            pitDistance.resizeTextForBestFit = true;
            pitDistance.resizeTextMinSize = Mathf.Min(18, pitDistance.fontSize);
            pitDistance.resizeTextMaxSize = pitDistance.fontSize;
        }
        if (pauseButton != null) pauseButton.onClick.AddListener(TogglePause);
        if (pauseLabel != null) pauseLabel.text = PcPlayerWindow.PauseKeyLabel;
        if (pitButton)
        {
            pitButton.interactable = false;
            pitButton.onClick.AddListener(() => race?.Pit?.TryEnter());
        }
        if (nitroFill && car && race)
        {
            nitroColor = nitroFill.color;
            var group = nitroFill.transform.parent;
            instruments = (RectTransform)group;
            rightOffset = instruments.anchoredPosition.x;
            nitroLabel = group.Find("Text_NitroLabel").GetComponent<Text>();
            nitroLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 398f);
            nitroLabel.alignment = TextAnchor.MiddleLeft;
            nitroButton = group.gameObject.AddComponent<Button>();
            nitroButton.navigation = new Navigation { mode = Navigation.Mode.None };
            nitroButton.targetGraphic = group.Find("NitroBackground").GetComponent<Image>();
            nitroButton.onClick.AddListener(car.RequestNitro);
        }
        if (pitBanner != null) pitBanner.alpha = 0f;
        if (pitBanner != null) pitBanner.blocksRaycasts = false;
    }

    private void Update()
    {
        if (Keyboard.current != null)
        {
            if (PcPlayerWindow.PausePressed(Keyboard.current)) TogglePause();
            if (paused && Keyboard.current.qKey.wasPressedThisFrame)
            {
                ExitToLobby();
                return;
            }
            if (!paused && race && race.Pit && Keyboard.current.eKey.wasPressedThisFrame)
                race.Pit.TryEnter();
        }

        if (car == null) return;
        if (race) elapsed = race.PlayerTime;
        else if (countdown != null ? countdown.HasStarted : car.CanDrive) elapsed += Time.deltaTime;
        int minutes = Mathf.FloorToInt(elapsed / 60f);
        float seconds = elapsed - minutes * 60f;
        string timeValue = minutes.ToString("00") + ":" + seconds.ToString("00.00");
        if (clockText != null) clockText.text = timeValue;
        if (lapTimeText != null) lapTimeText.text = UiLanguage.Text("本圈 ") + timeValue;
        if (speedText != null) speedText.text = Mathf.RoundToInt(car.SpeedKmh).ToString("000");
        if (gearText != null) gearText.text = car.GearLabel;
        if (fuelFill != null) fuelFill.fillAmount = car.FuelNormalized;
        if (fuelText != null) fuelText.text = UiLanguage.Text("燃油 ") + Mathf.RoundToInt(car.FuelNormalized * 100f) + "%";
        if (conditionText != null) conditionText.text = paused ? race && race.PlayerFinished ? UiLanguage.Format("{0} 继续结算", PcPlayerWindow.PauseKeyLabel) : UiLanguage.Text("Q 返回大厅") :
            race && race.PlayerFinished ? UiLanguage.Text("已完赛") : car.NeedsReset ? UiLanguage.Text("需要复位") : UiLanguage.Text("车身正常");
        if (directionText != null)
        {
            float heading = Mathf.Repeat(car.transform.eulerAngles.y, 360f);
            string cardinal = heading < 45f || heading >= 315f ? UiLanguage.Text("北") :
                heading < 135f ? UiLanguage.Text("东") : heading < 225f ? UiLanguage.Text("南") : UiLanguage.Text("西");
            directionText.text = UiLanguage.Text("方向 ") + cardinal + " ↑";
        }
        if (overviewPlayerDot != null)
        {
            float x = Mathf.InverseLerp(-41f, 41f, car.transform.position.x);
            float z = Mathf.InverseLerp(-31f, 31f, car.transform.position.z);
            overviewPlayerDot.anchoredPosition = new Vector2(58f + x * 190f, -(65f + z * 112f));
        }
        if (nitroFill != null)
        {
            float charge = car.NitroChargeNormalized;
            if (nitroButton)
            {
                nitroButton.interactable = car.NitroAvailable && !paused;
                nitroLabel.text = car.NitroLabel;
                nitroFill.color = nitroButton.interactable ? nitroColor : new Color32(144, 151, 173, 255);
                nitroLabel.color = nitroButton.interactable ? Color.white : new Color32(179, 184, 202, 255);
            }
            nitroFill.fillAmount = charge;
            // Unity renders a sprite-less Image as a plain quad regardless of fillAmount.
            if (nitroFill.overrideSprite == null)
                nitroFill.rectTransform.localScale = new Vector3(charge, 1f, 1f);
        }
        if (resetHint != null)
            resetHint.color = car.NeedsReset ? Color.white : new Color(1f, 1f, 1f, 0.38f);
        if (resetButton != null)
            resetButton.GetComponent<Image>().color = car.NeedsReset ?
                new Color32(214, 82, 61, 230) : new Color32(70, 70, 70, 85);

        if (race)
        {
            bool show = !paused && race.Pit && race.Pit.ShowApproach;
            if (pitButton) pitButton.interactable = show;
            if (show && pitDistance) pitDistance.text = race.Pit.ApproachText();
            if (pitBanner)
            {
                pitBanner.alpha = show ? 1f : 0f;
                pitBanner.interactable = show;
                pitBanner.blocksRaycasts = show;
            }
            return;
        }

        // The simple test track uses a timed demonstration instead of a pit lane.
        if (showTestTrackPit && !pitTriggered && car.CanDrive && elapsed >= 8f)
        {
            pitTriggered = true;
            pitTimer = 6f;
        }
        if (pitTimer > 0f)
        {
            pitTimer -= Time.deltaTime;
            if (pitBanner != null)
            {
                pitBanner.alpha = Mathf.Min(1f, pitTimer / 1.1f) *
                    (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
                pitBanner.blocksRaycasts = true;
            }
        }
        else if (pitBanner != null)
        {
            pitBanner.alpha = 0f;
            pitBanner.blocksRaycasts = false;
        }
    }

    private void LateUpdate()
    {
        // Keep the car and the next corner visible when the overview passes
        // behind the condition panel. A margin prevents flickering at the edge.
        if (!instruments || !car || Application.isMobilePlatform) return;
        var camera = Camera.main;
        if (!camera) return;
        var point = camera.WorldToViewportPoint(car.transform.position);
        bool moveLeft = point.x > (leftSide ? .61f : .69f) && point.y < (leftSide ? .53f : .44f);
        if (leftSide == moveLeft) return;
        leftSide = moveLeft;
        instruments.anchorMin = instruments.anchorMax = new Vector2(leftSide ? 0f : 1f, 0f);
        instruments.anchoredPosition = new Vector2(leftSide ? -rightOffset : rightOffset, instruments.anchoredPosition.y);
    }

    private void ExitToLobby()
    {
        // The player has already finished. Let any pit guidance and the last rivals finish.
        if (race && race.PlayerFinished)
        {
            TogglePause();
            return;
        }
        if (countdown && countdown.HasStarted)
            RacingSeries.FinishRace(0, elapsed, false, race?.RivalRanks(false));
        else
            RacingSeries.CancelRaceStart();

        TogglePause();
        CanvasScreenSwitcher.OpenLobby();
    }

    private void TogglePause()
    {
        paused = !paused;
        Time.timeScale = paused ? 0f : 1f;
        if (pauseLabel != null) pauseLabel.text = paused ? UiLanguage.Text("继续") : PcPlayerWindow.PauseKeyLabel;
    }

    private void OnDestroy()
    {
        if (pauseButton != null) pauseButton.onClick.RemoveListener(TogglePause);
        if (paused) Time.timeScale = 1f;
    }
}

