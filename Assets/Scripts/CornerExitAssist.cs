using UnityEngine;

// Awards a small throttle gain for recovering from a sustained drift in a real circuit bend.
internal sealed class CornerExitAssist
{
    private const float QualifyingTime = .48f;
    private const float ExitWindow = .72f;
    private const float Cooldown = 1.8f;
    private Vector2[] course;
    private Vector3 entry, entryHeading;
    private int turnDirection;
    private float held, pendingUntil, cooldownUntil;
    private bool insideBend;

    public void Configure(Vector2[] alignment) => course = alignment;

    public void Reset()
    {
        turnDirection = 0;
        held = pendingUntil = 0f;
        insideBend = false;
    }

    public bool Tick(Vector3 position, Vector3 heading, bool drifting, float steering, float throttle,
        float forward, float sideways, float slide, float dt, float now)
    {
        if (course == null || course.Length < 32) return false;
        if (drifting)
        {
            int direction = steering >= 0f ? 1 : -1;
            if (turnDirection != direction)
            {
                held = pendingUntil = 0f;
                insideBend = false;
                entry = position;
                entryHeading = heading;
                turnDirection = direction;
            }
            if (slide >= .32f)
            {
                float previous = held;
                held += dt;
                // Sample until the sustained part of the drift, not merely the first steering tap.
                if (!insideBend && (previous == 0f || (previous < QualifyingTime && held >= QualifyingTime)) &&
                    TryAlignment(position, out var incoming, out var outgoing))
                    insideBend = direction * Vector3.SignedAngle(incoming, outgoing, Vector3.up) >= 8f;
            }
            return false;
        }

        if (turnDirection != 0)
        {
            float rotated = turnDirection * Vector3.SignedAngle(entryHeading, heading, Vector3.up);
            if (insideBend && held >= QualifyingTime && rotated >= 10f && rotated <= 95f &&
                Vector3.Dot(position - entry, entryHeading) >= 5f)
                pendingUntil = now + ExitWindow;
            turnDirection = 0;
            held = 0f;
            insideBend = false;
        }

        if (now >= pendingUntil || now < cooldownUntil || throttle < .25f || forward < 7f ||
            Mathf.Abs(steering) > .26f || slide > .24f || Mathf.Abs(sideways) > forward * .21f ||
            !TryAlignment(position, out _, out var exit) || Vector3.Angle(heading, exit) > 20f)
            return false;

        pendingUntil = 0f;
        cooldownUntil = now + Cooldown;
        return true;
    }

    private bool TryAlignment(Vector3 position, out Vector3 incoming, out Vector3 outgoing)
    {
        incoming = outgoing = Vector3.zero;
        var current = new Vector2(position.x, position.z);
        int nearest = 0;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < course.Length; i++)
        {
            float d = (course[i] - current).sqrMagnitude;
            if (d >= distance) continue;
            nearest = i;
            distance = d;
        }
        if (distance > 15f * 15f) return false;
        Vector2 At(int offset) => course[(nearest + offset + course.Length) % course.Length];
        Vector3 ToWorld(Vector2 direction) => new Vector3(direction.x, 0f, direction.y);
        incoming = ToWorld(At(-3) - At(-12));
        outgoing = ToWorld(At(10) - At(1));
        return incoming.sqrMagnitude > 1f && outgoing.sqrMagnitude > 1f;
    }
}
