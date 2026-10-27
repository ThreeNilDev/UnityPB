public enum Stance { Standing, Crouched, Prone }


/*
 * Stance is a component that manages the player's stance (standing, crouched, prone).
 * It handles the player's collider height, camera height, and movement speed based on the current stance.
 * It also checks if the player can enter a new stance based on the current height and any obstacles above.


 This is a switch expression (C# 8+). 
 Unlike a classic switch statement, it produces a value. 
 Read it as: “take stance, compare it against each pattern from top to bottom, 
 and give back the value to the right of the first one that matches.”

If prone → become crouched
If crouched → become standing
_ → anything else → standing
 */
public static class StanceExtensions
{
    public static Stance RiseOne(this Stance stance) => stance switch
    {
        Stance.Prone => Stance.Crouched,
        Stance.Crouched => Stance.Standing,
        _ => Stance.Standing
    };
}