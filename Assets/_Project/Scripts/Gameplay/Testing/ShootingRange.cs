using UnityEngine;

/*
 * The lane: a firing line, a direction, and a dummy standing some number of
 * metres down it.
 *
 * The distance is the whole point of the room. Falloff is full to 25 m and
 * half past 60, and the drop is 0.14 m at 10 m against 2.18 m at 40 m, so
 * every weapon number worth knowing is a function of range — and reading one
 * off means putting the target at a known distance rather than pacing it out.
 *
 * Distance is measured from the firing line to the dummy's feet, which is the
 * number painted on the posts. It is NOT the distance the shot flies: the
 * muzzle is 0.45 m forward of your toes and 1.6 m up, so a shot at the 10 m
 * mark travels about 9.6 m to a torso. Close enough to read falloff by, and
 * stated here so nobody goes looking for the missing 4%.
 */
public class ShootingRange : MonoBehaviour
{
    [Tooltip("The body that stands on the lane. Moved, never rotated — it should already face the firing line.")]
    [SerializeField]
    private Transform dummy;

    [Tooltip("Where the shooter stands. The zero of every distance here.")]
    [SerializeField]
    private Transform firingLine;

    [Tooltip("Down the lane, in this object's space. Normalised on use, so it need not be a unit vector.")]
    [SerializeField]
    private Vector3 direction = Vector3.forward;

    [Tooltip("Metres from the firing line to the dummy.")]
    [SerializeField]
    private float distance = 10f;

    public float Distance => distance;

    private void Start() => Place();

    /// Also called from the inspector, so dragging the number moves the body
    /// in edit mode and the scene shows what it will play as.
    private void OnValidate()
    {
        if (distance < 0f)
            distance = 0f;
        if (Application.isPlaying)
            Place();
    }

    public void SetDistance(float metres)
    {
        distance = Mathf.Max(0f, metres);
        Place();
    }

    private void Place()
    {
        if (dummy == null || firingLine == null)
        {
            Debug.LogError($"{name}: ShootingRange needs both a dummy and a firing line to place anything.", this);
            return;
        }

        Vector3 along = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.forward;

        // Keep the dummy's own height. The lane is flat, but the body's pivot
        // is not necessarily at its feet, and moving it onto the firing line's
        // y would plant a capsule-pivoted body half underground.
        Vector3 target = firingLine.position + along * distance;
        dummy.position = new Vector3(target.x, dummy.position.y, target.z);
    }
}
