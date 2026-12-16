using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public sealed class DesktopControlHint : MonoBehaviour
{
    [SerializeField] private Text autoThrottleLabel;
    [SerializeField] private Text driftKeyLabel;
    [SerializeField] private GameObject cameraBinding, pitBinding;
    private CanvasGroup visibility;
    private CarController car;
    private bool automatic, english, firstUpdate = true;

    public void Bind(CarController player, bool alderControls)
    {
        car = player;
        visibility = GetComponent<CanvasGroup>();
        firstUpdate = true;
        // The prefab owns all visual objects; binding only changes existing UI state.
        if (cameraBinding) cameraBinding.SetActive(alderControls);
        if (pitBinding) pitBinding.SetActive(alderControls);
        Refresh();
        FitWidth();
    }

    private void OnRectTransformDimensionsChange() => FitWidth();

    private void FitWidth()
    {
        if (!(transform.parent is RectTransform available)) return;
        float width = ((RectTransform)transform).sizeDelta.x;
        if (available.rect.width <= 0f || width <= 0f) return;
        float scale = Mathf.Clamp(available.rect.width / width, .1f, 1f);
        if (!Mathf.Approximately(transform.localScale.x, scale))
            transform.localScale = new Vector3(scale, scale, 1f);
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        if (!visibility) return;
        bool show = car && car.ShowDesktopControlHints;
        float alpha = show ? 1f : 0f;
        if (visibility.alpha != alpha) visibility.alpha = alpha;
        if (!show ||
            (!firstUpdate && automatic == car.AutoThrottleEnabled && english == UiLanguage.IsEnglish)) return;
        firstUpdate = false;
        automatic = car.AutoThrottleEnabled;
        english = UiLanguage.IsEnglish;
        if (autoThrottleLabel)
            autoThrottleLabel.text = UiLanguage.Format("自动油门 {0}", UiLanguage.Text(automatic ? "开" : "关"));
        if (driftKeyLabel)
            driftKeyLabel.text = car.UsesTapDrift ? UiLanguage.Text("点 S / 再按 W") : "S + A / D";
    }
}
