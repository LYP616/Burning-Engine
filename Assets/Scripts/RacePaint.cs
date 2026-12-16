using System.Collections.Generic;
using UnityEngine;

// Recolour the livery without tinting black tyres, glass or the white decals.
// The same shader can then display dents without replacing the selected paint.
internal sealed class RacePaint : MonoBehaviour
{
    private readonly List<Material> instances = new List<Material>();

    internal static void Apply(Transform root, Color colour)
    {
        if (!root.TryGetComponent<RacePaint>(out var paint))
        {
            paint = root.gameObject.AddComponent<RacePaint>();
            paint.Prepare(root);
        }
        foreach (var material in paint.instances) material.SetColor("_Livery", colour);
    }

    private void Prepare(Transform root)
    {
        var shader = Resources.Load<Shader>("RaceBodyDamage");
        if (!shader) return;
        var copies = new Dictionary<Material, Material>();
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                var source = slots[i];
                if (!source || source.shader.name != "Standard" || source.GetFloat("_Mode") != 0f) continue;
                if (!copies.TryGetValue(source, out var copy))
                {
                    // The AI prefabs have an old colour multiplier on their atlas.
                    // Preserve the untextured rubber and cockpit materials.
                    copy = new Material(source) { shader = shader };
                    if (source.mainTexture) copy.color = Color.white;
                    copies.Add(source, copy);
                    instances.Add(copy);
                }
                slots[i] = copy;
            }
            renderer.sharedMaterials = slots;
        }
    }

    private void OnDestroy()
    {
        foreach (var material in instances) Destroy(material);
    }
}
