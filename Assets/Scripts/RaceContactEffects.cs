using UnityEngine;

// One reusable emitter and one audio source for the whole grid.
internal sealed class RaceContactEffects : MonoBehaviour
{
    private enum Sound { Scrape, Wall, Car, Kerb }
    private readonly AudioClip[] clips = new AudioClip[4];
    private readonly System.Random random = new System.Random(6403);
    private Transform player;
    private AudioSource contactAudio;
    private ParticleSystem sparks;
    private Material sparkMaterial;
    private float nextScrape, nextCar, shakeUntil, shakeDuration, shakeStrength;
    private Camera shakenCamera;

    internal void Bind(Transform target)
    {
        player = target;
        contactAudio = gameObject.AddComponent<AudioSource>();
        contactAudio.playOnAwake = false;
        contactAudio.spatialBlend = 0f;
        contactAudio.priority = 96;
        clips[(int)Sound.Scrape] = MakeClip(Sound.Scrape, .17f);
        clips[(int)Sound.Wall] = MakeClip(Sound.Wall, .25f);
        clips[(int)Sound.Car] = MakeClip(Sound.Car, .16f);
        clips[(int)Sound.Kerb] = MakeClip(Sound.Kerb, .093f);

        var shader = Resources.Load<Shader>("TireSmoke");
        if (!shader) return;
        var emitter = new GameObject("Race contact sparks");
        emitter.transform.SetParent(transform, false);
        sparks = emitter.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = .48f;
        main.maxParticles = 132;
        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var fade = sparks.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f),
            new GradientColorKey(new Color(1f, .61f, .18f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.9f, .40f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        sparkMaterial = new Material(shader) { name = "Race contact spark material" };
        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sparkMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 2.7f;
        renderer.velocityScale = .045f;
        renderer.minParticleSize = .0014f;
        sparks.Play(false);
    }

    internal void PlayRail(CarController car, Vector3 point, Vector3 normal, Vector3 tangent, bool heavy, float strength)
    {
        strength = Mathf.Clamp01(strength);
        if (sparks)
        {
            int count = heavy ? Mathf.RoundToInt(Mathf.Lerp(12f, 23f, strength))
                : Mathf.RoundToInt(Mathf.Lerp(3f, 9f, strength));
            for (int i = 0; i < count; i++)
            {
                float scatter = heavy ? 3.2f : 1.6f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = point + normal * .15f + Vector3.up * .1f,
                    velocity = tangent * Mathf.Lerp(.18f, .42f, Unit()) + normal * Mathf.Lerp(.8f, 4.6f, Unit()) +
                        Vector3.up * Mathf.Lerp(.8f, 4.6f + scatter, Unit()) + new Vector3(Unit() - .5f, 0, Unit() - .5f) * scatter,
                    startLifetime = Mathf.Lerp(.12f, heavy ? .38f : .28f, Unit()),
                    startSize = Mathf.Lerp(.13f, heavy ? .35f : .23f, Unit()),
                    startColor = Color.Lerp(new Color(1f, .54f, .14f), new Color(1f, .94f, .64f), Unit())
                };
                sparks.Emit(particle, 1);
            }
        }
        if (heavy || Time.time >= nextScrape)
        {
            Play(heavy ? Sound.Wall : Sound.Scrape, point, heavy ? Mathf.Lerp(.37f, .66f, strength)
                : Mathf.Lerp(.18f, .38f, strength));
            nextScrape = Time.time + .15f;
        }
        if (heavy && car.transform == player) Kick(Mathf.Lerp(.45f, 1f, strength), .23f);
    }

    internal void PlayCar(CarController car, CarController rival, Vector3 point, float severity)
    {
        // A car pair reports to both bodies during one solver step.
        if ((car.transform != player && rival.transform == player) ||
            (car.transform != player && car.GetInstanceID() > rival.GetInstanceID())) return;
        if (severity < .8f || Time.time < nextCar) return;
        float strength = Mathf.InverseLerp(.8f, 15f, severity);
        Play(Sound.Car, point, Mathf.Lerp(.13f, .48f, strength));
        nextCar = Time.time + .09f;
        if (severity >= 7f && car.transform == player) Kick(strength * .46f, .13f);
    }

