using System.Numerics;

internal readonly record struct MovementEngineUpdateResult(
    Vector2 OutputStick,
    int Substeps,
    int DroppedStepBatches);

internal enum MovementPhase
{
    Idle = 0,
    Engage = 1,
    Release = 2,
    Turn = 3,
    Steady = 4
}

internal sealed class MovementEngine
{
    private const double FixedStepSeconds = 1.0 / 500.0;
    private const int MaxSubstepsPerFrame = 32;
    private const float MinMagnitudeSquared = 0.000001f;
    private const float MinDigitalEngageMagnitude = 0.45f;

    private Vector2 _currentStick = Vector2.Zero;
    private Vector2 _velocity = Vector2.Zero;
    private double _accumulatorSeconds;
    private bool _epsilonZeroLatched = true;
    private Vector2 _lastTargetDirection = Vector2.Zero;
    private bool _turnPhaseLatched;
    private float _inputMagnitude;
    private bool _hadDirectionalInput;

    public Vector2 CurrentStick => _currentStick;
    public Vector2 Velocity => _velocity;
    public double AccumulatorSeconds => _accumulatorSeconds;
    public bool EpsilonZeroLatched => _epsilonZeroLatched;
    public Vector2 LastTargetDirection => _lastTargetDirection;

    public void Reset()
    {
        _currentStick = Vector2.Zero;
        _velocity = Vector2.Zero;
        _accumulatorSeconds = 0;
        _epsilonZeroLatched = true;
        _lastTargetDirection = Vector2.Zero;
        _turnPhaseLatched = false;
        _inputMagnitude = 0f;
        _hadDirectionalInput = false;
    }

    public MovementEngineUpdateResult Update(
        double frameDeltaSeconds,
        bool enabled,
        MovementInput input,
        LiveTuningSnapshot tuning,
        bool snapToZeroWhenIdle)
    {
        if (!enabled)
        {
            Reset();
            return new MovementEngineUpdateResult(Vector2.Zero, 0, 0);
        }

        var frameDt = Math.Clamp(frameDeltaSeconds, 0.0, 0.25);
        _accumulatorSeconds = Math.Min(_accumulatorSeconds + frameDt, FixedStepSeconds * MaxSubstepsPerFrame * 2);

        var substeps = 0;
        while (_accumulatorSeconds >= FixedStepSeconds && substeps < MaxSubstepsPerFrame)
        {
            Step(input, tuning, snapToZeroWhenIdle, (float)FixedStepSeconds);
            _accumulatorSeconds -= FixedStepSeconds;
            substeps++;
        }

        var droppedStepBatches = 0;
        if (_accumulatorSeconds >= FixedStepSeconds)
        {
            droppedStepBatches = 1;
            _accumulatorSeconds = 0;
        }

        var output = _currentStick;
        output = MovementMapper.ApplyDeadzone(output, tuning.Deadzone);
        output = MovementMapper.ApplyAntiDeadzone(output, tuning.AntiDeadzone);
        if (input.HasDirectionalInput && output.LengthSquared() > 0.000001f)
        {
            _epsilonZeroLatched = false;
        }

        output = MovementMapper.ApplyOutputEpsilonHysteresis(
            output,
            tuning.OutputEpsilon,
            tuning.OutputEpsilonHysteresis,
            ref _epsilonZeroLatched);

        return new MovementEngineUpdateResult(output, substeps, droppedStepBatches);
    }

    private void Step(MovementInput input, LiveTuningSnapshot tuning, bool snapToZeroWhenIdle, float stepSeconds)
    {
        var justEngaged = UpdateInputMagnitude(input, tuning, stepSeconds);
        var requestedTarget = BuildRequestedTarget(input, tuning, stepSeconds, _inputMagnitude);
        var noDirectionalTarget = requestedTarget.LengthSquared() <= MinMagnitudeSquared;
        if (snapToZeroWhenIdle && noDirectionalTarget)
        {
            _currentStick = Vector2.Zero;
            _velocity = Vector2.Zero;
            _lastTargetDirection = Vector2.Zero;
            _turnPhaseLatched = false;
            _inputMagnitude = 0f;
            _hadDirectionalInput = false;
            return;
        }

        ApplyEngageKickIfNeeded(justEngaged, input, requestedTarget);

        var phase = DeterminePhase(_currentStick, requestedTarget, tuning);
        IntegrateCriticallyDamped(requestedTarget, tuning, phase, stepSeconds);
        ApplyStrafeBiasGuard(input, tuning, stepSeconds);

        if (_currentStick.LengthSquared() > 1.0f)
        {
            _currentStick = Vector2.Normalize(_currentStick);
        }

        var targetIdle = requestedTarget.LengthSquared() <= MinMagnitudeSquared;
        if (targetIdle && _currentStick.LengthSquared() < MinMagnitudeSquared && _velocity.LengthSquared() < MinMagnitudeSquared)
        {
            _currentStick = Vector2.Zero;
            _velocity = Vector2.Zero;
            _turnPhaseLatched = false;
            _hadDirectionalInput = false;
        }
    }

