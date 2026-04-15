using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("DBMVMT runs only on Windows.");
    return 1;
}

using var singleInstance = new Mutex(true, @"Global\DBMVMT.SingleInstance", out var isFirstInstance);
if (!isFirstInstance)
{
    Console.Error.WriteLine("DBMVMT is already running. Close the other instance first.");
    return 1;
}

var configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
if (!File.Exists(configPath))
{
    configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
}

var config = ConfigLoader.LoadOrCreate(configPath);
TryCreateEngineV2Backup(configPath);
ApplyConsoleMode(config.EnableEngineDiagnostics);

if (!KeyParser.TryParse(config.ForwardKey, out var forwardKey))
{
    Console.Error.WriteLine($"Invalid ForwardKey: '{config.ForwardKey}'.");
    return 1;
}

if (!KeyParser.TryParse(config.BackwardKey, out var backwardKey))
{
    Console.Error.WriteLine($"Invalid BackwardKey: '{config.BackwardKey}'.");
    return 1;
}

if (!KeyParser.TryParse(config.LeftKey, out var leftKey))
{
    Console.Error.WriteLine($"Invalid LeftKey: '{config.LeftKey}'.");
    return 1;
}

if (!KeyParser.TryParse(config.RightKey, out var rightKey))
{
    Console.Error.WriteLine($"Invalid RightKey: '{config.RightKey}'.");
    return 1;
}

if (!KeyParser.TryParse(config.ToggleKey, out var toggleKey))
{
    Console.Error.WriteLine($"Invalid ToggleKey: '{config.ToggleKey}'.");
    return 1;
}

if (new[] { forwardKey, backwardKey, leftKey, rightKey }.Contains(toggleKey))
{
    Console.Error.WriteLine("ToggleKey cannot overlap with movement keys.");
    return 1;
}

if (config.PollIntervalMs < 1 || config.PollIntervalMs > 50)
{
    Console.Error.WriteLine("PollIntervalMs must be between 1 and 50.");
    return 1;
}

if (config.Profiles.Length == 0)
{
    Console.Error.WriteLine("No profiles configured.");
    return 1;
}

var defaultProfileIndex = Array.FindIndex(
    config.Profiles,
    profile => string.Equals(profile.Name, config.DefaultProfile, StringComparison.OrdinalIgnoreCase));
if (defaultProfileIndex < 0)
{
    defaultProfileIndex = 0;
}

var activeProfile = config.Profiles[defaultProfileIndex];
var initialThemeMode = ConfigLoader.NormalizeThemeMode(config.ThemeMode);
var tuningState = new LiveTuningState(
    new LiveTuningSnapshot(
        activeProfile.ForwardDiagonalAngleDeg,
        activeProfile.BackwardDiagonalAngleDeg,
        activeProfile.Smoothing,
        activeProfile.Deadzone,
        activeProfile.OutputEpsilon,
        activeProfile.ResponseCurve,
        activeProfile.CurveStrength,
        activeProfile.OutputEpsilonHysteresis,
        activeProfile.AccelerationPerSecond,
        activeProfile.DecelerationPerSecond,
        activeProfile.TurnResponseBoost,
        activeProfile.TurnAngleThresholdDeg,
        activeProfile.TurnHysteresisDeg,
        activeProfile.LateralResponseMultiplier,
        activeProfile.ForwardResponseMultiplier,
        activeProfile.EngageResponseMultiplier,
        activeProfile.ReleaseResponseMultiplier,
        activeProfile.TurnResponseMultiplier,
        activeProfile.MaxTurnRateDegPerSec,
        activeProfile.AntiDeadzone));

Console.WriteLine("DBMVMT started.");
Console.WriteLine($"Toggle remap: {config.ToggleKey}");
Console.WriteLine($"Global hotkeys enabled: {config.EnableGlobalHotkeys}");
Console.WriteLine($"Auto-save enabled: {config.EnableAutoSave}");
Console.WriteLine($"Minimize to tray enabled: {config.EnableMinimizeToTray}");
Console.WriteLine($"Active profile: {activeProfile.Name}");
Console.WriteLine("Remap mode: system-wide.");
Console.WriteLine($"Suppress movement keys while remap enabled: {activeProfile.SuppressKeysWhenActive}");
Console.WriteLine($"Theme mode: {initialThemeMode}");
if (activeProfile.SuppressKeysWhenActive && !IsElevated())
{
    Console.WriteLine("Health warning: suppression is enabled but DBMVMT is not elevated.");
    Console.WriteLine("Expected impact: WASD may leak through or block inconsistently.");
    Console.WriteLine("Run DBMVMT as administrator for reliable global suppression.");
}

