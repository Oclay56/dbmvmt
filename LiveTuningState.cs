internal readonly record struct LiveTuningSnapshot(
    double ForwardDiagonalAngleDeg,
    double BackwardDiagonalAngleDeg,
    double Smoothing,
    double Deadzone,
    double OutputEpsilon,
    string ResponseCurve,
    double CurveStrength,
    double OutputEpsilonHysteresis,
    double AccelerationPerSecond,
    double DecelerationPerSecond,
    double TurnResponseBoost,
    double TurnAngleThresholdDeg,
    double TurnHysteresisDeg,
    double LateralResponseMultiplier,
    double ForwardResponseMultiplier,
    double EngageResponseMultiplier,
    double ReleaseResponseMultiplier,
    double TurnResponseMultiplier,
    double MaxTurnRateDegPerSec,
    double AntiDeadzone)
{
    public static LiveTuningSnapshot OgDefaults =>
        new(63.0, 135.0, 0.10, 0.05, 0.02, "power", 1.25, 0.01, 9.0, 13.0, 2.0, 35.0, 5.0, 1.0, 1.0, 1.0, 1.0, 1.0, 2160.0, 0.0);
}

internal sealed class LiveTuningState
{
    public const double ForwardDiagonalAngleMin = 1.0;
    public const double ForwardDiagonalAngleMax = 89.0;
    public const double BackwardDiagonalAngleMin = 91.0;
    public const double BackwardDiagonalAngleMax = 179.0;
    public const double SmoothingMin = 0.0;
    public const double SmoothingMax = 0.99;
    public const double DeadzoneMin = 0.0;
    public const double DeadzoneMax = 0.95;
    public const double OutputEpsilonMin = 0.0;
    public const double OutputEpsilonMax = 0.25;
    public const double CurveStrengthMin = 0.01;
    public const double CurveStrengthMax = 8.0;
    public const double OutputEpsilonHysteresisMin = 0.0;
    public const double OutputEpsilonHysteresisMax = 0.25;
    public const double AccelerationPerSecondMin = 0.10;
    public const double AccelerationPerSecondMax = 80.0;
    public const double DecelerationPerSecondMin = 0.10;
    public const double DecelerationPerSecondMax = 80.0;
    public const double TurnResponseBoostMin = 1.0;
    public const double TurnResponseBoostMax = 10.0;
    public const double TurnAngleThresholdDegMin = 0.0;
    public const double TurnAngleThresholdDegMax = 179.0;
    public const double TurnHysteresisDegMin = 0.0;
    public const double TurnHysteresisDegMax = 45.0;
    public const double AxisResponseMultiplierMin = 0.25;
    public const double AxisResponseMultiplierMax = 4.0;
    public const double EngageResponseMultiplierMin = 0.25;
    public const double EngageResponseMultiplierMax = 4.0;
    public const double ReleaseResponseMultiplierMin = 0.25;
    public const double ReleaseResponseMultiplierMax = 4.0;
    public const double TurnResponseMultiplierMin = 0.25;
    public const double TurnResponseMultiplierMax = 4.0;
    public const double MaxTurnRateDegPerSecMin = 90.0;
    public const double MaxTurnRateDegPerSecMax = 10000.0;
    public const double AntiDeadzoneMin = 0.0;
    public const double AntiDeadzoneMax = 0.30;

    private readonly object _sync = new();
    private LiveTuningSnapshot _current;
    private LiveTuningSnapshot _saved;

    public LiveTuningState(LiveTuningSnapshot initial)
    {
        var normalized = Normalize(initial);
        _current = normalized;
        _saved = normalized;
    }

    public LiveTuningSnapshot Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    public bool HasUnsavedChanges()
    {
        lock (_sync)
        {
            return !AreEquivalent(_current, _saved);
        }
    }

