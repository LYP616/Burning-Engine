using UnityEngine;
using UnityEngine.UI;

// English is authored directly on each Text. Keep the original translation keys
// by reference because different controls can share the same English caption.
[DisallowMultipleComponent]
public sealed class UiTextSources : MonoBehaviour
{
    [System.Serializable]
    public struct Entry
    {
        public Text view;
        public string key;
    }

    [HideInInspector] public Entry[] entries = System.Array.Empty<Entry>();
}
