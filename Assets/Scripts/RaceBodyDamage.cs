using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// Deform the render mesh around the contact point. The wheels and physics rig
// never use the rendered positions, and the imported meshes stay GPU-only.
internal sealed class RaceBodyDamage : IDisposable
{
    private const float CompressionTime = .045f;
    private const float AnimationTime = .26f;
    private static readonly int HitPoint = Shader.PropertyToID("_DamagePoint");
    private static readonly int HitMotion = Shader.PropertyToID("_DamageMotion");

    private readonly Transform car;
    private readonly BoxCollider hull;
    private readonly MeshRenderer[] renderers;
    private readonly Shader shader;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
    private readonly List<Panel> affected = new List<Panel>();
    private ParticleSystem fire;
    private Material fireMaterial;
    private float elapsed = AnimationTime;
    private float depth;
    private float mark;
    private float radius;

    private sealed class Panel
    {
        internal MeshRenderer Renderer;
        internal Material[] Original;
        internal Vector3 Point;
        internal Vector3 Inward;
    }

    internal RaceBodyDamage(Transform car, BoxCollider hull)
    {
        this.car = car;
        this.hull = hull;
        shader = Resources.Load<Shader>("RaceBodyDamage");
        renderers = car.GetComponentsInChildren<MeshRenderer>();
    }

    internal void Hit(Vector3 contact, Vector3 inward, float strength)
    {
        if (!shader) return;
        RestorePanels();

        float width = hull.size.x * Mathf.Abs(car.lossyScale.x);
        radius = Mathf.Clamp(width * .58f, .65f, 3f);
        depth = width * Mathf.Lerp(.035f, .064f, strength);
        mark = Mathf.Lerp(.22f, .48f, strength);
        Vector3 focus = car.InverseTransformPoint(contact + inward * (width * .07f));
        focus.y = Mathf.Max(focus.y, hull.center.y - hull.size.y * .22f);
        focus = car.TransformPoint(focus);

        foreach (var renderer in renderers)
        {
            if (!renderer || !renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out _) ||
                renderer.bounds.SqrDistance(focus) > radius * radius ||
                IsWheel(renderer.transform)) continue;

            var original = renderer.sharedMaterials;
            Material[] damaged = null;
            bool hasBodyMaterial = false;
            for (int i = 0; i < original.Length; i++)
            {
                var source = original[i];
                if (!source) continue;
                if (source.shader == shader)
                {
                    hasBodyMaterial = true;
                    continue;
                }
                if (source.shader.name != "Standard" || source.GetFloat("_Mode") != 0f) continue;
                if (!materials.TryGetValue(source, out var copy))
                {
                    copy = new Material(source) { name = source.name + " impact", shader = shader };
                    materials.Add(source, copy);
                }
                if (damaged == null) damaged = (Material[])original.Clone();
                damaged[i] = copy;
                hasBodyMaterial = true;
            }
            if (!hasBodyMaterial) continue;

            if (damaged != null) renderer.sharedMaterials = damaged;
            var tr = renderer.transform;
            affected.Add(new Panel
            {
                Renderer = renderer, Original = damaged != null ? original : null,
                Point = tr.InverseTransformPoint(focus), Inward = tr.InverseTransformVector(inward)
            });
        }
        if (affected.Count == 0) return;
        elapsed = 0f;
        Apply(.30f);
    }

    internal void Animate(float dt, bool onFire)
    {
        if (onFire)
        {
            if (!fire) CreateFire();
            if (!fire.isPlaying) fire.Play(false);
        }
        else if (fire && fire.isPlaying) fire.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (elapsed >= AnimationTime || affected.Count == 0) return;
        elapsed = Mathf.Min(AnimationTime, elapsed + dt);
        float compression = elapsed < CompressionTime
            ? Mathf.SmoothStep(.30f, 1f, elapsed / CompressionTime)
            : Mathf.SmoothStep(1f, .50f, (elapsed - CompressionTime) / (AnimationTime - CompressionTime));
        Apply(compression);
    }

    internal void Repair()
    {
        RestorePanels();
        if (fire) fire.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // Create the emitter only for a critical car. Local simulation keeps the
    // fire on the engine even at racing speeds and through recovery resets.
    private void CreateFire()
    {
        var engine = new GameObject("Engine fire").transform;
        engine.SetParent(car, false);
        var size = hull.size;
        engine.localPosition = hull.center + new Vector3(0f, size.y * .42f, -size.z * .26f);
        engine.localRotation = Quaternion.Euler(-120f, 0f, 0f);
        fire = engine.gameObject.AddComponent<ParticleSystem>();
        fire.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = fire.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.36f, .62f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size.x, 2.2f * size.x);
        main.startSize = new ParticleSystem.MinMaxCurve(.28f * size.x, .55f * size.x);
        main.maxParticles = 56;
        var shape = fire.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = size.x * .15f;
        var emission = fire.emission;
        emission.rateOverTime = 80f;
        var gradient = new Gradient();
        gradient.SetKeys(new[]
        {
            new GradientColorKey(new Color(1f, .94f, .48f), 0f),
            new GradientColorKey(new Color(1f, .48f, .02f), .24f),
            new GradientColorKey(new Color(1f, .12f, .02f), .45f),
            new GradientColorKey(new Color(.16f, .12f, .13f), .70f)
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.93f, .46f), new GradientAlphaKey(0f, 1f) });
        var fade = fire.colorOverLifetime;
        fade.enabled = true;
        fade.color = gradient;
        fireMaterial = new Material(Resources.Load<Shader>("TireSmoke")) { name = "Engine fire" };
        fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
    }

    private void RestorePanels()
    {
        foreach (var panel in affected)
        {
            if (!panel.Renderer) continue;
            if (panel.Original != null) panel.Renderer.sharedMaterials = panel.Original;
            panel.Renderer.GetPropertyBlock(block);
            block.SetVector(HitPoint, Vector4.zero);
            block.SetVector(HitMotion, Vector4.zero);
            panel.Renderer.SetPropertyBlock(block);
        }
        affected.Clear();
        elapsed = AnimationTime;
    }

    public void Dispose()
    {
        Repair();
        if (fire) Object.Destroy(fire.gameObject);
        if (fireMaterial) Object.Destroy(fireMaterial);
        foreach (var copy in materials.Values) Object.Destroy(copy);
        materials.Clear();
    }

    private void Apply(float compression)
    {
        foreach (var panel in affected)
        {
            if (!panel.Renderer) continue;
            panel.Renderer.GetPropertyBlock(block);
            Vector3 inward = panel.Inward * (depth * compression);
            block.SetVector(HitPoint, new Vector4(panel.Point.x, panel.Point.y, panel.Point.z, radius));
            block.SetVector(HitMotion, new Vector4(inward.x, inward.y, inward.z, mark * compression));
            panel.Renderer.SetPropertyBlock(block);
        }
    }

    private bool IsWheel(Transform mesh)
    {
        for (var node = mesh; node != car; node = node.parent)
        {
            if (node.name.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                node.name.IndexOf("tyre", StringComparison.OrdinalIgnoreCase) >= 0 ||
                node.name.IndexOf("tire", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }
}
