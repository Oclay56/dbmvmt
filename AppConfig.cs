internal sealed class AppConfig
{
    public string ForwardKey { get; set; } = "W";
    public string BackwardKey { get; set; } = "S";
    public string LeftKey { get; set; } = "A";
    public string RightKey { get; set; } = "D";
    public string ToggleKey { get; set; } = "F8";
    public bool EnableGlobalHotkeys { get; set; } = true;
    public bool EnableAutoSave { get; set; } = false;
    public bool EnableMinimizeToTray { get; set; } = true;
    public string InputBackend { get; set; } = "keyboard";
    public int PollIntervalMs { get; set; } = 4;
    public bool EnableEngineDiagnostics { get; set; } = false;
    public int DiagnosticsIntervalMs { get; set; } = 2000;
    public string ThemeMode { get; set; } = "dark";
    public string DefaultProfile { get; set; } = "DBMVMT";
    public MovementProfile[] Profiles { get; set; } = [];

    // Legacy fallback settings used to auto-create a profile if Profiles is empty.
    public double ForwardDiagonalAngleDeg { get; set; } = 63;
    public double BackwardDiagonalAngleDeg { get; set; } = 135;
    public double Smoothing { get; set; } = 0.35;
    public double Deadzone { get; set; } = 0.03;
    public double OutputEpsilon { get; set; } = 0.02;
    public double OutputEpsilonHysteresis { get; set; } = 0.01;
    public double AccelerationPerSecond { get; set; } = 9.0;
    public double DecelerationPerSecond { get; set; } = 13.0;
    public double TurnResponseBoost { get; set; } = 2.0;
    public double TurnAngleThresholdDeg { get; set; } = 35.0;
    public double TurnHysteresisDeg { get; set; } = 5.0;
    public double LateralResponseMultiplier { get; set; } = 1.0;
    public double ForwardResponseMultiplier { get; set; } = 1.0;
    public double EngageResponseMultiplier { get; set; } = 1.0;
    public double ReleaseResponseMultiplier { get; set; } = 1.0;
    public double TurnResponseMultiplier { get; set; } = 1.0;
    public double MaxTurnRateDegPerSec { get; set; } = 2160.0;
    public double AntiDeadzone { get; set; } = 0.0;
    public bool SnapToZeroWhenIdle { get; set; } = true;
    public bool OnlySendAxisOnChange { get; set; } = true;
    public bool SuppressKeysWhenActive { get; set; } = true;
}

internal sealed class MovementProfile
{
    public string Name { get; set; } = "DBMVMT";
    public double ForwardDiagonalAngleDeg { get; set; } = 63;
    public double BackwardDiagonalAngleDeg { get; set; } = 135;
    public double Smoothing { get; set; } = 0.14;
    public double Deadzone { get; set; } = 0.06;
    public double OutputEpsilon { get; set; } = 0.025;
    public double OutputEpsilonHysteresis { get; set; } = 0.01;
    public double AccelerationPerSecond { get; set; } = 9.0;
    public double DecelerationPerSecond { get; set; } = 13.0;
    public double TurnResponseBoost { get; set; } = 2.0;
    public double TurnAngleThresholdDeg { get; set; } = 35.0;
    public double TurnHysteresisDeg { get; set; } = 5.0;
    public double LateralResponseMultiplier { get; set; } = 1.0;
    public double ForwardResponseMultiplier { get; set; } = 1.0;
    public double EngageResponseMultiplier { get; set; } = 1.0;
    public double ReleaseResponseMultiplier { get; set; } = 1.0;
    public double TurnResponseMultiplier { get; set; } = 1.0;
    public double MaxTurnRateDegPerSec { get; set; } = 2160.0;
    public double AntiDeadzone { get; set; } = 0.0;
    public string ResponseCurve { get; set; } = "linear";
    public double CurveStrength { get; set; } = 1.35;
    public bool SnapToZeroWhenIdle { get; set; } = true;
    public bool OnlySendAxisOnChange { get; set; } = true;
    public bool SuppressKeysWhenActive { get; set; } = true;
}
