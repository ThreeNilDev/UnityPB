using UnityEngine;

/*
 * Shared machinery for the cover states.
 *
 * Holds the cover, the position along it, the side committed to on
 * arrival, and the exit timer — plus the operations both kinds need.
 *
 * The facing is decided once, when cover is taken, and never recomputed.
 * Re-deciding it per frame would let anyone drifting across the bunker's
 * centre line flip sides mid-occupancy.
 */
public abstract class CoverStateBase : IPlayerState
{
    protected readonly PlayerStateMachine owner;
    protected readonly CoverSettings settings;

    protected CoverSegment cover;
    protected Vector3 facing;
    protected float t;
    protected float exitHoldTimer;

    public CoverSegment Cover => cover;
    public Vector3 Facing => facing;

    protected CoverStateBase(PlayerStateMachine owner, CoverSettings settings)
    {
        this.owner = owner;
        this.settings = settings;
    }

    public void SetCover(CoverSegment segment, float startT, Vector3 coverFacing)
    {
        cover = segment;
        t = Mathf.Clamp01(startT);
        facing = coverFacing;
    }

    public virtual void Enter()
    {
        exitHoldTimer = 0f;
        owner.Movement.SetMoveInput(Vector2.zero);
        owner.Marker.SetTrigger(false);
        owner.StanceController.SetStance(cover.OccupyStance);
        owner.NotifyInCoverChanged(true);
    }

    public void Tick(float deltaTime)
    {
        if (cover == null || !cover.isActiveAndEnabled) { Leave(); return; }
        TickCover(deltaTime);
    }

    protected abstract void TickCover(float deltaTime);

    public virtual void Exit()
    {
        owner.Look.ResetCameraOffset();
        owner.Movement.ResetColliderOffset();
        owner.Marker.SetTrigger(false);
        owner.StanceController.SetStance(Stance.Crouched);
        owner.NotifyInCoverChanged(false);
        cover = null;
    }

    /// Where the player physically stands right now.
    protected Vector3 StandPosition() => cover.StandPosition(t, facing);

    /// The stick in world space, built from the player's own axes.
    protected Vector3 WorldStick()
    {
        Vector2 stick = owner.MoveIntent;
        return owner.transform.right * stick.x + owner.transform.forward * stick.y;
    }

    /// Applies a world-space lean to both camera and collider, so leaning
    /// out genuinely exposes the player.
    protected void ApplyOffset(Vector3 worldOffset)
    {
        Vector3 local = owner.transform.InverseTransformDirection(worldOffset);
        owner.Look.SetCameraOffset(local);
        owner.Movement.SetColliderOffset(local);
    }

    /// Moves t by a world-space speed, converted to a fraction of the line.
    protected void Slide(float speed, bool towardsEnd, float deltaTime)
    {
        float step = speed * deltaTime / Mathf.Max(cover.Length, 0.01f);
        t = Mathf.Clamp01(t + (towardsEnd ? step : -step));
    }

    /// Returns true once the condition has held for ExitHoldTime.
    protected bool HeldLongEnough(bool condition, float deltaTime)
    {
        if (!condition) { exitHoldTimer = 0f; return false; }

        exitHoldTimer += deltaTime;
        return exitHoldTimer >= settings.ExitHoldTime;
    }

    protected void Leave() => owner.ChangeState(owner.Free);
}