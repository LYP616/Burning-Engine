using System;
using UnityEngine;

[Flags]
public enum MaintenanceAlert
{
    None = 0, Damage = 1, Tyres = 2, Fuel = 4
}

// Race-local normalized condition. Garage and series performance modifiers are separate.
internal sealed class RaceCondition
{
    internal enum Level { Great, Good, Bad, Critical, Full, Half, Low }
    private const float DamageWarning = .40f, TyreWarning = .35f, FuelWarning = .40f;
    private const float TankLaps = 3f, LapsToBadTyres = 4f;
    private readonly float tankRange, distanceToBadTyres;
    private double fuelDistance, tyreDistance;
    private float nextDamageTime;

    internal RaceCondition(float lapLength)
    {
        lapLength = Mathf.Max(1f, lapLength);
        tankRange = lapLength * TankLaps;
        distanceToBadTyres = lapLength * LapsToBadTyres;
    }

    internal float Body { get; private set; } = 1f;
    internal float Tyres => Mathf.Clamp01((float)(1d - tyreDistance * (1d - TyreWarning) / distanceToBadTyres));
    internal float Fuel => Mathf.Clamp01(1f - (float)(fuelDistance / tankRange));

    internal static Level BodyLevel(float body) => body <= .10f ? Level.Critical :
        body <= DamageWarning ? Level.Bad : body <= .80f ? Level.Good : Level.Great;
    internal static Level TyreLevel(float tyres) => tyres <= .10f ? Level.Critical :
        tyres <= TyreWarning ? Level.Bad : tyres <= .70f ? Level.Good : Level.Great;
    internal static bool TyresDue(float tyres, int lapsToGo) =>
        tyres <= TyreWarning + Mathf.Max(0, lapsToGo) * (1f - TyreWarning) / LapsToBadTyres;
    // Low must be visible before the pit entry near the end of lap two.
    internal static Level FuelLevel(float fuel) => fuel <= FuelWarning ? Level.Low :
        fuel <= 2f / 3f ? Level.Half : Level.Full;

    internal bool OnFire => BodyLevel(Body) == Level.Critical;
    private float LowFuel => Mathf.Clamp01((FuelWarning - Fuel) / FuelWarning);

    // Even with an empty tank the car needs enough launch torque to climb
    // a bank or leave the grass. Cap speed instead of stalling on the road.
    internal float SpeedFactor => Fuel <= 0f ? .30f : BodyLevel(Body) switch
    {
        Level.Good => .85f,
        Level.Bad => .65f,
        Level.Critical => .30f,
        _ => 1f
    };
    internal float GripFactor => TyreLevel(Tyres) switch
    {
        Level.Good => .90f,
        Level.Bad => .75f,
        Level.Critical => .60f,
        _ => 1f
    };
    internal float SteeringFactor => Mathf.Max(.80f, Mathf.Lerp(.82f, 1f, Body) * (1f - .05f * LowFuel));
    internal float AccelerationFactor => Fuel <= 0f ? .60f : 1f - .10f * LowFuel;

    internal MaintenanceAlert Alerts =>
        (Body <= DamageWarning ? MaintenanceAlert.Damage : MaintenanceAlert.None) |
        (Tyres <= TyreWarning ? MaintenanceAlert.Tyres : MaintenanceAlert.None) |
        (Fuel <= FuelWarning ? MaintenanceAlert.Fuel : MaintenanceAlert.None);

    internal void Tick(float seconds, float speed, float throttle, float drift, float looseContact)
    {
        // Integrate actual distance, including detours. Time spent stationary is free.
        float distance = speed * seconds;
        fuelDistance += distance;
        float scrub = Mathf.Clamp01(drift) * Mathf.Lerp(.20f, .45f, throttle);
        tyreDistance += distance * (1f + scrub + .65f * Mathf.Clamp01(looseContact));
    }

    internal void RecordImpact(float severity, float protection, float time)
    {
        if (severity < 6.5f || time < nextDamageTime) return;
        float damage = Mathf.Lerp(.065f, .25f, Mathf.InverseLerp(6.5f, 24f, severity));
        Body = Mathf.Max(0f, Body - damage * protection);
        nextDamageTime = time + .65f;
    }

    internal void Service(MaintenanceAlert services)
    {
        if ((services & MaintenanceAlert.Fuel) != 0) fuelDistance = 0d;
        if ((services & MaintenanceAlert.Tyres) != 0) tyreDistance = 0d;
        if ((services & MaintenanceAlert.Damage) != 0)
        {
            Body = 1f;
            nextDamageTime = 0f;
        }
    }
}