    private bool UpdateInputMagnitude(MovementInput input, LiveTuningSnapshot tuning, float stepSeconds)
    {
        var hasDirectionalInput = input.HasDirectionalInput;
        var justEngaged = hasDirectionalInput && !_hadDirectionalInput;
        var targetMagnitude = input.DirectionalMagnitude;
        _inputMagnitude = MovementMapper.StepMagnitude(
            _inputMagnitude,
            targetMagnitude,
            stepSeconds,
            tuning.AccelerationPerSecond * tuning.EngageResponseMultiplier,
            tuning.DecelerationPerSecond * tuning.ReleaseResponseMultiplier);

        if (justEngaged)
        {
            // Keep keyboard starts responsive while avoiding oversized startup jumps.
            if (input.IsBinaryDirectional)
            {
                _inputMagnitude = Math.Max(_inputMagnitude, MinDigitalEngageMagnitude);
            }
        }

        _hadDirectionalInput = hasDirectionalInput;
        return justEngaged;
    }

    private void ApplyEngageKickIfNeeded(bool justEngaged, MovementInput input, Vector2 requestedTarget)
    {
        if (!justEngaged || !input.IsBinaryDirectional || requestedTarget.LengthSquared() <= MinMagnitudeSquared)
        {
            return;
        }

        if (_currentStick.LengthSquared() > MinMagnitudeSquared)
        {
            return;
        }

        var kickDirection = Vector2.Normalize(requestedTarget);
        var requestedMagnitude = requestedTarget.Length();
        var kickMagnitude = Math.Clamp(requestedMagnitude * 0.12f, 0.015f, 0.12f);
        _currentStick = kickDirection * kickMagnitude;
        _velocity = Vector2.Zero;
    }

    private Vector2 BuildRequestedTarget(
        MovementInput input,
        LiveTuningSnapshot tuning,
        float stepSeconds,
        float inputMagnitude)
    {
        var direction = MovementMapper.Map(
            input,
            tuning.ForwardDiagonalAngleDeg,
            tuning.BackwardDiagonalAngleDeg);

        if (direction.LengthSquared() <= MinMagnitudeSquared)
        {
            _lastTargetDirection = Vector2.Zero;
            return Vector2.Zero;
        }

        var curvedMagnitude = MovementMapper.ApplyCurveToMagnitude(
            inputMagnitude,
            tuning.ResponseCurve,
            tuning.CurveStrength);

        var requestedTarget = direction * curvedMagnitude;
        requestedTarget = MovementMapper.ApplyAxisResponse(
            requestedTarget,
            tuning.LateralResponseMultiplier,
            tuning.ForwardResponseMultiplier);

        if (input.IsPureStrafe)
        {
            var strafeMagnitude = Math.Clamp(Math.Abs(requestedTarget.X), 0f, 1f);
            if (strafeMagnitude <= 0.0001f)
            {
                _lastTargetDirection = Vector2.Zero;
                return Vector2.Zero;
            }

            var strafeDirection = requestedTarget.X < 0f ? -Vector2.UnitX : Vector2.UnitX;
            _lastTargetDirection = strafeDirection;
            return strafeDirection * strafeMagnitude;
        }

        return MovementMapper.ApplyTurnRateClamp(
            requestedTarget,
            ref _lastTargetDirection,
            tuning.MaxTurnRateDegPerSec,
            stepSeconds);
    }

