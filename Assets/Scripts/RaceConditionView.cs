using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Level = RaceCondition.Level;

public sealed class RaceConditionView : MonoBehaviour
{
    public const float PanelHeight = 114f;
    [SerializeField] private GameObject notice;
    [SerializeField] private Text noticeText;

    private sealed class Bar
    {
        private readonly Text label, status;
        private readonly Image fill;
        private readonly string caption;
        private Level previous = (Level)(-1);

        internal Bar(RectTransform parent, Font font, string name, string caption, float y)
        {
            this.caption = caption;
            label = Label(name, parent, font, 16f, y, 87f, TextAnchor.MiddleLeft);
            status = Label(name + "Level", parent, font, 327f, y, 87f, TextAnchor.MiddleRight);
            var track = Block(name + "Track", parent, 110f, y + 8f, 210f, 16f, new Color32(8, 6, 35, 235));
            fill = Block(name + "Fill", track.rectTransform, 2f, 2f, 206f, 12f, Color.white);
        }

        internal void Show(float amount, Level level, bool languageChanged)
        {
            fill.rectTransform.localScale = new Vector3(amount, 1f, 1f);
            if (previous == level && !languageChanged) return;
            previous = level;
            label.text = UiLanguage.Text(caption);
            status.text = UiLanguage.Text(level switch
            {
                Level.Great => "极佳", Level.Good => "良好", Level.Bad => "不佳", Level.Critical => "危急",
                Level.Full => "满油", Level.Half => "半箱", Level.Low => "偏低",
                _ => ""
            });
            status.color = fill.color = level switch
            {
                Level.Great or Level.Full => new Color32(111, 248, 182, 255),
                Level.Good or Level.Half => new Color32(137, 215, 255, 255),
                Level.Bad or Level.Low => new Color32(255, 181, 64, 255),
                _ => new Color32(255, 93, 85, 255)
            };
        }
    }

    private Bar damage, tyres, fuel;
    private CarController car;
    private AlderRaceHud race;
    private MaintenanceAlert previousAlerts = (MaintenanceAlert)(-1);
    private int previousPhase = -1;
    private bool previousLanguage;

    public void Bind(CarController driver, AlderRaceHud session)
    {
        car = driver;
        race = session;
        if (damage == null) InstallBars();
        Refresh();
    }

    private void InstallBars()
    {
        // The existing prefab is anchored below NitroCharge. Make room for
        // all three rows above SpeedReadout even in previously baked scenes.
        var panel = (RectTransform)transform;
        var nitro = (RectTransform)panel.parent;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, PanelHeight);
        var speed = nitro.parent.Find("SpeedReadout") as RectTransform;
        if (speed && speed.anchorMax.y == 0f)
        {
            float speedTop = speed.anchoredPosition.y + speed.rect.height * (1f - speed.pivot.y);
            nitro.anchoredPosition = new Vector2(nitro.anchoredPosition.x,
                speedTop + 14f + PanelHeight - panel.anchoredPosition.y + nitro.rect.height * nitro.pivot.y);
        }
        // Show the warning above the nitro display without shifting the bars.
        ((RectTransform)notice.transform).anchoredPosition =
            Vector2.up * (nitro.rect.height + 6f - panel.anchoredPosition.y + 40f);
        noticeText.resizeTextMinSize = 15;
        noticeText.resizeTextMaxSize = 22;
        noticeText.resizeTextForBestFit = true;

        var bars = Block("ConditionBars", panel, 0f, 0f, panel.rect.width, PanelHeight,
            new Color32(19, 14, 50, 218)).rectTransform;
        damage = new Bar(bars, noticeText.font, "Damage", "车损", 7f);
        tyres = new Bar(bars, noticeText.font, "Tires", "车胎", 41f);
        fuel = new Bar(bars, noticeText.font, "Fuel", "燃油", 75f);
    }

    private static RectTransform Rect(string name, RectTransform parent, float x, float y, float w, float h)
    {
        var obj = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static Image Block(string name, RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(string name, RectTransform parent, Font font, float x, float y, float w, TextAnchor align)
    {
        var label = Rect(name, parent, x, y, w, 32f).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = 22;
        label.alignment = align;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = 22;
        label.raycastTarget = false;
        return label;
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (!car) return;
        bool languageChanged = previousLanguage != UiLanguage.IsEnglish;
        damage.Show(car.BodyCondition, RaceCondition.BodyLevel(car.BodyCondition), languageChanged);
        tyres.Show(car.TyreCondition, RaceCondition.TyreLevel(car.TyreCondition), languageChanged);
        fuel.Show(car.FuelNormalized, RaceCondition.FuelLevel(car.FuelNormalized), languageChanged);
        var alerts = car.HasFinishedRace ? MaintenanceAlert.None : car.ConditionAlerts;
        var pit = race ? race.Pit : null;
        int phase = pit && pit.Guiding ? 1 : 0;
        if (alerts != previousAlerts || phase != previousPhase || languageChanged)
        {
            previousAlerts = alerts;
            previousPhase = phase;
            notice.SetActive(alerts != MaintenanceAlert.None);
            if (alerts != MaintenanceAlert.None)
            {
                var reasons = new List<string>(3);
                if ((alerts & MaintenanceAlert.Damage) != 0) reasons.Add(UiLanguage.Text("车身受损"));
                if ((alerts & MaintenanceAlert.Tyres) != 0) reasons.Add(UiLanguage.Text("轮胎磨损"));
                if ((alerts & MaintenanceAlert.Fuel) != 0) reasons.Add(UiLanguage.Text("低燃油"));
                noticeText.text = phase == 1 ? UiLanguage.Text("维修进行中") :
                    UiLanguage.Text("必须进站") + " · " + string.Join(" / ", reasons);
            }
        }
        previousLanguage = UiLanguage.IsEnglish;
    }

}
