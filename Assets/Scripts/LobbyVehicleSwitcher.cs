using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyVehicleSwitcher : MonoBehaviour
{
    [SerializeField] private GameObject vehicleModel;
    [SerializeField] private GameObject formulaModel;
    private GameObject formulaPreview;
    private const string FormulaKey = "Alder.Formula";
    public static bool UsesFormula => PlayerPrefs.GetInt(FormulaKey) == 1;
    public static string ModelName => UsesFormula ? "Formula" : "MyCar";

    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;

    private int currentIndex;

    private static readonly Color[] Paint = {
        new Color32(243, 47, 46, 255), new Color32(56, 172, 255, 255),
        new Color32(255, 201, 38, 255), new Color32(44, 232, 154, 255)
    };

    public static Color RaceColor(int driverIndex)
    {
        int player = Selected;
        return Paint[driverIndex == 0 ? player : driverIndex == player ? 0 : driverIndex % Paint.Length];
    }

    public static readonly string[] PaintNames = { "经典红", "冰蓝", "鎏金", "薄荷绿" };
    public static int PaintCount => PlayerPrefs.GetInt("Alder.MintPaint",0)==1 ? 4 : 3;
    public static int Selected => Mathf.Clamp(PlayerPrefs.GetInt("Alder.Cosmetic",0),0,PaintCount-1);
    public static bool MintIsNew => PaintCount == 4 && PlayerPrefs.GetInt("Alder.MintPaintNew") == 1;
    public event System.Action Changed;

    public static void MarkMintSeen()
    {
        if (!MintIsNew) return;
        PlayerPrefs.DeleteKey("Alder.MintPaintNew");
        PlayerPrefs.Save();
    }

    public void Preview(int index)
    {
        if (index >= 0 && index < Paint.Length) Show(index);
    }

    public void RestorePreview() => Show(Selected);

    public void ToggleModel()
    {
        if (!formulaModel) return;
        PlayerPrefs.SetInt(FormulaKey, UsesFormula ? 0 : 1);
        PlayerPrefs.Save();
        Show(currentIndex);
        Changed?.Invoke();
    }

    internal static GameObject FitFormula(GameObject prefab, Transform original, BoxCollider chassis)
    {
        // Both prefabs have a ground-level pivot and face +Z. Size from the
        // unrotated model before parenting so the car's grid heading has no effect.
        var model = Instantiate(prefab);
        model.name = prefab.name;
        var parts = model.GetComponentsInChildren<MeshRenderer>();
        var bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        float length = chassis ? chassis.size.z / .98f : 7.13f;
        float scale = length / bounds.size.z;
        model.transform.SetParent(original.parent, false);
        model.transform.localRotation = original.localRotation;
        model.transform.localScale = Vector3.one * scale;
        model.transform.localPosition = original.localPosition - original.localRotation *
            (new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale);
        foreach (var node in model.GetComponentsInChildren<Transform>()) node.gameObject.layer = original.gameObject.layer;
        if (chassis)
        {
            chassis.size = new Vector3(bounds.size.x * scale, chassis.size.y, chassis.size.z);
            original.gameObject.SetActive(false);
        }
        return model;
    }

    public static void ApplyRacePaint(Transform car, int driver) => RacePaint.Apply(car, RaceColor(driver));

    private void Awake()
    {
        if (previousButton != null) previousButton.onClick.AddListener(Previous);
        if (nextButton != null) nextButton.onClick.AddListener(Next);
        Show(Selected);
    }

    private void OnDestroy()
    {
        if (previousButton != null) previousButton.onClick.RemoveListener(Previous);
        if (nextButton != null) nextButton.onClick.RemoveListener(Next);
    }

    private void Previous() => Select(currentIndex - 1);
    private void Next() => Select(currentIndex + 1);

    public void Select(int index)
    {
        Show((index % PaintCount + PaintCount) % PaintCount);
        PlayerPrefs.SetInt("Alder.Cosmetic",currentIndex);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    private void Show(int index)
    {
        currentIndex = index;
        if (!vehicleModel) return;
        bool formula = UsesFormula && formulaModel;
        if (formula && !formulaPreview) formulaPreview = FitFormula(formulaModel, vehicleModel.transform, null);
        vehicleModel.SetActive(!formula);
        if (formulaPreview) formulaPreview.SetActive(formula);
        RacePaint.Apply(formula ? formulaPreview.transform : vehicleModel.transform, Paint[index]);
    }
}