if (config.EnableEngineDiagnostics)
{
    Console.WriteLine($"Engine diagnostics enabled ({config.DiagnosticsIntervalMs}ms interval).");
}

Console.WriteLine("Press Ctrl+C to exit.");

var movementState = new MovementKeyState();
var movementEngine = new MovementEngine();
var bindings = new ResolvedBindings(forwardKey, backwardKey, leftKey, rightKey, toggleKey);
var activeInputBackend = config.InputBackend;
WootingAnalogInputSource? wootingInput = null;
if (string.Equals(activeInputBackend, "wooting", StringComparison.OrdinalIgnoreCase))
{
    try
    {
        wootingInput = new WootingAnalogInputSource(forwardKey, backwardKey, leftKey, rightKey);
        Console.WriteLine("Input backend: wooting");
    }
    catch (Exception ex)
    {
        activeInputBackend = "keyboard";
        Console.WriteLine($"Input backend fallback -> keyboard (wooting unavailable: {ex.Message})");
    }
}
else
{
    activeInputBackend = "keyboard";
    Console.WriteLine("Input backend: keyboard");
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    cancellation.Cancel();
};

var enabled = true;
var togglePressed = false;
short lastAxisX = short.MinValue;
short lastAxisY = short.MinValue;
var nominalTickSeconds = Math.Max(config.PollIntervalMs, 1) / 1000.0;
var tickIntervalTicks = Math.Max(1L, (long)Math.Round(Math.Max(config.PollIntervalMs, 1) * Stopwatch.Frequency / 1000.0));
var frameClock = Stopwatch.StartNew();
var previousFrameTicks = frameClock.ElapsedTicks;
var nextTickTicks = previousFrameTicks;

var diagnosticsFrames = 0L;
var diagnosticsSubsteps = 0L;
var diagnosticsDroppedStepBatches = 0L;
var diagnosticsFrameSeconds = 0.0;
var diagnosticsMaxJitterSeconds = 0.0;
var diagnosticsClock = Stopwatch.StartNew();
var nextDiagnosticsAtMs = (long)config.DiagnosticsIntervalMs;
var diagnosticsEnabledFlag = config.EnableEngineDiagnostics ? 1 : 0;
var diagnosticsResetRequested = 0;
var globalHotkeysEnabledFlag = config.EnableGlobalHotkeys ? 1 : 0;
var autoSaveEnabledFlag = config.EnableAutoSave ? 1 : 0;
var minimizeToTrayEnabledFlag = config.EnableMinimizeToTray ? 1 : 0;

void ApplyConsoleMode(bool visible)
{
    if (visible)
    {
        EnsureConsoleAttachedAndShown();
        return;
    }

    HideAndDetachConsole();
}

void EnsureConsoleAttachedAndShown()
{
    var handle = GetConsoleWindow();
    if (handle == IntPtr.Zero)
    {
        const uint attachParentProcess = 0xFFFFFFFF;
        if (!AttachConsole(attachParentProcess) && !AllocConsole())
        {
            return;
        }

        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        handle = GetConsoleWindow();
    }

    if (handle != IntPtr.Zero)
    {
        const int show = 5;
        ShowWindow(handle, show);
    }
}

void HideAndDetachConsole()
{
    var handle = GetConsoleWindow();
    if (handle == IntPtr.Zero)
    {
        return;
    }

    const int hide = 0;
    ShowWindow(handle, hide);

    Console.SetOut(TextWriter.Null);
    Console.SetError(TextWriter.Null);
    FreeConsole();
}

void ResetMotionState()
{
    movementState.Reset();
    movementEngine.Reset();
    lastAxisX = short.MinValue;
    lastAxisY = short.MinValue;
    previousFrameTicks = frameClock.ElapsedTicks;
    nextTickTicks = previousFrameTicks;
}

void ResetDiagnosticsWindow()
{
    diagnosticsFrames = 0;
    diagnosticsSubsteps = 0;
    diagnosticsDroppedStepBatches = 0;
    diagnosticsFrameSeconds = 0;
    diagnosticsMaxJitterSeconds = 0;
}

