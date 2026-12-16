using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class AudioChannelVolume : MonoBehaviour
{
    public enum Channel { Effects, Music }
    public Channel channel;
    private AudioSource source;
    private float baseVolume;
    private static event System.Action Changed;

    private static string Key(Channel category) =>
        category == Channel.Music ? "Alder.MusicVolume" : "Alder.EffectsVolume";

    public static float Get(Channel category) =>
        Mathf.Clamp01(PlayerPrefs.GetFloat(Key(category), PlayerPrefs.GetFloat("Alder.Volume", 1f)));

    public static void Set(Channel category, float value)
    {
        PlayerPrefs.SetFloat(Key(category), Mathf.Clamp01(value));
        Changed?.Invoke();
    }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        baseVolume = source.volume;
    }

    private void OnEnable()
    {
        Changed += Apply;
        Apply();
    }

    private void OnDisable() => Changed -= Apply;
    private void Apply() => source.volume = baseVolume * Get(channel);
}
