using UnityEngine;

/*
 * The visible balls for one marker's slots.
 *
 * Pulled out of Marker because both markers need it and neither should own a
 * second copy: the un-networked one in TestArena and the networked one draw
 * shots identically, since drawing is the half that is local on every
 * machine. What differs between them is where the shot data comes from, and
 * that is deliberately not in here.
 *
 * Views are per slot, taken when a slot fills and handed back when it
 * empties. A slot with no ball spare is not an error -- the shot flies and
 * simply is not drawn. That is the right way round: the simulation must never
 * depend on the pool, because the pool is local and the simulation is not.
 */
public class ShotViews
{
    private readonly PaintballPool pool;
    private readonly Paintball[] views;

    public ShotViews(PaintballPool pool, int capacity)
    {
        this.pool = pool;
        views = new Paintball[Mathf.Max(1, capacity)];
    }

    public int Capacity => views.Length;

    /// Draw slot `slot` at `position`, taking a ball for it if it has none.
    public void Show(int slot, Vector3 position)
    {
        Paintball ball = views[slot];

        if (ball == null)
        {
            if (pool == null || !pool.IsReady)
                return;

            ball = pool.Get();
            if (ball == null)
                return;

            views[slot] = ball;
        }

        ball.MoveTo(position);
    }

    /// Stop drawing slot `slot` and give its ball back.
    public void Hide(int slot)
    {
        Paintball ball = views[slot];
        if (ball == null)
            return;

        // Cleared before the release, so a slot can never hand the same ball
        // back twice. A double return is the nasty pooling bug where two
        // shots end up sharing one ball.
        views[slot] = null;

        // The pool check is for teardown: OnDisable runs on destruction too,
        // and the pool may already be gone, where calling into a destroyed
        // MonoBehaviour throws. Losing the balls then costs nothing, because
        // the pool is going with them.
        if (pool != null)
            pool.Release(ball);
    }

    public void HideAll()
    {
        for (int i = 0; i < views.Length; i++)
            Hide(i);
    }
}