void PrintDiagnosticsIfReady()
{
    if (Volatile.Read(ref diagnosticsEnabledFlag) != 1)
    {
        return;
    }

    var elapsedMs = diagnosticsClock.ElapsedMilliseconds;
    if (elapsedMs < nextDiagnosticsAtMs)
    {
        return;
    }

    if (diagnosticsFrames > 0)
    {
        var avgFrameMs = diagnosticsFrameSeconds / diagnosticsFrames * 1000.0;
        var avgSubsteps = (double)diagnosticsSubsteps / diagnosticsFrames;
        var maxJitterMs = diagnosticsMaxJitterSeconds * 1000.0;

        Console.WriteLine(
            $"Engine diag: avgFrame={avgFrameMs:F3}ms avgSubsteps={avgSubsteps:F2} droppedBatches={diagnosticsDroppedStepBatches} maxJitter={maxJitterMs:F3}ms");
    }

    ResetDiagnosticsWindow();
    while (nextDiagnosticsAtMs <= elapsedMs)
    {
        nextDiagnosticsAtMs += config.DiagnosticsIntervalMs;
    }
}

using var hook = new NativeKeyboardHook((virtualKey, isDown, isInjected) =>
{
    if (virtualKey == bindings.Toggle)
    {
        if (Volatile.Read(ref globalHotkeysEnabledFlag) != 1)
        {
            return false;
        }

        if (isDown)
        {
            if (!togglePressed)
            {
                togglePressed = true;
                enabled = !enabled;
                ResetMotionState();
                Console.WriteLine(enabled ? "Remap enabled." : "Remap disabled.");
            }
        }
        else
        {
            togglePressed = false;
        }

        return false;
    }

    if (!bindings.IsMovementKey(virtualKey))
    {
        return false;
    }

    if (string.Equals(activeInputBackend, "keyboard", StringComparison.OrdinalIgnoreCase))
    {
        movementState.Set(virtualKey, isDown, bindings);
    }

    return enabled && activeProfile.SuppressKeysWhenActive;
});

try
{
    hook.Install();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Failed to install keyboard hook: {ex.Message}");
    return 1;
}

using ViGEmClient client = new();
var controller = client.CreateXbox360Controller();

try
{
    controller.Connect();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Failed to connect virtual controller. Install ViGEmBus first. Details: {ex.Message}");
    return 1;
}

using var uiReady = new ManualResetEventSlim(false);
Exception? uiStartupException = null;
Action? requestUiClose = null;
var frontendDistPath = ResolveFrontendDistPath();

string? SaveSnapshot(LiveTuningSnapshot snapshot, string themeMode)
{
    try
    {
        activeProfile.ForwardDiagonalAngleDeg = snapshot.ForwardDiagonalAngleDeg;
        activeProfile.BackwardDiagonalAngleDeg = snapshot.BackwardDiagonalAngleDeg;
        activeProfile.Smoothing = snapshot.Smoothing;
        activeProfile.Deadzone = snapshot.Deadzone;
        activeProfile.OutputEpsilon = snapshot.OutputEpsilon;
        activeProfile.ResponseCurve = snapshot.ResponseCurve;
        activeProfile.CurveStrength = snapshot.CurveStrength;
        activeProfile.OutputEpsilonHysteresis = snapshot.OutputEpsilonHysteresis;
        activeProfile.AccelerationPerSecond = snapshot.AccelerationPerSecond;
        activeProfile.DecelerationPerSecond = snapshot.DecelerationPerSecond;
        activeProfile.TurnResponseBoost = snapshot.TurnResponseBoost;
        activeProfile.TurnAngleThresholdDeg = snapshot.TurnAngleThresholdDeg;
        activeProfile.TurnHysteresisDeg = snapshot.TurnHysteresisDeg;
        activeProfile.LateralResponseMultiplier = snapshot.LateralResponseMultiplier;
        activeProfile.ForwardResponseMultiplier = snapshot.ForwardResponseMultiplier;
        activeProfile.EngageResponseMultiplier = snapshot.EngageResponseMultiplier;
        activeProfile.ReleaseResponseMultiplier = snapshot.ReleaseResponseMultiplier;
        activeProfile.TurnResponseMultiplier = snapshot.TurnResponseMultiplier;
        activeProfile.MaxTurnRateDegPerSec = snapshot.MaxTurnRateDegPerSec;
        activeProfile.AntiDeadzone = snapshot.AntiDeadzone;

        config.ThemeMode = ConfigLoader.NormalizeThemeMode(themeMode);
        ConfigLoader.Save(configPath, config);
        Console.WriteLine($"Saved tuning to {configPath}");
        return null;
    }
    catch (Exception ex)
    {
        return $"Failed to save tuning to {configPath}. Details: {ex.Message}";
    }
}