    public void SetForwardDiagonalAngleDeg(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                ForwardDiagonalAngleDeg = Math.Clamp(value, ForwardDiagonalAngleMin, ForwardDiagonalAngleMax)
            };
        }
    }

    public void SetBackwardDiagonalAngleDeg(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                BackwardDiagonalAngleDeg = Math.Clamp(value, BackwardDiagonalAngleMin, BackwardDiagonalAngleMax)
            };
        }
    }

    public void SetSmoothing(double value)
    {
        lock (_sync)
        {
            _current = _current with { Smoothing = Math.Clamp(value, SmoothingMin, SmoothingMax) };
        }
    }

    public void SetDeadzone(double value)
    {
        lock (_sync)
        {
            _current = _current with { Deadzone = Math.Clamp(value, DeadzoneMin, DeadzoneMax) };
        }
    }

    public void SetOutputEpsilon(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                OutputEpsilon = Math.Clamp(value, OutputEpsilonMin, OutputEpsilonMax)
            };
        }
    }

    public void SetCurveStrength(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                CurveStrength = Math.Clamp(value, CurveStrengthMin, CurveStrengthMax)
            };
        }
    }

    public void SetResponseCurve(string? value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                ResponseCurve = NormalizeCurveName(value)
            };
        }
    }

    public void SetOutputEpsilonHysteresis(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                OutputEpsilonHysteresis = Math.Clamp(value, OutputEpsilonHysteresisMin, OutputEpsilonHysteresisMax)
            };
        }
    }

    public void SetAccelerationPerSecond(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                AccelerationPerSecond = Math.Clamp(value, AccelerationPerSecondMin, AccelerationPerSecondMax)
            };
        }
    }

    public void SetDecelerationPerSecond(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                DecelerationPerSecond = Math.Clamp(value, DecelerationPerSecondMin, DecelerationPerSecondMax)
            };
        }
    }

    public void SetTurnResponseBoost(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                TurnResponseBoost = Math.Clamp(value, TurnResponseBoostMin, TurnResponseBoostMax)
            };
        }
    }

    public void SetTurnAngleThresholdDeg(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                TurnAngleThresholdDeg = Math.Clamp(value, TurnAngleThresholdDegMin, TurnAngleThresholdDegMax)
            };
        }
    }

    public void SetTurnHysteresisDeg(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                TurnHysteresisDeg = Math.Clamp(value, TurnHysteresisDegMin, TurnHysteresisDegMax)
            };
        }
    }

    public void SetLateralResponseMultiplier(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                LateralResponseMultiplier = Math.Clamp(value, AxisResponseMultiplierMin, AxisResponseMultiplierMax)
            };
        }
    }

    public void SetForwardResponseMultiplier(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                ForwardResponseMultiplier = Math.Clamp(value, AxisResponseMultiplierMin, AxisResponseMultiplierMax)
            };
        }
    }

    public void SetEngageResponseMultiplier(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                EngageResponseMultiplier = Math.Clamp(value, EngageResponseMultiplierMin, EngageResponseMultiplierMax)
            };
        }
    }

    public void SetReleaseResponseMultiplier(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                ReleaseResponseMultiplier = Math.Clamp(value, ReleaseResponseMultiplierMin, ReleaseResponseMultiplierMax)
            };
        }
    }

    public void SetTurnResponseMultiplier(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                TurnResponseMultiplier = Math.Clamp(value, TurnResponseMultiplierMin, TurnResponseMultiplierMax)
            };
        }
    }

    public void SetMaxTurnRateDegPerSec(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                MaxTurnRateDegPerSec = Math.Clamp(value, MaxTurnRateDegPerSecMin, MaxTurnRateDegPerSecMax)
            };
        }
    }

    public void SetAntiDeadzone(double value)
    {
        lock (_sync)
        {
            _current = _current with
            {
                AntiDeadzone = Math.Clamp(value, AntiDeadzoneMin, AntiDeadzoneMax)
            };
        }
    }

    public void SetAll(LiveTuningSnapshot snapshot)
    {
        lock (_sync)
        {
            _current = Normalize(snapshot);
        }
    }

    public void MarkSaved()
    {
        lock (_sync)
        {
            _saved = _current;
        }
    }

    private static LiveTuningSnapshot Normalize(LiveTuningSnapshot snapshot)
    {
        return new LiveTuningSnapshot(
            Math.Clamp(snapshot.ForwardDiagonalAngleDeg, ForwardDiagonalAngleMin, ForwardDiagonalAngleMax),
            Math.Clamp(snapshot.BackwardDiagonalAngleDeg, BackwardDiagonalAngleMin, BackwardDiagonalAngleMax),
            Math.Clamp(snapshot.Smoothing, SmoothingMin, SmoothingMax),
            Math.Clamp(snapshot.Deadzone, DeadzoneMin, DeadzoneMax),
            Math.Clamp(snapshot.OutputEpsilon, OutputEpsilonMin, OutputEpsilonMax),
            NormalizeCurveName(snapshot.ResponseCurve),
            Math.Clamp(snapshot.CurveStrength, CurveStrengthMin, CurveStrengthMax),
            Math.Clamp(snapshot.OutputEpsilonHysteresis, OutputEpsilonHysteresisMin, OutputEpsilonHysteresisMax),
            Math.Clamp(snapshot.AccelerationPerSecond, AccelerationPerSecondMin, AccelerationPerSecondMax),
            Math.Clamp(snapshot.DecelerationPerSecond, DecelerationPerSecondMin, DecelerationPerSecondMax),
            Math.Clamp(snapshot.TurnResponseBoost, TurnResponseBoostMin, TurnResponseBoostMax),
            Math.Clamp(snapshot.TurnAngleThresholdDeg, TurnAngleThresholdDegMin, TurnAngleThresholdDegMax),
            Math.Clamp(snapshot.TurnHysteresisDeg, TurnHysteresisDegMin, TurnHysteresisDegMax),
            Math.Clamp(snapshot.LateralResponseMultiplier, AxisResponseMultiplierMin, AxisResponseMultiplierMax),
            Math.Clamp(snapshot.ForwardResponseMultiplier, AxisResponseMultiplierMin, AxisResponseMultiplierMax),
            Math.Clamp(snapshot.EngageResponseMultiplier, EngageResponseMultiplierMin, EngageResponseMultiplierMax),
            Math.Clamp(snapshot.ReleaseResponseMultiplier, ReleaseResponseMultiplierMin, ReleaseResponseMultiplierMax),
            Math.Clamp(snapshot.TurnResponseMultiplier, TurnResponseMultiplierMin, TurnResponseMultiplierMax),
            Math.Clamp(snapshot.MaxTurnRateDegPerSec, MaxTurnRateDegPerSecMin, MaxTurnRateDegPerSecMax),
            Math.Clamp(snapshot.AntiDeadzone, AntiDeadzoneMin, AntiDeadzoneMax));
    }

    private static string NormalizeCurveName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "linear";
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "linear" => "linear",
            "power" => "power",
            "expo" => "expo",
            "exponential" => "expo",
            _ => "linear"
        };
    }

    private static bool AreEquivalent(LiveTuningSnapshot left, LiveTuningSnapshot right)
    {
        const double tolerance = 0.0000001;
        return Math.Abs(left.ForwardDiagonalAngleDeg - right.ForwardDiagonalAngleDeg) < tolerance
            && Math.Abs(left.BackwardDiagonalAngleDeg - right.BackwardDiagonalAngleDeg) < tolerance
            && Math.Abs(left.Smoothing - right.Smoothing) < tolerance
            && Math.Abs(left.Deadzone - right.Deadzone) < tolerance
            && Math.Abs(left.OutputEpsilon - right.OutputEpsilon) < tolerance
            && string.Equals(left.ResponseCurve, right.ResponseCurve, StringComparison.OrdinalIgnoreCase)
            && Math.Abs(left.CurveStrength - right.CurveStrength) < tolerance
            && Math.Abs(left.OutputEpsilonHysteresis - right.OutputEpsilonHysteresis) < tolerance
            && Math.Abs(left.AccelerationPerSecond - right.AccelerationPerSecond) < tolerance
            && Math.Abs(left.DecelerationPerSecond - right.DecelerationPerSecond) < tolerance
            && Math.Abs(left.TurnResponseBoost - right.TurnResponseBoost) < tolerance
            && Math.Abs(left.TurnAngleThresholdDeg - right.TurnAngleThresholdDeg) < tolerance
            && Math.Abs(left.TurnHysteresisDeg - right.TurnHysteresisDeg) < tolerance
            && Math.Abs(left.LateralResponseMultiplier - right.LateralResponseMultiplier) < tolerance
            && Math.Abs(left.ForwardResponseMultiplier - right.ForwardResponseMultiplier) < tolerance
            && Math.Abs(left.EngageResponseMultiplier - right.EngageResponseMultiplier) < tolerance
            && Math.Abs(left.ReleaseResponseMultiplier - right.ReleaseResponseMultiplier) < tolerance
            && Math.Abs(left.TurnResponseMultiplier - right.TurnResponseMultiplier) < tolerance
            && Math.Abs(left.MaxTurnRateDegPerSec - right.MaxTurnRateDegPerSec) < tolerance
            && Math.Abs(left.AntiDeadzone - right.AntiDeadzone) < tolerance;
    }
}
