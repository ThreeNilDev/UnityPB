public interface IPlayerState
{
    void Enter();
    void Exit();
    void Tick(float deltaTime);
}