string? SetDebugMode(bool enabled)
{
    var newValue = enabled ? 1 : 0;
    var oldValue = Interlocked.Exchange(ref diagnosticsEnabledFlag, newValue);

    try
    {
        if (enabled)
        {
            ApplyConsoleMode(true);
            Console.WriteLine($"Debug mode enabled ({config.DiagnosticsIntervalMs}ms interval).");
        }
        else
        {
            Console.WriteLine("Debug mode disabled.");
            ApplyConsoleMode(false);
        }

        config.EnableEngineDiagnostics = enabled;
        ConfigLoader.Save(configPath, config);
        Interlocked.Exchange(ref diagnosticsResetRequested, 1);
        return null;
    }
    catch (Exception ex)
    {
        Interlocked.Exchange(ref diagnosticsEnabledFlag, oldValue);
        config.EnableEngineDiagnostics = oldValue == 1;
        ApplyConsoleMode(oldValue == 1);
        return $"Failed to update debug mode. Details: {ex.Message}";
    }
}

string? SetGlobalHotkeys(bool enabled)
{
    var newValue = enabled ? 1 : 0;
    var oldValue = Interlocked.Exchange(ref globalHotkeysEnabledFlag, newValue);

    try
    {
        config.EnableGlobalHotkeys = enabled;
        ConfigLoader.Save(configPath, config);

        togglePressed = false;
        Console.WriteLine(enabled
            ? $"Global hotkeys enabled ({config.ToggleKey} toggle)."
            : "Global hotkeys disabled.");
        return null;
    }
    catch (Exception ex)
    {
        Interlocked.Exchange(ref globalHotkeysEnabledFlag, oldValue);
        config.EnableGlobalHotkeys = oldValue == 1;
        return $"Failed to update global hotkeys. Details: {ex.Message}";
    }
}

string? SetAutoSave(bool enabled)
{
    var newValue = enabled ? 1 : 0;
    var oldValue = Interlocked.Exchange(ref autoSaveEnabledFlag, newValue);

    try
    {
        config.EnableAutoSave = enabled;
        ConfigLoader.Save(configPath, config);
        Console.WriteLine(enabled
            ? "Auto-save enabled."
            : "Auto-save disabled.");
        return null;
    }
    catch (Exception ex)
    {
        Interlocked.Exchange(ref autoSaveEnabledFlag, oldValue);
        config.EnableAutoSave = oldValue == 1;
        return $"Failed to update auto-save. Details: {ex.Message}";
    }
}

string? SetMinimizeToTray(bool enabled)
{
    var newValue = enabled ? 1 : 0;
    var oldValue = Interlocked.Exchange(ref minimizeToTrayEnabledFlag, newValue);

    try
    {
        config.EnableMinimizeToTray = enabled;
        ConfigLoader.Save(configPath, config);
        Console.WriteLine(enabled
            ? "Minimize-to-tray enabled."
            : "Minimize-to-tray disabled.");
        return null;
    }
    catch (Exception ex)
    {
        Interlocked.Exchange(ref minimizeToTrayEnabledFlag, oldValue);
        config.EnableMinimizeToTray = oldValue == 1;
        return $"Failed to update minimize-to-tray. Details: {ex.Message}";
    }
}

