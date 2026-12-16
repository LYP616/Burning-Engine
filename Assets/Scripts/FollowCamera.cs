using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 5f, -9f);
    public float smoothness = 6f;
    private bool raceView;
    private Vector3 heading;
    private Rigidbody targetBody;
    private Camera view;

    public void ConfigureRaceView()
    {
        raceView = true;
        targetBody = target ? target.GetComponent<Rigidbody>() : null;
        view = GetComponent<Camera>();
        Snap();
    }

    public void Snap()
    {
        if (!target || !raceView) return;
        heading = GroundHeading();
        transform.position = RacePosition();
        transform.LookAt(RaceAim());
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (raceView)
        {
            if (!view || !view.enabled) return;
            heading = Vector3.Slerp(heading, GroundHeading(), 1f - Mathf.Exp(-6f * Time.deltaTime));
            Vector3 position = RacePosition();
            transform.position = (position - transform.position).sqrMagnitude > 75f * 75f
                ? position : Vector3.Lerp(transform.position, position, 1f - Mathf.Exp(-smoothness * Time.deltaTime));
            transform.LookAt(RaceAim());
            return;
        }
        Vector3 desired = target.position + target.rotation * offset;
        transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-smoothness * Time.deltaTime));
        transform.LookAt(target.position + Vector3.up * 1.2f);
    }

    private Vector3 GroundHeading()
    {
        Vector3 forward = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
        Vector3 motion = targetBody ? Vector3.ProjectOnPlane(targetBody.velocity, Vector3.up) : Vector3.zero;
        return motion.sqrMagnitude > 16f && Vector3.Dot(motion.normalized, forward) > .6f
            ? Vector3.Slerp(forward, motion.normalized, .20f) : forward;
    }

    private Vector3 RacePosition() => target.position + Quaternion.LookRotation(heading) * offset;
    private Vector3 RaceAim() => target.position + Vector3.up * 1.4f + heading * 11f;
}
