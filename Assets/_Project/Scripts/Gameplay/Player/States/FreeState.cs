using UnityEngine;

public class FreeState : IPlayerState
{
    private readonly PlayerStateMachine owner;

    public FreeState(PlayerStateMachine owner) => this.owner = owner;

    public void Enter() { }

    public void Tick(float deltaTime)
    {
        if (owner.StanceController .Current == Stance.Prone)
            owner.StanceController .SetStance(Stance.Crouched);

        if (owner.StanceButtonPressed)
        {
            Stance next =
                owner.StanceController .Current == Stance.Crouched ? Stance.Standing : Stance.Crouched;
            owner.StanceController .SetStance(next);
        }

        // Every frame, not only when a jump is pressed: the cut happens on
        // RELEASE, so what matters is the frames after the press.
        owner.Movement.SetJumpHeld(owner.JumpHeld);

        if (owner.JumpPressed)
            TryJump();

        owner.Movement.SetMoveInput(owner.MoveIntent);
        owner.Marker.SetTrigger(owner.FireIntent);
    }

    /// A crouched jump stands up first, in the same press. The collider is
    /// shorter and the camera lower while crouched, so launching from there
    /// would clear less than the player expects and the stand-up would then
    /// happen in mid-air. If there is no headroom to stand in, the stance
    /// change is refused and so is the jump — which is the right answer: you
    /// cannot jump out from under a low ceiling.
    private void TryJump()
    {
        bool standing = owner.StanceController.Current == Stance.Standing
            || owner.StanceController.SetStance(Stance.Standing);

        if (standing)
            owner.Movement.RequestJump();
    }

    public void Exit()
    {
        owner.Movement.SetMoveInput(Vector2.zero);
        owner.Movement.SetJumpHeld(false);
        owner.Marker.SetTrigger(false);
    }
}
