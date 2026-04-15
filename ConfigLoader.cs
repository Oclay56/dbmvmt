using System.Text.Json;

internal static class ConfigLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static AppConfig LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = new AppConfig();
            Write(path, defaults);
            Console.WriteLine($"Created default config: {path}");
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            Normalize(loaded);
            return loaded;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to parse appsettings.json, using defaults. Details: {ex.Message}");
            return new AppConfig();
        }
    }

    public static void Save(string path, AppConfig config)
    {
        Normalize(config);
        Write(path, config);
    }

    public static string NormalizeThemeMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "dark";
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "dark" => "dark",
            "light" => "light",
            _ => "dark"
        };
    }

    public static string NormalizeInputBackend(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "keyboard";
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "keyboard" => "keyboard",
            "wooting" => "wooting",
            _ => "keyboard"
        };
    }

    private static void Write(string path, AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(path, json);
    }

    private static void Normalize(AppConfig config)
    {
        config.ForwardKey = NormalizeKey(config.ForwardKey, "W");
        config.BackwardKey = NormalizeKey(config.BackwardKey, "S");
        config.LeftKey = NormalizeKey(config.LeftKey, "A");
        config.RightKey = NormalizeKey(config.RightKey, "D");
        config.ToggleKey = NormalizeKey(config.ToggleKey, "F8");
        config.InputBackend = NormalizeInputBackend(config.InputBackend);
        config.ThemeMode = NormalizeThemeMode(config.ThemeMode);

        if (config.PollIntervalMs < 1 || config.PollIntervalMs > 50)
        {
            config.PollIntervalMs = 4;
        }

        if (config.DiagnosticsIntervalMs < 250 || config.DiagnosticsIntervalMs > 10000)
        {
            config.DiagnosticsIntervalMs = 2000;
        }

        config.ForwardDiagonalAngleDeg = config.ForwardDiagonalAngleDeg <= 0 || config.ForwardDiagonalAngleDeg >= 90
            ? 63
            : config.ForwardDiagonalAngleDeg;
        config.BackwardDiagonalAngleDeg = config.BackwardDiagonalAngleDeg <= 90 || config.BackwardDiagonalAngleDeg >= 180
            ? 135
            : config.BackwardDiagonalAngleDeg;
        config.Smoothing = Math.Clamp(config.Smoothing, 0, 0.99);
        config.Deadzone = Math.Clamp(config.Deadzone, 0, 0.95);
        config.OutputEpsilon = Math.Clamp(config.OutputEpsilon, 0, 0.25);
        config.OutputEpsilonHysteresis = Math.Clamp(config.OutputEpsilonHysteresis, 0, 0.25);
        config.AccelerationPerSecond = Math.Clamp(config.AccelerationPerSecond, 0.10, 80.0);
        config.DecelerationPerSecond = Math.Clamp(config.DecelerationPerSecond, 0.10, 80.0);
        config.TurnResponseBoost = Math.Clamp(config.TurnResponseBoost, 1.0, 10.0);
        config.TurnAngleThresholdDeg = Math.Clamp(config.TurnAngleThresholdDeg, 0.0, 179.0);
        config.TurnHysteresisDeg = Math.Clamp(config.TurnHysteresisDeg, 0.0, 45.0);
        config.LateralResponseMultiplier = Math.Clamp(config.LateralResponseMultiplier, 0.25, 4.0);
        config.ForwardResponseMultiplier = Math.Clamp(config.ForwardResponseMultiplier, 0.25, 4.0);
        config.EngageResponseMultiplier = Math.Clamp(config.EngageResponseMultiplier, 0.25, 4.0);
        config.ReleaseResponseMultiplier = Math.Clamp(config.ReleaseResponseMultiplier, 0.25, 4.0);
        config.TurnResponseMultiplier = Math.Clamp(config.TurnResponseMultiplier, 0.25, 4.0);
        config.MaxTurnRateDegPerSec = Math.Clamp(config.MaxTurnRateDegPerSec, 90.0, 10000.0);
        config.AntiDeadzone = Math.Clamp(config.AntiDeadzone, 0.0, 0.30);

        config.DefaultProfile = string.IsNullOrWhiteSpace(config.DefaultProfile)
            ? "DBMVMT"
            : config.DefaultProfile.Trim();

        if (config.Profiles is null)
        {
            config.Profiles = [];
        }

        if (config.Profiles.Length == 0)
        {
            config.Profiles = [CreateLegacyFallbackProfile(config)];
        }

        for (var i = 0; i < config.Profiles.Length; i++)
        {
            NormalizeProfile(config.Profiles[i], i);
        }

        if (!config.Profiles.Any(profile =>
            string.Equals(profile.Name, config.DefaultProfile, StringComparison.OrdinalIgnoreCase)))
        {
            config.DefaultProfile = config.Profiles[0].Name;
        }
    }

    private static MovementProfile CreateLegacyFallbackProfile(AppConfig config)
    {
        var profile = new MovementProfile
        {
            Name = "DBMVMT",
            ForwardDiagonalAngleDeg = config.ForwardDiagonalAngleDeg,
            BackwardDiagonalAngleDeg = config.BackwardDiagonalAngleDeg,
            Smoothing = config.Smoothing,
            Deadzone = config.Deadzone,
            OutputEpsilon = config.OutputEpsilon,
            OutputEpsilonHysteresis = config.OutputEpsilonHysteresis,
            AccelerationPerSecond = config.AccelerationPerSecond,
            DecelerationPerSecond = config.DecelerationPerSecond,
            TurnResponseBoost = config.TurnResponseBoost,
            TurnAngleThresholdDeg = config.TurnAngleThresholdDeg,
            TurnHysteresisDeg = config.TurnHysteresisDeg,
            LateralResponseMultiplier = config.LateralResponseMultiplier,
            ForwardResponseMultiplier = config.ForwardResponseMultiplier,
            EngageResponseMultiplier = config.EngageResponseMultiplier,
            ReleaseResponseMultiplier = config.ReleaseResponseMultiplier,
            TurnResponseMultiplier = config.TurnResponseMultiplier,
            MaxTurnRateDegPerSec = config.MaxTurnRateDegPerSec,
            AntiDeadzone = config.AntiDeadzone,
            SnapToZeroWhenIdle = config.SnapToZeroWhenIdle,
            OnlySendAxisOnChange = config.OnlySendAxisOnChange,
            SuppressKeysWhenActive = config.SuppressKeysWhenActive
        };

        NormalizeProfile(profile, 0);
        return profile;
    }

    private static void NormalizeProfile(MovementProfile profile, int index)
    {
        profile.Name = string.IsNullOrWhiteSpace(profile.Name)
            ? $"Profile{index + 1}"
            : profile.Name.Trim();

        if (profile.ForwardDiagonalAngleDeg <= 0 || profile.ForwardDiagonalAngleDeg >= 90)
        {
            profile.ForwardDiagonalAngleDeg = 63;
        }

        if (profile.BackwardDiagonalAngleDeg <= 90 || profile.BackwardDiagonalAngleDeg >= 180)
        {
            profile.BackwardDiagonalAngleDeg = 135;
        }

        profile.Smoothing = Math.Clamp(profile.Smoothing, 0, 0.99);
        profile.Deadzone = Math.Clamp(profile.Deadzone, 0, 0.95);
        profile.OutputEpsilon = Math.Clamp(profile.OutputEpsilon, 0, 0.25);
        profile.OutputEpsilonHysteresis = Math.Clamp(profile.OutputEpsilonHysteresis, 0, 0.25);
        profile.AccelerationPerSecond = Math.Clamp(profile.AccelerationPerSecond, 0.10, 80.0);
        profile.DecelerationPerSecond = Math.Clamp(profile.DecelerationPerSecond, 0.10, 80.0);
        profile.TurnResponseBoost = Math.Clamp(profile.TurnResponseBoost, 1.0, 10.0);
        profile.TurnAngleThresholdDeg = Math.Clamp(profile.TurnAngleThresholdDeg, 0.0, 179.0);
        profile.TurnHysteresisDeg = Math.Clamp(profile.TurnHysteresisDeg, 0.0, 45.0);
        profile.LateralResponseMultiplier = Math.Clamp(profile.LateralResponseMultiplier, 0.25, 4.0);
        profile.ForwardResponseMultiplier = Math.Clamp(profile.ForwardResponseMultiplier, 0.25, 4.0);
        profile.EngageResponseMultiplier = Math.Clamp(profile.EngageResponseMultiplier, 0.25, 4.0);
        profile.ReleaseResponseMultiplier = Math.Clamp(profile.ReleaseResponseMultiplier, 0.25, 4.0);
        profile.TurnResponseMultiplier = Math.Clamp(profile.TurnResponseMultiplier, 0.25, 4.0);
        profile.MaxTurnRateDegPerSec = Math.Clamp(profile.MaxTurnRateDegPerSec, 90.0, 10000.0);
        profile.AntiDeadzone = Math.Clamp(profile.AntiDeadzone, 0.0, 0.30);
        profile.CurveStrength = Math.Clamp(profile.CurveStrength, 0.01, 8.0);
        profile.ResponseCurve = NormalizeCurveName(profile.ResponseCurve);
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

    private static string NormalizeKey(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return value.Trim().ToUpperInvariant();
    }
}