    private MovementPhase DeterminePhase(Vector2 current, Vector2 target, LiveTuningSnapshot tuning)
    {
        var currentMagnitude = current.Length();
        var targetMagnitude = target.Length();

        if (currentMagnitude <= 0.0001f && targetMagnitude <= 0.0001f)
        {
            return MovementPhase.Idle;
        }

        if (IsTurnPhaseActive(current, target, tuning.TurnAngleThresholdDeg, tuning.TurnHysteresisDeg))
        {
            return MovementPhase.Turn;
        }

        if (targetMagnitude > currentMagnitude + 0.0001f)
        {
            return MovementPhase.Engage;
        }

        if (targetMagnitude < currentMagnitude - 0.0001f)
        {
            return MovementPhase.Release;
        }

        return MovementPhase.Steady;
    }

    private bool IsTurnPhaseActive(
        Vector2 current,
        Vector2 target,
        double turnAngleThresholdDeg,
        double turnHysteresisDeg)
    {
        if (!MovementMapper.TryGetAngleDeltaDegrees(current, target, out var angleDeltaDeg))
        {
            _turnPhaseLatched = false;
            return false;
        }

        var enterThreshold = Math.Clamp(turnAngleThresholdDeg, 0.0, 179.0);
        var hysteresis = Math.Clamp(turnHysteresisDeg, 0.0, 45.0);
        var exitThreshold = Math.Clamp(enterThreshold - hysteresis, 0.0, enterThreshold);

        if (_turnPhaseLatched)
        {
            if (angleDeltaDeg <= exitThreshold)
            {
                _turnPhaseLatched = false;
            }
        }
        else if (angleDeltaDeg >= enterThreshold)
        {
            _turnPhaseLatched = true;
        }

        return _turnPhaseLatched;
    }

    private void ApplyStrafeBiasGuard(MovementInput input, LiveTuningSnapshot tuning, float stepSeconds)
    {
        if (!input.IsPureStrafe)
        {
            return;
        }

        // Bias correction should trim residual forward pull without making lateral strafe feel artificially damped.
        var strafeDemand = Math.Clamp(MathF.Abs(input.StrafeAxis), 0f, 1f);
        var baseDecay = (float)(tuning.DecelerationPerSecond * tuning.ReleaseResponseMultiplier * stepSeconds);
        var currentDecay = Math.Clamp(baseDecay * 1.6f * strafeDemand, 0f, 0.85f);
        var velocityDecay = Math.Clamp(baseDecay * 1.8f * strafeDemand, 0f, 0.90f);

        _currentStick = new Vector2(_currentStick.X, _currentStick.Y * (1f - currentDecay));
        _velocity = new Vector2(_velocity.X, _velocity.Y * (1f - velocityDecay));

        if (MathF.Abs(_currentStick.Y) <= 0.0015f)
        {
            _currentStick = new Vector2(_currentStick.X, 0f);
        }

        if (MathF.Abs(_velocity.Y) <= 0.0015f)
        {
            _velocity = new Vector2(_velocity.X, 0f);
        }
    }

    private void IntegrateCriticallyDamped(
        Vector2 target,
        LiveTuningSnapshot tuning,
        MovementPhase phase,
        float stepSeconds)
    {
        var baseRate = ResolveBaseRate(phase, tuning);
        var smoothingScale = Math.Clamp(1.0 - tuning.Smoothing, 0.01, 1.0);
        var omega = (float)Math.Clamp(baseRate * 3.0 * smoothingScale, 0.5, 300.0);
        var dt = Math.Clamp(stepSeconds, 0.0001f, 0.25f);

        var acceleration = (target - _currentStick) * (omega * omega) - (2f * omega) * _velocity;
        _velocity += acceleration * dt;
        _currentStick += _velocity * dt;
    }

    private static double ResolveBaseRate(MovementPhase phase, LiveTuningSnapshot tuning)
    {
        return phase switch
        {
            MovementPhase.Engage => tuning.AccelerationPerSecond * tuning.EngageResponseMultiplier,
            MovementPhase.Release => tuning.DecelerationPerSecond * tuning.ReleaseResponseMultiplier,
            MovementPhase.Turn => tuning.AccelerationPerSecond * tuning.TurnResponseBoost * tuning.TurnResponseMultiplier,
            MovementPhase.Steady => (tuning.AccelerationPerSecond + tuning.DecelerationPerSecond) * 0.5,
            _ => tuning.DecelerationPerSecond * tuning.ReleaseResponseMultiplier
        };
    }
}
