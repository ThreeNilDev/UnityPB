using UnityEngine;

/*
 * Owns the player's stance: standing, crouched or prone.
 *
 * A stance is three linked values — collider height, collider radius and
 * camera height — which must arrive together, so they all move along one
 * timed curve rather than at independent speeds.
 *
 * Going down is always allowed. Going up is refused when there is no
 * headroom, which is what stops a player standing up inside the snake.
 */
public class PlayerStance : MonoBehaviour
{
    [SerializeField]
    private StanceSettings settings;

    [SerializeField]
    private PlayerMovement movement;

    [SerializeField]
    private PlayerLook look;

    [SerializeField]
    private LayerMask headroomBlockers = ~0;

    [SerializeField]
    private GameObject standingHitboxes;

    [SerializeField]
    private GameObject crouchedHitboxes;

    [SerializeField]
    private GameObject proneHitboxes;

    private readonly Collider[] headroomHits = new Collider[4];
    private Collider ownCollider;

    private Stance current = Stance.Standing;

    private float currentHeight,
        currentRadius,
        currentCamera;
    private float fromHeight,
        fromRadius,
        fromCamera;
    private float toHeight,
        toRadius,
        toCamera;
    private float transitionT = 1f;

    public Stance Current => current;


    private void Start()
    {
        ownCollider = GetComponent<Collider>();

        StanceProfile profile = settings.Get(Stance.Standing);

        currentHeight = profile.ColliderHeight;
        currentRadius = profile.ColliderRadius;
        currentCamera = profile.CameraHeight;

        movement.SetHeight(currentHeight);
        movement.SetRadius(currentRadius);
        movement.SetStanceMultiplier(profile.SpeedMultiplier);
        look.SetBaseHeight(currentCamera);

        WarnMissingHitboxes();
        ApplyHitboxes(Stance.Standing);
    }

    public bool CanEnter(Stance stance)
    {
        StanceProfile profile = settings.Get(stance);
        if (profile.ColliderHeight <= currentHeight)
            return true;
        return !Blocked(profile.ColliderHeight, profile.ColliderRadius);
    }

    public bool SetStance(Stance stance, bool applyStanceSpeed = true)
    {
        if (stance == current)
            return true;
        if (!CanEnter(stance))
            return false;

        current = stance;
        ApplyHitboxes(stance);
        StanceProfile profile = settings.Get(stance);

        fromHeight = currentHeight;
        fromRadius = currentRadius;
        fromCamera = currentCamera;

        toHeight = profile.ColliderHeight;
        toRadius = profile.ColliderRadius;
        toCamera = profile.CameraHeight;

        transitionT = 0f;

        movement.SetStanceMultiplier(applyStanceSpeed ? profile.SpeedMultiplier : 1f);
        
        return true;
    }

    private void Update()
    {
        if (transitionT >= 1f)
            return;

        float duration = Mathf.Max(settings.TransitionDuration, 0.01f);
        transitionT = Mathf.Min(1f, transitionT + Time.deltaTime / duration);

        float e = Mathf.SmoothStep(0f, 1f, transitionT);

        currentHeight = Mathf.Lerp(fromHeight, toHeight, e);
        currentRadius = Mathf.Lerp(fromRadius, toRadius, e);
        currentCamera = Mathf.Lerp(fromCamera, toCamera, e);

        movement.SetHeight(currentHeight);
        movement.SetRadius(currentRadius);
        look.SetBaseHeight(currentCamera);
    }

    private bool Blocked(float height, float radius)
    {
        float r = radius * 0.9f;
        float feetY = transform.position.y - currentHeight * 0.5f;

        Vector3 bottom = new Vector3(transform.position.x, feetY + r + 0.1f, transform.position.z);
        Vector3 top = new Vector3(transform.position.x, feetY + height - r, transform.position.z);

        if (top.y <= bottom.y)
            return false;

        int count = Physics.OverlapCapsuleNonAlloc(
            bottom,
            top,
            r,
            headroomHits,
            headroomBlockers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < count; i++)
            if (headroomHits[i] != ownCollider)
                return true;

        return false;
    }

    /// A stance with no set of its own keeps the standing set, so a missing
    /// assignment can never leave the body with nothing to see or hit.
    private void ApplyHitboxes(Stance stance)
    {
        GameObject wanted = HitboxesFor(stance);
        if (wanted == null)
            wanted = standingHitboxes;

        ShowOnly(standingHitboxes, wanted);
        ShowOnly(crouchedHitboxes, wanted);
        ShowOnly(proneHitboxes, wanted);
    }

    private GameObject HitboxesFor(Stance stance) => stance switch
    {
        Stance.Crouched => crouchedHitboxes,
        Stance.Prone => proneHitboxes,
        _ => standingHitboxes
    };

    private static void ShowOnly(GameObject set, GameObject wanted)
    {
        if (set != null)
            set.SetActive(set == wanted);
    }

    /// An animated body carries its hitboxes on its bones, so the pose
    /// itself moves them and there are no per-stance sets to swap. All three
    /// left empty means that, and is not a mistake worth a warning.
    private bool AnimatedBody =>
        standingHitboxes == null && crouchedHitboxes == null && proneHitboxes == null;

    private void WarnMissingHitboxes()
    {
        if (AnimatedBody)
            return;

        if (standingHitboxes == null)
            Debug.LogError($"{name}: no standing hitbox set assigned, so this body cannot be seen or hit.", this);
        if (crouchedHitboxes == null)
            Debug.LogWarning($"{name}: no crouched hitbox set; crouching will use the standing set.", this);
        if (proneHitboxes == null)
            Debug.LogWarning($"{name}: no prone hitbox set; going prone will use the standing set.", this);
    }
}
