using System.Numerics;

internal static class MovementMapper
{
    public static Vector2 Map(MovementInput input, MovementProfile profile)
    {
        return Map(input, profile.ForwardDiagonalAngleDeg, profile.BackwardDiagonalAngleDeg);
    }

    public static Vector2 Map(MovementInput input, double forwardDiagonalAngleDeg, double backwardDiagonalAngleDeg)
    {
        // Resolve intent from net axes so analog overlap (e.g. slight F+B) still picks a dominant direction.
        var threshold = MovementInput.PressThreshold;
        var forwardAxis = input.ForwardAxis;
        var strafeAxis = input.StrafeAxis;

        var forward = forwardAxis > threshold;
        var backward = forwardAxis < -threshold;
        var left = strafeAxis < -threshold;
        var right = strafeAxis > threshold;

        if (forward)
        {
            if (left)
            {
                return NormalizeOrZero(AngleToStick(-forwardDiagonalAngleDeg));
            }

            if (right)
            {
                return NormalizeOrZero(AngleToStick(forwardDiagonalAngleDeg));
            }

            return Vector2.UnitY;
        }

        if (backward)
        {
            if (left)
            {
                return NormalizeOrZero(AngleToStick(-backwardDiagonalAngleDeg));
            }

            if (right)
            {
                return NormalizeOrZero(AngleToStick(backwardDiagonalAngleDeg));
            }

            return -Vector2.UnitY;
        }

        if (left)
        {
            return -Vector2.UnitX;
        }

        if (right)
        {
            return Vector2.UnitX;
        }

        return Vector2.Zero;
    }

    public static Vector2 ApplyCurve(Vector2 stick, MovementProfile profile)
    {
        return ApplyCurve(stick, profile.ResponseCurve, profile.CurveStrength);
    }

    public static Vector2 ApplyCurve(Vector2 stick, string responseCurve, double curveStrength)
    {
        var magnitude = Math.Clamp(stick.Length(), 0f, 1f);
        if (magnitude <= 0.0001f)
        {
            return Vector2.Zero;
        }

        var curvedMagnitude = ApplyCurveToMagnitude(magnitude, responseCurve, curveStrength);
        return Vector2.Normalize(stick) * curvedMagnitude;
    }

    public static Vector2 ApplyAxisResponse(
        Vector2 stick,
        double lateralResponseMultiplier,
        double forwardResponseMultiplier)
    {
        var xScale = (float)Math.Clamp(lateralResponseMultiplier, 0.25, 4.0);
        var yScale = (float)Math.Clamp(forwardResponseMultiplier, 0.25, 4.0);
        var scaled = new Vector2(stick.X * xScale, stick.Y * yScale);

        var lengthSquared = scaled.LengthSquared();
        if (lengthSquared > 1.0f)
        {
            scaled /= MathF.Sqrt(lengthSquared);
        }

        return scaled;
    }

    public static float ApplyCurveToMagnitude(float magnitude, string responseCurve, double curveStrength)
    {
        var clampedMagnitude = Math.Clamp(magnitude, 0f, 1f);
        if (clampedMagnitude <= 0.0001f)
        {
            return 0f;
        }

        var strength = Math.Clamp(curveStrength, 0.01, 8.0);
        float curvedMagnitude = responseCurve switch
        {
            "power" => (float)Math.Pow(clampedMagnitude, strength),
            "expo" => ApplyExpoCurve(clampedMagnitude, strength),
            _ => clampedMagnitude
        };

        return Math.Clamp(curvedMagnitude, 0f, 1f);
    }

    public static float StepMagnitude(
        float currentMagnitude,
        float targetMagnitude,
        double deltaTimeSeconds,
        double accelerationPerSecond,
        double decelerationPerSecond)
    {
        var current = Math.Clamp(currentMagnitude, 0f, 1f);
        var target = Math.Clamp(targetMagnitude, 0f, 1f);
        var dt = Math.Clamp((float)deltaTimeSeconds, 0f, 0.25f);
        if (dt <= 0f)
        {
            return current;
        }

        var riseRate = Math.Clamp((float)accelerationPerSecond, 0.10f, 80.0f);
        var fallRate = Math.Clamp((float)decelerationPerSecond, 0.10f, 80.0f);
        var rate = target >= current ? riseRate : fallRate;
        var maxDelta = rate * dt;

        return MoveTowards(current, target, maxDelta);
    }

