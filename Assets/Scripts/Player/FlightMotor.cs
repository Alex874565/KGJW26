using UnityEngine;

// One world unit is one tile. Measure the run using velocity after the last collision
// so holding a direction against a wall cannot build up crossing speed.
public struct FlightMotor
{
    Vector2 previousInput;
    float runTiles;

    public Vector2 Step(Vector2 velocity, Vector2 input, bool escaping, float seconds, FeelSettings feel)
    {
        if (input.sqrMagnitude < 0.0001f)
        {
            this = default;
            return Vector2.MoveTowards(velocity, Vector2.zero, feel.deceleration * seconds);
        }

        input = Vector2.ClampMagnitude(input, 1f);
        float forward = Vector2.Dot(velocity, input);
        if (forward <= 0.05f || Vector2.Dot(input, previousInput) < 0.5f)
            runTiles = 0f;
        else
            runTiles += forward * seconds;
        previousInput = input;

        // Keep short adjustments precise. Reach cruising speed after two such lengths.
        float length = Mathf.Max(0.1f, feel.shortMoveTiles);
        float pace = escaping ? 1f : Mathf.SmoothStep(feel.shortMovePace, 1f, (runTiles - length) / length);
        Vector2 target = input * (feel.moveSpeed * pace);
        // A dead stop eases out over several frames and reads as a hitch. Take the step now.
        if (velocity.sqrMagnitude < 0.2f)
            return target;
        bool turning = forward < 0.85f * velocity.magnitude;
        float rate = turning ? feel.turnAcceleration : feel.acceleration;
        return Vector2.MoveTowards(velocity, target, rate * seconds);
    }
}
