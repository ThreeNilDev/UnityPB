using UnityEngine;

/*
 * TestArena's half of the ability seam: an IAbilityBody over the
 * CharacterController player.
 *
 * It is the adapter, so it holds every reference an ability used to be handed
 * directly -- the controller, PlayerMovement, PlayerStance, the state machine
 * and the Combatant. AbilityLoadout no longer knows any of them exist, which
 * is the point: the loadout and the abilities are the same code on both
 * bodies, and only this file and NetAbilityBody differ.
 *
 * Nothing here reads Time or Random. Everything is either a question about
 * state or an instruction, so the two adapters can be compared line for line
 * when they disagree.
 */
[RequireComponent(typeof(CharacterController))]
public class PlayerAbilityBody : MonoBehaviour, IAbilityBody, ICharacterBody
{
    [SerializeField, Required]
    private PlayerMovement movement;

    [SerializeField]
    private PlayerStance stance;

    [Tooltip("Optional. Only the pitch is read, for the animation layer's aim offset.")]
    [SerializeField]
    private PlayerLook look;

    [Tooltip("Optional. Used only to refuse abilities while in or running to cover, where something else owns the body's position.")]
    [SerializeField]
    private PlayerStateMachine stateMachine;

    [SerializeField, Required]
    private Combatant combatant;

    private CharacterController controller;

    private void Awake() => controller = GetComponent<CharacterController>();

    public Vector3 Position => transform.position;

    public Quaternion Rotation => transform.rotation;

    public bool IsGrounded => movement != null && movement.IsGrounded;

    /// Anything that is not standing. Prone counts, and no ability should
    /// have to know that prone exists here and not over the wire.
    public bool IsCrouched => stance != null && stance.Current != Stance.Standing;

    // ---- ICharacterBody. Questions the animation layer asks; see that
    // interface for why they are answered here rather than by a component of
    // their own.

    /// Combatant's, not the controller's: it is smoothed over a few frames,
    /// which is what a blend tree wants. A raw per-frame delta makes the legs
    /// stutter on every collision nudge.
    public Vector3 Velocity => combatant != null ? combatant.Velocity : Vector3.zero;

    public Stance Stance => stance != null ? stance.Current : Stance.Standing;

    public float LookPitch => look != null ? look.Pitch : 0f;

    public float VerticalVelocity => movement != null ? movement.VerticalVelocity : 0f;

    public Vector3 LeanOffset => movement != null ? movement.ColliderOffset : Vector3.zero;

    /// Abilities are refused in cover and on the way to it, because those
    /// states drive the body's position themselves and would fight anything
    /// that moves it. Leaving cover first is a fair price and keeps one owner
    /// of the body's position at a time.
    public bool CanAct
    {
        get
        {
            if (combatant != null && combatant.IsEliminated)
                return false;

            if (stateMachine != null && (stateMachine.InCover || stateMachine.MovingToCover))
                return false;

            return true;
        }
    }

    /// The probe capsule is the controller's own, shrunk a little, so the
    /// answer matches the shape that will have to live there.
    ///
    /// The controller is switched off for the query as well as for the move:
    /// it is a collider like any other, and a destination overlapping where
    /// we started would otherwise be blocked by the body doing the moving.
    public bool Fits(Vector3 position, LayerMask blockers, float shrink)
    {
        if (controller == null)
            return false;

        // Shrinking the radius alone never made the probe any shorter: the
        // end spheres simply moved apart to fill the same height, so the
        // bottom of it stayed exactly on the floor the body was standing on
        // and a destination on perfectly good ground could read as blocked.
        // The slack the shrink frees up now lifts the bottom clear. Only the
        // bottom -- lowering the top as well would let the probe fit under a
        // ceiling the body does not, and arriving inside one is worse than
        // being refused.
        float radius = controller.radius * shrink;
        float inset = Mathf.Max(0f, controller.radius - radius);
        Vector3 centre = position + transform.rotation * controller.center;
        float top = Mathf.Max(0f, controller.height * 0.5f - radius);
        float bottom = Mathf.Max(0f, top - inset);

        bool wasEnabled = controller.enabled;
        controller.enabled = false;

        bool blocked = Physics.CheckCapsule(
            centre - Vector3.up * bottom,
            centre + Vector3.up * top,
            radius,
            blockers,
            QueryTriggerInteraction.Ignore);

        controller.enabled = wasEnabled;

        return !blocked;
    }

    public void MoveTo(Vector3 position, Vector3 exitVelocity)
    {
        if (controller == null)
            return;

        // A CharacterController fights a transform written underneath it, so
        // it goes off for the write and back on afterwards.
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.position = position;
        controller.enabled = wasEnabled;

        // The arrival is not the end of a fall, however far down it went, and
        // the speed built up on the way must not carry into it.
        // Not ?. on purpose: a UnityEngine.Object that has been destroyed is
        // not null to the null-conditional operator, only to Unity's own ==
        if (movement == null)
            return;

        movement.CancelFall();

        // ...and then whatever the ability wants it doing on arrival, which
        // for a blink is travelling the way the blink went. Zero leaves it
        // exactly as CancelFall left it, so this costs nothing when no
        // velocity was asked for.
        movement.Launch(exitVelocity);
    }

    public void ResetAbilityScales()
    {
        if (movement != null)
            movement.ResetAbilityScales();
    }

    public void ScaleAbilitySpeed(float scale)
    {
        if (movement != null)
            movement.ScaleAbilitySpeed(scale);
    }

    public void ScaleAbilityJump(float scale)
    {
        if (movement != null)
            movement.ScaleAbilityJump(scale);
    }

    public void TakeSelfDamage(float amount)
    {
        if (amount <= 0f || combatant == null)
            return;

        Health health = combatant.Health;
        if (health != null)
            health.ApplyDamage(amount, combatant.gameObject);
    }
}