    public static Vector2 ApplyAdaptiveSmoothing(
        Vector2 current,
        Vector2 target,
        double smoothing,
        double deltaTimeSeconds,
        double nominalTickSeconds,
        double turnResponseBoost,
        double turnAngleThresholdDeg)
    {
        var response = ComputeTimeBasedResponse(smoothing, deltaTimeSeconds, nominalTickSeconds);
        if (response <= 0f)
        {
            return current;
        }

        var adaptedResponse = response;

        var currentLength = current.Length();
        var targetLength = target.Length();
        if (currentLength > 0.0001f && targetLength > 0.0001f)
        {
            var currentDirection = Vector2.Normalize(current);
            var targetDirection = Vector2.Normalize(target);
            var dot = Vector2.Dot(currentDirection, targetDirection);

            var thresholdDeg = Math.Clamp(turnAngleThresholdDeg, 0.0, 179.0);
            var thresholdCos = MathF.Cos((float)(Math.PI / 180d * thresholdDeg));
            if (dot < thresholdCos)
            {
                var boost = Math.Clamp((float)turnResponseBoost, 1.0f, 10.0f);
                adaptedResponse = Math.Clamp(response * boost, 0f, 1f);
            }
        }

        return Vector2.Lerp(current, target, adaptedResponse);
    }

    public static Vector2 ApplyDeadzone(Vector2 stick, double deadzone)
    {
        var dz = (float)Math.Clamp(deadzone, 0, 0.95);
        var length = stick.Length();
        if (length <= dz || length <= 0.0001f)
        {
            return Vector2.Zero;
        }

        var normalizedMagnitude = (length - dz) / (1f - dz);
        return Vector2.Normalize(stick) * Math.Clamp(normalizedMagnitude, 0, 1);
    }

    public static Vector2 ApplyAntiDeadzone(Vector2 stick, double antiDeadzone)
    {
        var floor = (float)Math.Clamp(antiDeadzone, 0.0, 0.30);
        if (floor <= 0.000001f)
        {
            return stick;
        }

        var length = stick.Length();
        if (length <= 0.0001f || length >= floor)
        {
            return stick;
        }

        return Vector2.Normalize(stick) * floor;
    }

    public static Vector2 ApplyOutputEpsilonHysteresis(
        Vector2 stick,
        double epsilon,
        double hysteresis,
        ref bool zeroLatched)
    {
        var enterThreshold = (float)Math.Clamp(epsilon, 0, 0.25);
        var band = (float)Math.Clamp(hysteresis, 0, 0.25);
        var exitThreshold = Math.Clamp(enterThreshold + band, enterThreshold, 0.25f);
        var length = stick.Length();

        if (zeroLatched)
        {
            if (length < exitThreshold)
            {
                return Vector2.Zero;
            }

            zeroLatched = false;
            return stick;
        }

        if (length <= enterThreshold)
        {
            zeroLatched = true;
            return Vector2.Zero;
        }

        return stick;
    }

    public static bool IsTurnBeyondThreshold(Vector2 current, Vector2 target, double thresholdDeg)
    {
        var currentLength = current.Length();
        var targetLength = target.Length();
        if (currentLength <= 0.0001f || targetLength <= 0.0001f)
        {
            return false;
        }

        var currentDirection = Vector2.Normalize(current);
        var targetDirection = Vector2.Normalize(target);
        var dot = Math.Clamp(Vector2.Dot(currentDirection, targetDirection), -1f, 1f);
        var threshold = Math.Clamp(thresholdDeg, 0.0, 179.0);
        var thresholdCos = MathF.Cos((float)(Math.PI / 180d * threshold));
        return dot < thresholdCos;
    }

    public static bool TryGetAngleDeltaDegrees(Vector2 from, Vector2 to, out double angleDeltaDeg)
    {
        var fromLength = from.Length();
        var toLength = to.Length();
        if (fromLength <= 0.0001f || toLength <= 0.0001f)
        {
            angleDeltaDeg = 0;
            return false;
        }

        var fromDirection = Vector2.Normalize(from);
        var toDirection = Vector2.Normalize(to);
        var dot = Math.Clamp(Vector2.Dot(fromDirection, toDirection), -1f, 1f);
        angleDeltaDeg = Math.Acos(dot) * 180d / Math.PI;
        return true;
    }

    public static Vector2 ApplyTurnRateClamp(
        Vector2 requestedTarget,
        ref Vector2 lastDirection,
        double maxTurnRateDegPerSec,
        double stepSeconds)
    {
        var magnitude = requestedTarget.Length();
        if (magnitude <= 0.0001f)
        {
            return Vector2.Zero;
        }

        var targetDirection = Vector2.Normalize(requestedTarget);
        if (lastDirection.LengthSquared() <= 0.0001f)
        {
            lastDirection = targetDirection;
            return targetDirection * Math.Clamp(magnitude, 0f, 1f);
        }

        var maxRate = Math.Clamp(maxTurnRateDegPerSec, 90.0, 10000.0);
        var dt = Math.Clamp(stepSeconds, 0.0001, 0.25);
        var maxRadians = (float)(Math.PI / 180d * maxRate * dt);

        var currentDirection = Vector2.Normalize(lastDirection);
        var signedAngle = SignedAngleRadians(currentDirection, targetDirection);
        var clampedAngle = Math.Clamp(signedAngle, -maxRadians, maxRadians);

        var clampedDirection = Rotate(currentDirection, clampedAngle);
        if (clampedDirection.LengthSquared() <= 0.0001f)
        {
            clampedDirection = targetDirection;
        }
        else
        {
            clampedDirection = Vector2.Normalize(clampedDirection);
        }

        lastDirection = clampedDirection;
        return clampedDirection * Math.Clamp(magnitude, 0f, 1f);
    }