    internal void PlayKerb(Vector3 point, float speed)
    {
        float strength = Mathf.InverseLerp(5f, 33f, speed);
        Play(Sound.Kerb, point, Mathf.Lerp(.13f, .31f, strength));
        Kick(Mathf.Lerp(.10f, .21f, strength), .09f);
    }

    private float Unit() => (float)random.NextDouble();

    private void Play(Sound kind, Vector3 point, float volume)
    {
        if (!contactAudio || !player) return;
        float distance = Vector3.Distance(point, player.position);
        float gain = 1f - Mathf.InverseLerp(8f, 72f, distance);
        volume *= gain * gain * AudioChannelVolume.Get(AudioChannelVolume.Channel.Effects);
        if (volume > .005f) contactAudio.PlayOneShot(clips[(int)kind], volume);
    }

    private AudioClip MakeClip(Sound kind, float duration)
    {
        const int rate = 24000;
        var data = new float[Mathf.CeilToInt(rate * duration)];
        float low = 0f, phase = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, u = t / duration;
            float source = Unit() * 2f - 1f;
            low += (source - low) * (kind == Sound.Scrape ? .18f : .095f);
            float high = source - low;
            float note = kind == Sound.Wall ? 92f : kind == Sound.Car ? 116f : 67f;
            phase += note * (1f - .48f * u) * (2f * Mathf.PI / rate);
            float ring = Mathf.Sin(2f * Mathf.PI * 615f * t) * Mathf.Exp(-t * 29f);
            float attack = Mathf.Clamp01(t / (kind == Sound.Scrape ? .011f : .003f));
            float fall = (1f - u) * Mathf.Exp(-u * (kind == Sound.Scrape ? .55f : 2.4f));
            switch (kind)
            {
                case Sound.Scrape:
                    data[i] = attack * fall * (.42f * high + .23f * low) * (.74f + .26f * Mathf.Sin(170f * t));
                    break;
                case Sound.Wall:
                    data[i] = attack * fall * (.48f * Mathf.Sin(phase) + .40f * low + .19f * high + .21f * ring);
                    break;
                case Sound.Car:
                    data[i] = attack * fall * (.53f * Mathf.Sin(phase) + .47f * low + .09f * high);
                    break;
                default:
                    data[i] = attack * fall * (.28f * Mathf.Sin(phase) + .49f * low + .03f * high);
                    break;
            }
        }
        var clip = AudioClip.Create("Race " + kind, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void Kick(float strength, float duration)
    {
        float remaining = shakeUntil - Time.time;
        if (remaining > 0f && shakeStrength * (remaining / shakeDuration) > strength) return;
        shakeStrength = strength;
        shakeDuration = duration;
        shakeUntil = Time.time + duration;
    }

    private void OnEnable()
    {
        Camera.onPreCull += ApplyCameraKick;
        Camera.onPostRender += ClearCameraKick;
    }

    private void ApplyCameraKick(Camera view)
    {
        if (Time.timeScale == 0f || Time.time >= shakeUntil || !view.CompareTag("MainCamera") ||
            view.gameObject.scene != gameObject.scene) return;
        float fall = Mathf.Clamp01((shakeUntil - Time.time) / shakeDuration);
        float age = shakeDuration * (1f - fall);
        float magnitude = (view.orthographic ? view.orthographicSize * .006f : .15f) * fall * fall * shakeStrength;
        Vector3 offset = new Vector3(Mathf.Sin(age * 95f), Mathf.Cos(age * 109f) * .52f, 0f) * magnitude;
        view.worldToCameraMatrix = Matrix4x4.Translate(offset) * view.worldToCameraMatrix;
        shakenCamera = view;
    }

    private void ClearCameraKick(Camera view)
    {
        if (view != shakenCamera) return;
        view.ResetWorldToCameraMatrix();
        shakenCamera = null;
    }

    private void OnDisable()
    {
        Camera.onPreCull -= ApplyCameraKick;
        Camera.onPostRender -= ClearCameraKick;
        if (shakenCamera) ClearCameraKick(shakenCamera);
    }

    private void OnDestroy()
    {
        foreach (var clip in clips)
            if (clip) Destroy(clip);
        if (sparkMaterial) Destroy(sparkMaterial);
    }
}
