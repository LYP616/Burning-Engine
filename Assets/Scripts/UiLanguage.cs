using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UiLanguage
{
    private const string PreferenceKey = "Alder.Language";
    private static Dictionary<string, string> english;
    private static readonly List<Label> labels = new List<Label>();
    public static bool IsEnglish { get; private set; } = true;

    private sealed class Label
    {
        public Text View;
        public string Chinese, English;
        public bool BestFit;
        public int MinSize, MaxSize;

        public void Apply()
        {
            // A controller may have replaced this prefab placeholder with live data.
            if (View.text != Chinese && View.text != English) return;
            View.text = IsEnglish ? English : Chinese;
            bool fit = IsEnglish && !BestFit;
            View.resizeTextMinSize = fit ? Mathf.Max(1, Mathf.FloorToInt(View.fontSize * .65f)) : MinSize;
            View.resizeTextMaxSize = fit ? View.fontSize : MaxSize;
            View.resizeTextForBestFit = IsEnglish || BestFit;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        labels.Clear();
        // Only an explicit Chinese selection overrides the English default.
        IsEnglish = PlayerPrefs.GetString(PreferenceKey, "en") != "zh";
        english = new Dictionary<string, string>(System.StringComparer.Ordinal);
        var table = Resources.Load<TextAsset>("EnglishUi");
        if (table)
        {
            foreach (string line in table.text.Split('\n'))
            {
                int separator = line.IndexOf('\t');
                if (separator < 0) continue;
                string source = line.Substring(0, separator).Replace("\\n", "\n");
                english[source] = line.Substring(separator + 1).TrimEnd('\r').Replace("\\n", "\n").Replace("\\s", " ");
            }
        }
        SceneManager.sceneLoaded -= RegisterScene;
        SceneManager.sceneLoaded += RegisterScene;
    }

    public static string Text(string source) =>
        IsEnglish && source != null && english != null && english.TryGetValue(source, out var value) ? value : source;

    public static string Format(string source, params object[] values) => string.Format(Text(source), values);

    public static void SetEnglish(bool englishSelected)
    {
        if (englishSelected == IsEnglish) return;
        IsEnglish = englishSelected;
        PlayerPrefs.SetString(PreferenceKey, englishSelected ? "en" : "zh");
        labels.RemoveAll(item => !item.View);
        foreach (var label in labels) label.Apply();
    }

    private static void RegisterScene(Scene scene, LoadSceneMode mode)
    {
        labels.RemoveAll(item => !item.View);
        var seen = new HashSet<Text>();
        var inputValues = new HashSet<Text>();
        var sources = new Dictionary<Text, string>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var bindings in root.GetComponentsInChildren<UiTextSources>(true))
                foreach (var entry in bindings.entries)
                    if (entry.view && !string.IsNullOrEmpty(entry.key))
                        sources[entry.view] = entry.key;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                foreach (var input in canvas.GetComponentsInChildren<InputField>(true))
                    inputValues.Add(input.textComponent);
                foreach (var view in canvas.GetComponentsInChildren<Text>(true))
                {
                    if (!seen.Add(view) || inputValues.Contains(view)) continue;
                    if (!sources.TryGetValue(view, out var source)) source = view.text;
                    if (!english.TryGetValue(source, out var translation)) continue;
                    var label = new Label
                    {
                        View = view, Chinese = source, English = translation,
                        BestFit = view.resizeTextForBestFit, MinSize = view.resizeTextMinSize, MaxSize = view.resizeTextMaxSize
                    };
                    labels.Add(label);
                    label.Apply();
                }
            }
        }
    }
}