var uiThread = new Thread(() =>
{
    try
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Form form;
        if (WebTuningForm.CanUse(frontendDistPath, out var webUiReason))
        {
            Console.WriteLine($"UI mode: desktop frontend ({frontendDistPath})");
            form = new WebTuningForm(
                tuningState,
                activeProfile.Name,
                initialThemeMode,
                Volatile.Read(ref diagnosticsEnabledFlag) == 1,
                Volatile.Read(ref globalHotkeysEnabledFlag) == 1,
                Volatile.Read(ref autoSaveEnabledFlag) == 1,
                Volatile.Read(ref minimizeToTrayEnabledFlag) == 1,
                config.ToggleKey,
                SaveSnapshot,
                SetDebugMode,
                SetGlobalHotkeys,
                SetAutoSave,
                SetMinimizeToTray,
                () => cancellation.Cancel(),
                frontendDistPath);
        }
        else
        {
            Console.WriteLine($"UI mode: classic tuner fallback ({webUiReason})");
            form = new TuningForm(
                tuningState,
                activeProfile.Name,
                initialThemeMode,
                SaveSnapshot,
                () => cancellation.Cancel());
        }

        using (form)
        {
            requestUiClose = () =>
            {
                if (form.IsDisposed)
                {
                    return;
                }

                form.BeginInvoke(new Action(() =>
                {
                    if (!form.IsDisposed)
                    {
                        form.Close();
                    }
                }));
            };

            uiReady.Set();
            Application.Run(form);
        }
    }
    catch (Exception ex)
    {
        uiStartupException = ex;
        uiReady.Set();
    }
});

uiThread.IsBackground = true;
uiThread.Name = "DBMVMT.TuningUI";
uiThread.SetApartmentState(ApartmentState.STA);
uiThread.Start();
uiReady.Wait();

if (uiStartupException is not null)
{
    Console.Error.WriteLine($"Failed to start tuning window: {uiStartupException.Message}");
    cancellation.Cancel();
    return 1;
}

ApplyConsoleMode(Volatile.Read(ref diagnosticsEnabledFlag) == 1);

try
{
    while (!cancellation.IsCancellationRequested)
    {
        NativeKeyboardHook.PumpMessages();

        if (Interlocked.Exchange(ref diagnosticsResetRequested, 0) == 1)
        {
            ResetDiagnosticsWindow();
            nextDiagnosticsAtMs = diagnosticsClock.ElapsedMilliseconds + config.DiagnosticsIntervalMs;
        }

        var frameTicks = frameClock.ElapsedTicks;
        var deltaTimeSeconds = (frameTicks - previousFrameTicks) / (double)Stopwatch.Frequency;
        previousFrameTicks = frameTicks;
        deltaTimeSeconds = Math.Clamp(deltaTimeSeconds, 0.0, 0.25);

        var inputState = string.Equals(activeInputBackend, "wooting", StringComparison.OrdinalIgnoreCase)
            ? (wootingInput?.Snapshot() ?? MovementInput.FromAnalog(0, 0, 0, 0))
            : movementState.Snapshot();
        var tuning = tuningState.Current;
        var engineResult = movementEngine.Update(
            deltaTimeSeconds,
            enabled,
            inputState,
            tuning,
            activeProfile.SnapToZeroWhenIdle);
        var stick = engineResult.OutputStick;

        if (Volatile.Read(ref diagnosticsEnabledFlag) == 1)
        {
            diagnosticsFrames++;
            diagnosticsFrameSeconds += deltaTimeSeconds;
            diagnosticsSubsteps += engineResult.Substeps;
            diagnosticsDroppedStepBatches += engineResult.DroppedStepBatches;

            var jitter = Math.Abs(deltaTimeSeconds - nominalTickSeconds);
            if (jitter > diagnosticsMaxJitterSeconds)
            {
                diagnosticsMaxJitterSeconds = jitter;
            }
        }

        var axisX = ToAxis(stick.X);
        var axisY = ToAxis(stick.Y);

        if (!activeProfile.OnlySendAxisOnChange || axisX != lastAxisX)
        {
            controller.SetAxisValue(Xbox360Axis.LeftThumbX, axisX);
            lastAxisX = axisX;
        }

        if (!activeProfile.OnlySendAxisOnChange || axisY != lastAxisY)
        {
            controller.SetAxisValue(Xbox360Axis.LeftThumbY, axisY);
            lastAxisY = axisY;
        }

        PrintDiagnosticsIfReady();
        WaitForNextTick(frameClock, tickIntervalTicks, ref nextTickTicks, cancellation.Token);
    }
}
finally
{
    cancellation.Cancel();

    try
    {
        requestUiClose?.Invoke();
    }
    catch
    {
        // Ignore UI shutdown errors during exit.
    }

    if (uiThread.IsAlive)
    {
        uiThread.Join(2000);
    }

    try
    {
        wootingInput?.Dispose();
    }
    catch
    {
        // Ignore backend shutdown errors during exit.
    }

    controller.SetAxisValue(Xbox360Axis.LeftThumbX, 0);
    controller.SetAxisValue(Xbox360Axis.LeftThumbY, 0);
    controller.Disconnect();
}

