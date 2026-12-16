using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class LobbyShowcase : MonoBehaviour
{
    [System.Serializable]
    public struct Entry
    {
        public string title, category;
        public Sprite art;
    }

    public RectTransform layout;
    public Button carsTab, pilotsTab, previous, next;
    public Sprite selectedTab, idleTab;
    public Entry[] cars, pilots;
    public Image artwork;
    public GameObject livePreview;
    public Text itemTitle, itemCategory;
    public Image[] pagination;

    private int carIndex, pilotIndex;
    private bool showingPilots;
    private bool english, formula;

    private void Awake()
    {
        if (!Application.isPlaying) return;
        carsTab.onClick.AddListener(() => Show(false));
        pilotsTab.onClick.AddListener(() => Show(true));
        previous.onClick.AddListener(() => Step(-1));
        next.onClick.AddListener(() => Step(1));
        Refresh();
    }

    private void OnEnable()
    {
        FitLayout();
        if (Application.isPlaying) Refresh();
    }

    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout || !(transform is RectTransform viewport)) return;
        var area = viewport.rect.size;
        var design = layout.sizeDelta;
        if (area.x <= 0f || area.y <= 0f || design.x <= 0f || design.y <= 0f) return;
        float scale = Mathf.Min(area.x / design.x, area.y / design.y);
        layout.localScale = new Vector3(scale, scale, 1f);
    }

    private void Update()
    {
        if (Application.isPlaying && (english != UiLanguage.IsEnglish || formula != LobbyVehicleSwitcher.UsesFormula)) Refresh();
    }

    private void Show(bool pilotsTabSelected)
    {
        showingPilots = pilotsTabSelected;
        Refresh();
    }

    private void Step(int direction)
    {
        if (showingPilots) pilotIndex = (pilotIndex + direction + pilots.Length) % pilots.Length;
        else carIndex = (carIndex + direction + cars.Length) % cars.Length;
        Refresh();
    }

    private void Refresh()
    {
        if (cars == null || cars.Length == 0 || pilots == null || pilots.Length == 0) return;
        var entries = showingPilots ? pilots : cars;
        int index = showingPilots ? pilotIndex : carIndex;
        var entry = entries[index];
        bool live = !showingPilots && !entry.art;
        carsTab.image.sprite = showingPilots ? idleTab : selectedTab;
        pilotsTab.image.sprite = showingPilots ? selectedTab : idleTab;
        artwork.sprite = entry.art;
        artwork.gameObject.SetActive(!live);
        livePreview.SetActive(live);
        formula = LobbyVehicleSwitcher.UsesFormula;
        itemTitle.text = live ? LobbyVehicleSwitcher.ModelName.ToUpperInvariant() : entry.title;
        itemCategory.text = UiLanguage.Text(entry.category);
        for (int i = 0; i < pagination.Length; i++)
        {
            pagination[i].gameObject.SetActive(i < entries.Length);
            pagination[i].color = i == index ? new Color32(255, 218, 68, 255) : new Color32(124, 116, 160, 255);
        }
        english = UiLanguage.IsEnglish;
    }
}