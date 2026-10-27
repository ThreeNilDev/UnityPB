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

        owner.Movement.SetMoveInput(owner.MoveIntent);
        owner.Marker.SetTrigger(owner.FireIntent);
    }

    public void Exit()
    {
        owner.Movement.SetMoveInput(Vector2.zero);
        owner.Marker.SetTrigger(false);
    }
}