return 0;

static short ToAxis(float value)
{
    var clamped = Math.Clamp(value, -1.0f, 1.0f);
    return (short)Math.Round(clamped * short.MaxValue);
}

static bool IsElevated()
{
    if (!OperatingSystem.IsWindows())
    {
        return false;
    }

    using var identity = WindowsIdentity.GetCurrent();
    var principal = new WindowsPrincipal(identity);
    return principal.IsInRole(WindowsBuiltInRole.Administrator);
}

static void TryCreateEngineV2Backup(string configPath)
{
    try
    {
        if (!File.Exists(configPath))
        {
            return;
        }

        var configDirectory = Path.GetDirectoryName(configPath);
        if (string.IsNullOrWhiteSpace(configDirectory))
        {
            return;
        }

        var backupDirectory = Path.Combine(configDirectory, "backups");
        Directory.CreateDirectory(backupDirectory);

        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var backupPath = Path.Combine(backupDirectory, $"appsettings-before-engine-v2-{timestamp}.json");
        File.Copy(configPath, backupPath, overwrite: false);
        Console.WriteLine($"Created Engine V2 backup: {backupPath}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Warning: unable to create Engine V2 backup. Details: {ex.Message}");
    }
}

static void WaitForNextTick(
    Stopwatch clock,
    long tickIntervalTicks,
    ref long nextTickTicks,
    CancellationToken cancellationToken)
{
    nextTickTicks += tickIntervalTicks;

    var now = clock.ElapsedTicks;
    if (nextTickTicks <= now)
    {
        var missedIntervals = ((now - nextTickTicks) / tickIntervalTicks) + 1;
        nextTickTicks += missedIntervals * tickIntervalTicks;
    }

    while (!cancellationToken.IsCancellationRequested)
    {
        now = clock.ElapsedTicks;
        var remainingTicks = nextTickTicks - now;
        if (remainingTicks <= 0)
        {
            return;
        }

        var remainingMs = remainingTicks * 1000.0 / Stopwatch.Frequency;
        if (remainingMs > 2.0)
        {
            Thread.Sleep(1);
            continue;
        }

        if (remainingMs > 0.25)
        {
            Thread.Yield();
            continue;
        }

        Thread.SpinWait(64);
    }
}

static string ResolveFrontendDistPath()
{
    var candidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), "frontend", "dist"),
        Path.Combine(AppContext.BaseDirectory, "frontend", "dist"),
        Path.Combine(AppContext.BaseDirectory, "dist")
    };

    foreach (var candidate in candidates)
    {
        var indexPath = Path.Combine(candidate, "index.html");
        if (File.Exists(indexPath))
        {
            return candidate;
        }
    }

    return candidates[1];
}

[DllImport("kernel32.dll")]
static extern IntPtr GetConsoleWindow();

[DllImport("kernel32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
static extern bool AllocConsole();

[DllImport("kernel32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
static extern bool FreeConsole();

[DllImport("kernel32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
static extern bool AttachConsole(uint dwProcessId);

[DllImport("user32.dll")]
[return: MarshalAs(UnmanagedType.Bool)]
static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

internal sealed record ResolvedBindings(int Forward, int Backward, int Left, int Right, int Toggle)
{
    public bool IsMovementKey(int virtualKey)
    {
        return virtualKey == Forward
            || virtualKey == Backward
            || virtualKey == Left
            || virtualKey == Right;
    }
}

internal sealed class MovementKeyState
{
    private readonly object _sync = new();
    private bool _forward;
    private bool _backward;
    private bool _left;
    private bool _right;

    public void Set(int virtualKey, bool isDown, ResolvedBindings bindings)
    {
        lock (_sync)
        {
            if (virtualKey == bindings.Forward)
            {
                _forward = isDown;
            }
            else if (virtualKey == bindings.Backward)
            {
                _backward = isDown;
            }
            else if (virtualKey == bindings.Left)
            {
                _left = isDown;
            }
            else if (virtualKey == bindings.Right)
            {
                _right = isDown;
            }
        }
    }

    public MovementInput Snapshot()
    {
        lock (_sync)
        {
            return new MovementInput(_forward, _backward, _left, _right);
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _forward = false;
            _backward = false;
            _left = false;
            _right = false;
        }
    }
}
