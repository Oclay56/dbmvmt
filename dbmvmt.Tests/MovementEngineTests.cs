using System.Numerics;

public sealed class MovementEngineTests
{
    [Fact]
    public void VectorDynamics_ConvergesAndRemainsBounded()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();
        var input = new MovementInput(true, false, false, false);

        Vector2 output = Vector2.Zero;
        for (var i = 0; i < 600; i++)
        {
            output = engine.Update(1.0 / 240.0, true, input, tuning, snapToZeroWhenIdle: false).OutputStick;
            Assert.False(float.IsNaN(output.X) || float.IsNaN(output.Y));
            Assert.True(output.Length() <= 1.0001f);
        }

        Assert.True(output.Length() > 0.70f);
    }

    [Fact]
    public void OppositeInput_DoesNotPreloadBurst()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();
        var opposite = new MovementInput(true, true, false, false);

        Vector2 output = Vector2.Zero;
        for (var i = 0; i < 300; i++)
        {
            output = engine.Update(1.0 / 240.0, true, opposite, tuning, snapToZeroWhenIdle: false).OutputStick;
        }

        Assert.True(output.Length() < 0.05f);

        var forward = new MovementInput(true, false, false, false);
        var firstForward = engine.Update(1.0 / 240.0, true, forward, tuning, snapToZeroWhenIdle: false).OutputStick;
        Assert.True(firstForward.Length() < 0.50f);
    }

    [Fact]
    public void AnalogOpposingForwardBackward_UsesDominantDirection()
    {
        var input = MovementInput.FromAnalog(0.80f, 0.30f, 0f, 0f);
        var mapped = MovementMapper.Map(input, 63.0, 135.0);

        Assert.True(mapped.Y > 0.90f);
        Assert.InRange(Math.Abs(mapped.X), 0f, 0.01f);
    }

    [Fact]
    public void AnalogOpposingLeftRight_UsesDominantDirection()
    {
        var input = MovementInput.FromAnalog(0f, 0f, 0.20f, 0.85f);
        var mapped = MovementMapper.Map(input, 63.0, 135.0);

        Assert.True(mapped.X > 0.90f);
        Assert.InRange(Math.Abs(mapped.Y), 0f, 0.01f);
    }

    [Fact]
    public void TurnRateClamp_RespectsConfiguredLimit()
    {
        var lastDirection = Vector2.UnitY;
        var requested = Vector2.UnitX;
        var clamped = MovementMapper.ApplyTurnRateClamp(requested, ref lastDirection, maxTurnRateDegPerSec: 90, stepSeconds: 0.1);

        var angle = AngleDeg(Vector2.UnitY, Vector2.Normalize(clamped));
        Assert.InRange(angle, 0, 9.1f);
    }

    [Fact]
    public void EngageMultiplier_AffectsInitialResponsiveness()
    {
        var slowEngine = new MovementEngine();
        var fastEngine = new MovementEngine();
        var slow = BaselineTuning() with { EngageResponseMultiplier = 1.0 };
        var fast = BaselineTuning() with { EngageResponseMultiplier = 3.0 };
        var input = new MovementInput(true, false, false, false);

        Vector2 slowOut = Vector2.Zero;
        Vector2 fastOut = Vector2.Zero;
        for (var i = 0; i < 30; i++)
        {
            slowOut = slowEngine.Update(1.0 / 500.0, true, input, slow, snapToZeroWhenIdle: false).OutputStick;
            fastOut = fastEngine.Update(1.0 / 500.0, true, input, fast, snapToZeroWhenIdle: false).OutputStick;
        }

        Assert.True(fastOut.Length() > slowOut.Length());
    }

    [Fact]
    public void PureStrafe_RemovesForwardDriftAfterTurn()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();

        for (var i = 0; i < 220; i++)
        {
            engine.Update(1.0 / 240.0, true, new MovementInput(true, false, false, false), tuning, snapToZeroWhenIdle: false);
        }

        Vector2 strafe = Vector2.Zero;
        for (var i = 0; i < 260; i++)
        {
            strafe = engine.Update(1.0 / 240.0, true, new MovementInput(false, false, false, true), tuning, snapToZeroWhenIdle: false).OutputStick;
        }

        Assert.True(Math.Abs(strafe.Y) < 0.02f);
        Assert.True(strafe.X > 0.70f);
    }

    [Fact]
    public void AxisResponseMultiplier_ChangesDiagonalBias()
    {
        var normalEngine = new MovementEngine();
        var boostedEngine = new MovementEngine();
        var normal = BaselineTuning() with { LateralResponseMultiplier = 1.0 };
        var boosted = BaselineTuning() with { LateralResponseMultiplier = 1.6 };

        Vector2 normalOut = Vector2.Zero;
        Vector2 boostedOut = Vector2.Zero;
        for (var i = 0; i < 220; i++)
        {
            normalOut = normalEngine.Update(1.0 / 240.0, true, new MovementInput(true, false, true, false), normal, snapToZeroWhenIdle: false).OutputStick;
            boostedOut = boostedEngine.Update(1.0 / 240.0, true, new MovementInput(true, false, true, false), boosted, snapToZeroWhenIdle: false).OutputStick;
        }

        var normalRatio = Math.Abs(normalOut.X) / Math.Max(0.0001f, Math.Abs(normalOut.Y));
        var boostedRatio = Math.Abs(boostedOut.X) / Math.Max(0.0001f, Math.Abs(boostedOut.Y));
        Assert.True(boostedRatio > normalRatio);
    }

    [Fact]
    public void TurnHysteresis_IgnoresTinyAngleChanges()
    {
        var current = Vector2.Normalize(new Vector2(0.95f, 0.31f));
        var smallChange = Vector2.Normalize(new Vector2(0.93f, 0.37f));

        Assert.True(MovementMapper.TryGetAngleDeltaDegrees(current, smallChange, out var angleDeltaDeg));
        Assert.InRange(angleDeltaDeg, 0.0, 6.0);

        var consideredTurn = MovementMapper.IsTurnBeyondThreshold(current, smallChange, thresholdDeg: 12.0);
        Assert.False(consideredTurn);
    }

    [Fact]
    public void AntiDeadzone_BehavesAsFloorWithoutCreatingInputFromZero()
    {
        var zero = MovementMapper.ApplyAntiDeadzone(Vector2.Zero, 0.1);
        Assert.Equal(Vector2.Zero, zero);

        var tiny = new Vector2(0.02f, 0f);
        var lifted = MovementMapper.ApplyAntiDeadzone(tiny, 0.1);
        Assert.InRange(lifted.Length(), 0.099f, 0.101f);

        var alreadyLarge = new Vector2(0.4f, 0f);
        var unchanged = MovementMapper.ApplyAntiDeadzone(alreadyLarge, 0.1);
        Assert.True(Math.Abs(unchanged.Length() - alreadyLarge.Length()) < 0.0001f);
    }

    [Fact]
    public void FixedStep_IsStableAcrossJitteredFrameTimes()
    {
        var baseline = RunScriptedPath(new[] { 1.0 / 120.0 });
        var jittered = RunScriptedPath(new[] { 0.004, 0.009, 0.006, 0.008, 0.005 });

        var delta = Vector2.Distance(baseline, jittered);
        Assert.True(delta < 0.08f);
    }

    [Theory]
    [InlineData("linear")]
    [InlineData("power")]
    [InlineData("expo")]
    public void Curves_AreMonotonicAndBounded(string curve)
    {
        float last = 0f;
        for (var i = 0; i <= 100; i++)
        {
            var t = i / 100f;
            var value = MovementMapper.ApplyCurveToMagnitude(t, curve, curve == "linear" ? 1.0 : 1.25);
            Assert.InRange(value, 0f, 1f);
            Assert.True(value >= last - 0.0001f);
            last = value;
        }
    }

    [Fact]
    public void ResponseCurve_AffectsEarlyRuntimeOutput()
    {
        var linearEngine = new MovementEngine();
        var powerEngine = new MovementEngine();
        var linear = BaselineTuning() with { ResponseCurve = "linear", CurveStrength = 1.0 };
        var power = BaselineTuning() with { ResponseCurve = "power", CurveStrength = 1.8 };
        var input = new MovementInput(true, false, false, false);

        Vector2 linearOut = Vector2.Zero;
        Vector2 powerOut = Vector2.Zero;
        for (var i = 0; i < 16; i++)
        {
            linearOut = linearEngine.Update(1.0 / 240.0, true, input, linear, snapToZeroWhenIdle: false).OutputStick;
            powerOut = powerEngine.Update(1.0 / 240.0, true, input, power, snapToZeroWhenIdle: false).OutputStick;
        }

        Assert.True(linearOut.Length() > powerOut.Length());
    }

    [Fact]
    public void FirstDirectionalPress_HasImmediateEngageKick()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning() with
        {
            ResponseCurve = "power",
            CurveStrength = 1.25,
            Deadzone = 0.0,
            OutputEpsilon = 0.0,
            OutputEpsilonHysteresis = 0.0
        };

        var first = engine.Update(
            1.0 / 240.0,
            true,
            new MovementInput(true, false, false, false),
            tuning,
            snapToZeroWhenIdle: false).OutputStick;

        Assert.True(first.Length() > 0.005f);
    }

    [Fact]
    public void AnalogEngage_DoesNotApplyDigitalStartupFloor()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning() with
        {
            Deadzone = 0.0,
            OutputEpsilon = 0.0,
            OutputEpsilonHysteresis = 0.0
        };

        var first = engine.Update(
            1.0 / 240.0,
            true,
            MovementInput.FromAnalog(0.20f, 0f, 0f, 0f),
            tuning,
            snapToZeroWhenIdle: false).OutputStick;

        Assert.True(first.Length() < 0.25f);
    }

    [Fact]
    public void LargeFrameDelta_ReportsDroppedStepBatches()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();
        var input = new MovementInput(true, false, false, false);

        var result = engine.Update(0.5, true, input, tuning, snapToZeroWhenIdle: false);

        Assert.Equal(32, result.Substeps);
        Assert.True(result.DroppedStepBatches >= 1);
    }

    [Fact]
    public void DeterministicReplay_StrafeHeadingStaysNearLateral()
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();
        var sequence = new[]
        {
            (Input: new MovementInput(true, false, false, false), Frames: 100),
            (Input: new MovementInput(false, false, false, true), Frames: 200),
            (Input: new MovementInput(false, false, false, true), Frames: 200)
        };

        foreach (var segment in sequence)
        {
            for (var i = 0; i < segment.Frames; i++)
            {
                engine.Update(1.0 / 240.0, true, segment.Input, tuning, snapToZeroWhenIdle: false);
            }
        }

        var output = engine.CurrentStick;
        Assert.True(Math.Abs(output.Y) < 0.02f);
        Assert.True(output.X > 0.70f);
    }

    private static Vector2 RunScriptedPath(IReadOnlyList<double> frameDurations)
    {
        var engine = new MovementEngine();
        var tuning = BaselineTuning();
        var script = new[]
        {
            (Input: new MovementInput(true, false, false, false), Duration: 0.35),
            (Input: new MovementInput(false, false, false, true), Duration: 0.35),
            (Input: new MovementInput(false, false, false, false), Duration: 0.25)
        };

        var index = 0;
        foreach (var stage in script)
        {
            var remaining = stage.Duration;
            while (remaining > 0)
            {
                var dt = frameDurations[index % frameDurations.Count];
                index++;
                if (dt > remaining)
                {
                    dt = remaining;
                }

                engine.Update(dt, true, stage.Input, tuning, snapToZeroWhenIdle: false);
                remaining -= dt;
            }
        }

        return engine.CurrentStick;
    }

    private static float AngleDeg(Vector2 from, Vector2 to)
    {
        var dot = Math.Clamp(Vector2.Dot(Vector2.Normalize(from), Vector2.Normalize(to)), -1f, 1f);
        return (float)(Math.Acos(dot) * 180d / Math.PI);
    }

    private static LiveTuningSnapshot BaselineTuning()
    {
        return new LiveTuningSnapshot(
            63.0,
            135.0,
            0.10,
            0.05,
            0.02,
            "power",
            1.25,
            0.01,
            9.0,
            13.0,
            2.0,
            35.0,
            5.0,
            1.0,
            1.0,
            1.0,
            1.0,
            1.0,
            2160.0,
            0.0);
    }
}
