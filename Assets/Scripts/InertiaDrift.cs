using UnityEngine;

// Recognizes the dry-road keyboard gesture and supplies its sideslip target and throttle scale.
internal sealed class InertiaDrift
{
    internal const float EntrySpeed = 105f / 3.6f;
    private const float MinimumLift = .08f, MaximumLift = .22f;
    private const float MaintainSpeed = 19f;
    private bool previouslyHeld, recovering;
    private float liftStart = -1f;
    private float recoverUntil;
    private int direction;
    private float entrySpeed;
    internal bool Sliding => direction != 0;
    internal bool Active => Sliding || recovering;
    internal bool Preparing => liftStart >= 0f;
    internal float TargetAngle => direction * Mathf.Lerp(9f, 14f, Blend);
    internal float Blend { get; private set; }

    internal void Reset()
    {
        previouslyHeld = recovering = false;
        liftStart = -1f;
        recoverUntil = 0f;
        direction = 0;
        entrySpeed = 0f;
        Blend = 0f;
    }

    internal void Tick(bool eligible, bool throttle, int turn, float speed, float slipAngle, float now, float dt)
    {
        if (!eligible) { Reset(); return; }
        bool pressed = throttle && !previouslyHeld;
        if (!throttle && previouslyHeld && !Active && speed >= EntrySpeed) liftStart = now;
        previouslyHeld = throttle;
        if (pressed && !Active && liftStart >= 0f)
        {
            float liftedFor = now - liftStart;
            if (liftedFor + .0001f >= MinimumLift && liftedFor <= MaximumLift + .0001f &&
                speed >= EntrySpeed * .91f && turn != 0 && Mathf.Abs(slipAngle) < 15f)
            {
                direction = turn;
                entrySpeed = speed;
            }
        }
        if (pressed || now - liftStart > MaximumLift) liftStart = -1f;

        if (Sliding && (turn != direction || !throttle || speed < MaintainSpeed || Mathf.Abs(slipAngle) >= 22f))
        {
            direction = 0;
            recovering = true;
            recoverUntil = now + .55f;
        }
        Blend = Mathf.MoveTowards(Blend, Sliding ? 1f : 0f, dt * (Sliding ? 7.5f : 4.5f));
        if (recovering && Blend == 0f && (Mathf.Abs(slipAngle) <= 5f || now >= recoverUntil)) recovering = false;
    }

    internal float DriveScale(float speed)
    {
        if (!Active) return 1f;
        float throttle = Mathf.Lerp(.24f, .70f, Mathf.InverseLerp(entrySpeed * .97f, entrySpeed * .87f, speed));
        return Sliding ? Mathf.Lerp(.36f, throttle, Blend) : Mathf.Lerp(1f, .32f, Blend);
    }
}
