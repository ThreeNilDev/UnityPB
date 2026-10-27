using UnityEngine;

public static class Ballistics
{
    public static Vector3 PredictAimPoint(Vector3 from, Vector3 targetPosition,
        Vector3 targetVelocity, float muzzleVelocity, float gravity)
    {
        float speed = Mathf.Max(muzzleVelocity, 0.01f);

        float flight = Vector3.Distance(from, targetPosition) / speed;
        Vector3 led = targetPosition + targetVelocity * flight;

        flight = Vector3.Distance(from, led) / speed;
        float drop = 0.5f * Mathf.Abs(gravity) * flight * flight;

        return led + Vector3.up * drop;
    }
}