    private static float ComputeTimeBasedResponse(double smoothing, double deltaTimeSeconds, double nominalTickSeconds)
    {
        var smooth = (float)Math.Clamp(smoothing, 0, 0.99);
        if (smooth <= 0.000001f)
        {
            return 1f;
        }

        var dt = Math.Clamp((float)deltaTimeSeconds, 0f, 0.25f);
        if (dt <= 0f)
        {
            return 0f;
        }

        var nominal = Math.Clamp((float)nominalTickSeconds, 0.001f, 0.05f);
        var retention = MathF.Pow(smooth, dt / nominal);
        return 1f - Math.Clamp(retention, 0f, 0.999999f);
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        if (maxDelta <= 0f)
        {
            return current;
        }

        if (Math.Abs(target - current) <= maxDelta)
        {
            return target;
        }

        return current + MathF.Sign(target - current) * maxDelta;
    }

    private static Vector2 AngleToStick(double degreesFromForward)
    {
        var radians = (float)(Math.PI / 180d * degreesFromForward);
        var x = MathF.Sin(radians);
        var y = MathF.Cos(radians);
        return new Vector2(x, y);
    }

    private static Vector2 NormalizeOrZero(Vector2 value)
    {
        if (value.LengthSquared() <= 0.0001f)
        {
            return Vector2.Zero;
        }

        return Vector2.Normalize(value);
    }

    private static float ApplyExpoCurve(float magnitude, double strength)
    {
        var k = Math.Clamp(strength, 0.01, 8.0);
        var numerator = Math.Exp(k * magnitude) - 1d;
        var denominator = Math.Exp(k) - 1d;
        if (denominator <= double.Epsilon)
        {
            return magnitude;
        }

        return (float)(numerator / denominator);
    }

    private static Vector2 Rotate(Vector2 vector, float radians)
    {
        var cos = MathF.Cos(radians);
        var sin = MathF.Sin(radians);
        return new Vector2(
            vector.X * cos - vector.Y * sin,
            vector.X * sin + vector.Y * cos);
    }

    private static float SignedAngleRadians(Vector2 from, Vector2 to)
    {
        var dot = Math.Clamp(Vector2.Dot(from, to), -1f, 1f);
        var cross = from.X * to.Y - from.Y * to.X;
        return MathF.Atan2(cross, dot);
    }
}

internal readonly record struct MovementInput(float ForwardValue, float BackwardValue, float LeftValue, float RightValue)
{
    public const float PressThreshold = 0.02f;

    public MovementInput(bool forward, bool backward, bool left, bool right)
        : this(forward ? 1f : 0f, backward ? 1f : 0f, left ? 1f : 0f, right ? 1f : 0f)
    {
    }

    public bool Forward => ForwardValue > PressThreshold;
    public bool Backward => BackwardValue > PressThreshold;
    public bool Left => LeftValue > PressThreshold;
    public bool Right => RightValue > PressThreshold;

    public float ForwardAxis => Math.Clamp(ForwardValue - BackwardValue, -1f, 1f);
    public float StrafeAxis => Math.Clamp(RightValue - LeftValue, -1f, 1f);

    public float DirectionalMagnitude
    {
        get
        {
            var magnitude = Math.Max(MathF.Abs(ForwardAxis), MathF.Abs(StrafeAxis));
            return Math.Clamp(magnitude, 0f, 1f);
        }
    }

    public bool HasDirectionalInput => DirectionalMagnitude > PressThreshold;

    public bool IsPureStrafe => MathF.Abs(StrafeAxis) > PressThreshold && MathF.Abs(ForwardAxis) <= PressThreshold;

    public bool IsBinaryDirectional =>
        IsApproximatelyBinary(ForwardValue)
        && IsApproximatelyBinary(BackwardValue)
        && IsApproximatelyBinary(LeftValue)
        && IsApproximatelyBinary(RightValue);

    public static MovementInput FromAnalog(float forward, float backward, float left, float right)
    {
        return new MovementInput(
            Math.Clamp(forward, 0f, 1f),
            Math.Clamp(backward, 0f, 1f),
            Math.Clamp(left, 0f, 1f),
            Math.Clamp(right, 0f, 1f));
    }

    private static bool IsApproximatelyBinary(float value)
    {
        return value <= 0.0001f || value >= 0.9999f;
    }
}
