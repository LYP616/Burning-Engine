using UnityEngine;

public sealed class NitroEffects : MonoBehaviour
{
    private ParticleSystem flame;
    private AudioSource sound;
    private AudioClip surge;
    private Material exhaust;

    private void Awake()
    {
        var body = GetComponent<BoxCollider>();
        Vector3 size = body ? body.size : new Vector3(2f, 1f, 4f);
        var nozzle = new GameObject("Nitro exhaust").transform;
        nozzle.SetParent(transform, false);
        nozzle.localPosition = (body ? body.center : Vector3.zero) - Vector3.forward * size.z * .5f;
        nozzle.localRotation = Quaternion.Euler(0f, 180f, 0f);
        flame = nozzle.gameObject.AddComponent<ParticleSystem>();
        flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        exhaust = new Material(Resources.Load<Shader>("TireSmoke")) { name = "Nitro exhaust" };
        flame.GetComponent<ParticleSystemRenderer>().sharedMaterial = exhaust;
        var main = flame.main;
        main.playOnAwake = false;
        main.startLifetime = .22f;
        main.startSpeed = size.z * 3f;
        main.startSize = size.x * .42f;
        main.startColor = new Color(.25f, .85f, 1f);
        var shape = flame.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = size.x * .08f;
        var emission = flame.emission;
        emission.rateOverTime = 110f;
        var taper = flame.sizeOverLifetime;
        taper.enabled = true;
        taper.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        sound = nozzle.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.loop = false;
        sound.volume = GetComponent<CircuitAutopilot>() ? .28f : .75f;
        nozzle.gameObject.AddComponent<AudioChannelVolume>();
        sound.spatialBlend = GetComponent<CircuitAutopilot>() ? .85f : .15f;
        sound.minDistance = 18f;
        // Bass transient, rising turbine and a filtered air jet with a soft release.
        const int rate = 24000;
        var samples = new float[rate * 2];
        var noise = new System.Random(73);
        float wind = 0f, slow = 0f, phase = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            wind += .42f * ((float)noise.NextDouble() * 2f - 1f - wind);
            slow += .05f * (wind - slow);
            phase += 2f * Mathf.PI * (180f + 390f * (1f - Mathf.Exp(-3.5f * t))) / rate;
            float punch = Mathf.Exp(-9f * t) * Mathf.Sin(2f * Mathf.PI * (125f - 45f * t) * t);
            float air = (wind - slow) * (.36f + .3f * Mathf.Exp(-4f * t));
            float envelope = Mathf.Clamp01(t * 90f) * Mathf.SmoothStep(0f, 1f, (2f - t) * 2f);
            samples[i] = envelope * (.49f * punch + .105f * Mathf.Sin(phase) + air);
        }
        surge = AudioClip.Create("Nitro surge", samples.Length, 1, rate, false);
        surge.SetData(samples, 0);
        sound.clip = surge;
    }

    public void SetActiveBoost(bool active)
    {
        if (active)
        {
            flame.Play();
            sound.Play();
        }
        else
        {
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sound.Stop();
        }
    }

    private void OnDestroy()
    {
        if (surge) Destroy(surge);
        if (exhaust) Destroy(exhaust);
    }
}
