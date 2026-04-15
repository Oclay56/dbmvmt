using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class WebTuningForm : Form
{
    private const string FrontendHostName = "appassets.dbmvmt.local";

    private readonly LiveTuningState _tuningState;
    private readonly Func<LiveTuningSnapshot, string, string?> _saveSnapshot;
    private readonly Func<bool, string?> _setDebugMode;
    private readonly Func<bool, string?> _setGlobalHotkeys;
    private readonly Func<bool, string?> _setAutoSave;
    private readonly Func<bool, string?> _setMinimizeToTray;
    private readonly Action _onExitRequested;
    private readonly string _frontendDistDirectory;
    private readonly WebView2 _webView;
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _autoSaveTimer;

    private bool _webViewReady;
    private bool _closeNotified;
    private bool _isExitingFromTray;
    private string _currentThemeMode;
    private string _savedThemeMode;
    private bool _debugMode;
    private bool _globalHotkeysEnabled;
    private bool _autoSaveEnabled;
    private bool _minimizeToTrayEnabled;
    private readonly string _toggleHotkey;
    private string _statusMessage = "No pending changes.";

    public static bool CanUse(string frontendDistDirectory, out string reason)
    {
        var indexPath = Path.Combine(frontendDistDirectory, "index.html");
        if (!File.Exists(indexPath))
        {
            reason = $"frontend not found at {indexPath}";
            return false;
        }

        try
        {
            var version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (string.IsNullOrWhiteSpace(version))
            {
                reason = "WebView2 runtime not detected";
                return false;
            }
        }
        catch (Exception ex)
        {
            reason = $"WebView2 runtime unavailable: {ex.Message}";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public WebTuningForm(
        LiveTuningState tuningState,
        string profileName,
        string initialThemeMode,
        bool initialDebugMode,
        bool initialGlobalHotkeysEnabled,
        bool initialAutoSaveEnabled,
        bool initialMinimizeToTrayEnabled,
        string toggleHotkey,
        Func<LiveTuningSnapshot, string, string?> saveSnapshot,
        Func<bool, string?> setDebugMode,
        Func<bool, string?> setGlobalHotkeys,
        Func<bool, string?> setAutoSave,
        Func<bool, string?> setMinimizeToTray,
        Action onExitRequested,
        string frontendDistDirectory)
    {
        _tuningState = tuningState;
        _saveSnapshot = saveSnapshot;
        _setDebugMode = setDebugMode;
        _setGlobalHotkeys = setGlobalHotkeys;
        _setAutoSave = setAutoSave;
        _setMinimizeToTray = setMinimizeToTray;
        _onExitRequested = onExitRequested;
        _currentThemeMode = NormalizeThemeMode(initialThemeMode);
        _savedThemeMode = _currentThemeMode;
        _debugMode = initialDebugMode;
        _globalHotkeysEnabled = initialGlobalHotkeysEnabled;
        _autoSaveEnabled = initialAutoSaveEnabled;
        _minimizeToTrayEnabled = initialMinimizeToTrayEnabled;
        _toggleHotkey = string.IsNullOrWhiteSpace(toggleHotkey) ? "F8" : toggleHotkey.Trim().ToUpperInvariant();

        _frontendDistDirectory = frontendDistDirectory;
        var indexPath = Path.Combine(_frontendDistDirectory, "index.html");
        if (!File.Exists(indexPath))
        {
            throw new FileNotFoundException("frontend index.html not found", indexPath);
        }

        Text = $"DBMVMT - {profileName}";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1260, 920);
        MinimumSize = new Size(1000, 760);

        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // Ignore icon extraction failures and keep default.
        }

        _webView = new WebView2
        {
            Dock = DockStyle.Fill
        };
        Controls.Add(_webView);

        _autoSaveTimer = new System.Windows.Forms.Timer
        {
            Interval = 300
        };
        _autoSaveTimer.Tick += (_, _) => HandleAutoSaveTimerTick();

        _trayIcon = new NotifyIcon
        {
            Icon = Icon ?? SystemIcons.Application,
            Text = "DBMVMT",
            Visible = false
        };

        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Open", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("Exit", null, (_, _) =>
        {
            _isExitingFromTray = true;
            _trayIcon.Visible = false;
            BeginInvoke(new Action(Close));
        });
        _trayIcon.ContextMenuStrip = trayMenu;
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

        Shown += HandleShown;
        FormClosing += HandleFormClosing;
        FormClosed += HandleFormClosed;
        Resize += HandleResize;
    }

    private async void HandleShown(object? sender, EventArgs e)
    {
        try
        {
            await _webView.EnsureCoreWebView2Async();
            if (_webView.CoreWebView2 is null)
            {
                throw new InvalidOperationException("WebView2 initialization returned null CoreWebView2.");
            }

            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _webView.CoreWebView2.WebMessageReceived += HandleWebMessageReceived;
            _webView.CoreWebView2.NavigationCompleted += HandleNavigationCompleted;

            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                FrontendHostName,
                _frontendDistDirectory,
                CoreWebView2HostResourceAccessKind.Allow);

            _webViewReady = true;
            _webView.CoreWebView2.Navigate($"https://{FrontendHostName}/index.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to initialize desktop frontend.\n\n{ex.Message}",
                "Frontend Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }

    private void HandleNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            return;
        }

        _statusMessage = $"Frontend failed to load ({e.WebErrorStatus}).";
        Console.WriteLine(_statusMessage);

        MessageBox.Show(
            this,
            $"Frontend failed to load ({e.WebErrorStatus}).\n\nFalling back to classic tuner is recommended if this persists.",
            "Frontend Load Error",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void HandleWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;

            if (!root.TryGetProperty("type", out var typeElement))
            {
                return;
            }

            var messageType = typeElement.GetString();
            switch (messageType)
            {
                case "ready":
                    SendState();
                    break;
                case "set-parameter":
                    HandleSetParameter(root);
                    break;
                case "set-response-curve":
                    HandleSetResponseCurve(root);
                    break;
                case "set-theme":
                    HandleSetTheme(root);
                    break;
                case "set-debug-mode":
                    HandleSetDebugMode(root);
                    break;
                case "set-global-hotkeys":
                    HandleSetGlobalHotkeys(root);
                    break;
                case "set-auto-save":
                    HandleSetAutoSave(root);
                    break;
                case "set-minimize-to-tray":
                    HandleSetMinimizeToTray(root);
                    break;
                case "reset-og":
                    HandleResetOg();
                    break;
                case "save":
                    HandleSave();
                    break;
                case "window-action":
                    HandleWindowAction(root);
                    break;
            }
        }
        catch (Exception ex)
        {
            _statusMessage = $"Frontend bridge error: {ex.Message}";
            SendState();
        }
    }

    private void HandleSetParameter(JsonElement root)
    {
        if (!root.TryGetProperty("key", out var keyElement)
            || !root.TryGetProperty("value", out var valueElement)
            || valueElement.ValueKind != JsonValueKind.Number)
        {
            return;
        }

        var key = keyElement.GetString();
        if (string.IsNullOrWhiteSpace(key) || !valueElement.TryGetDouble(out var value))
        {
            return;
        }

        ApplyParameter(key, value);
        if (_autoSaveEnabled)
        {
            QueueAutoSave();
        }
        else
        {
            _statusMessage = HasUnsavedChanges()
                ? "Changes pending..."
                : "No pending changes.";
        }

        SendState();
    }

    private void HandleSetResponseCurve(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var curveElement))
        {
            return;
        }

        _tuningState.SetResponseCurve(curveElement.GetString());
        if (_autoSaveEnabled)
        {
            QueueAutoSave();
        }
        else
        {
            _statusMessage = HasUnsavedChanges()
                ? "Changes pending..."
                : "No pending changes.";
        }

        SendState();
    }

    private void HandleSetTheme(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var themeElement))
        {
            return;
        }

        _currentThemeMode = NormalizeThemeMode(themeElement.GetString());
        if (_autoSaveEnabled)
        {
            QueueAutoSave();
        }
        else
        {
            _statusMessage = HasUnsavedChanges()
                ? "Changes pending..."
                : "No pending changes.";
        }

        SendState();
    }

    private void HandleSetDebugMode(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var debugElement)
            || (debugElement.ValueKind != JsonValueKind.True && debugElement.ValueKind != JsonValueKind.False))
        {
            return;
        }

        var enabled = debugElement.GetBoolean();
        var error = _setDebugMode(enabled);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _statusMessage = "Debug mode update failed.";
            SendSaveResult(false, error);
            SendState();
            return;
        }

        _debugMode = enabled;
        _statusMessage = enabled ? "Debug mode enabled." : "Debug mode disabled.";
        SendState();
    }

    private void HandleSetGlobalHotkeys(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var globalHotkeysElement)
            || (globalHotkeysElement.ValueKind != JsonValueKind.True && globalHotkeysElement.ValueKind != JsonValueKind.False))
        {
            return;
        }

        var enabled = globalHotkeysElement.GetBoolean();
        var error = _setGlobalHotkeys(enabled);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _statusMessage = "Global hotkeys update failed.";
            SendSaveResult(false, error);
            SendState();
            return;
        }

        _globalHotkeysEnabled = enabled;
        _statusMessage = enabled ? "Global hotkeys enabled." : "Global hotkeys disabled.";
        SendState();
    }

    private void HandleSetAutoSave(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var autoSaveElement)
            || (autoSaveElement.ValueKind != JsonValueKind.True && autoSaveElement.ValueKind != JsonValueKind.False))
        {
            return;
        }

        var enabled = autoSaveElement.GetBoolean();
        var error = _setAutoSave(enabled);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _statusMessage = "Auto-save update failed.";
            SendSaveResult(false, error);
            SendState();
            return;
        }

        _autoSaveEnabled = enabled;
        _statusMessage = enabled ? "Auto-save enabled." : "Auto-save disabled.";
        if (_autoSaveEnabled && HasUnsavedChanges())
        {
            QueueAutoSave();
        }

        SendState();
    }

    private void HandleSetMinimizeToTray(JsonElement root)
    {
        if (!root.TryGetProperty("value", out var minimizeToTrayElement)
            || (minimizeToTrayElement.ValueKind != JsonValueKind.True && minimizeToTrayElement.ValueKind != JsonValueKind.False))
        {
            return;
        }

        var enabled = minimizeToTrayElement.GetBoolean();
        var error = _setMinimizeToTray(enabled);
        if (!string.IsNullOrWhiteSpace(error))
        {
            _statusMessage = "Minimize-to-tray update failed.";
            SendSaveResult(false, error);
            SendState();
            return;
        }

        _minimizeToTrayEnabled = enabled;
        if (!enabled)
        {
            RestoreFromTray();
        }

        _statusMessage = enabled ? "Minimize-to-tray enabled." : "Minimize-to-tray disabled.";
        SendState();
    }

    private void HandleResetOg()
    {
        _tuningState.SetAll(LiveTuningSnapshot.OgDefaults);
        if (_autoSaveEnabled)
        {
            QueueAutoSave();
        }
        else
        {
            _statusMessage = "Reset to OG preset.";
        }

        SendState();
    }

    private void HandleSave()
    {
        var success = SaveCurrentSnapshot(showMessageOnError: false, out var message);
        SendSaveResult(success, message);
        SendState();
    }

    private void HandleWindowAction(JsonElement root)
    {
        if (!root.TryGetProperty("action", out var actionElement))
        {
            return;
        }

        var action = actionElement.GetString();
        switch (action)
        {
            case "minimize":
                WindowState = FormWindowState.Minimized;
                break;
            case "maximize":
                WindowState = WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal
                    : FormWindowState.Maximized;
                break;
            case "close":
                Close();
                break;
        }
    }

    private void QueueAutoSave()
    {
        _statusMessage = "Auto-saving...";
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void HandleAutoSaveTimerTick()
    {
        _autoSaveTimer.Stop();
        if (!_autoSaveEnabled || !HasUnsavedChanges())
        {
            return;
        }

        var success = SaveCurrentSnapshot(showMessageOnError: false, out var message);
        _statusMessage = success
            ? $"Auto-saved at {DateTime.Now:HH:mm:ss}."
            : "Auto-save failed.";
        if (!success)
        {
            SendSaveResult(false, message);
        }

        SendState();
    }

    private void MinimizeToTray()
    {
        _trayIcon.Visible = true;
        ShowInTaskbar = false;
        Hide();
    }

    private void RestoreFromTray()
    {
        if (Visible && ShowInTaskbar)
        {
            return;
        }

        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
        _trayIcon.Visible = false;
    }

    private void HandleResize(object? sender, EventArgs e)
    {
        if (_minimizeToTrayEnabled && WindowState == FormWindowState.Minimized)
        {
            MinimizeToTray();
        }
    }

    private void ApplyParameter(string key, double value)
    {
        switch (key)
        {
            case nameof(LiveTuningSnapshot.ForwardDiagonalAngleDeg):
                _tuningState.SetForwardDiagonalAngleDeg(value);
                break;
            case nameof(LiveTuningSnapshot.BackwardDiagonalAngleDeg):
                _tuningState.SetBackwardDiagonalAngleDeg(value);
                break;
            case nameof(LiveTuningSnapshot.Smoothing):
                _tuningState.SetSmoothing(value);
                break;
            case nameof(LiveTuningSnapshot.Deadzone):
                _tuningState.SetDeadzone(value);
                break;
            case nameof(LiveTuningSnapshot.OutputEpsilon):
                _tuningState.SetOutputEpsilon(value);
                break;
            case nameof(LiveTuningSnapshot.CurveStrength):
                _tuningState.SetCurveStrength(value);
                break;
            case nameof(LiveTuningSnapshot.OutputEpsilonHysteresis):
                _tuningState.SetOutputEpsilonHysteresis(value);
                break;
            case nameof(LiveTuningSnapshot.AccelerationPerSecond):
                _tuningState.SetAccelerationPerSecond(value);
                break;
            case nameof(LiveTuningSnapshot.DecelerationPerSecond):
                _tuningState.SetDecelerationPerSecond(value);
                break;
            case nameof(LiveTuningSnapshot.TurnResponseBoost):
                _tuningState.SetTurnResponseBoost(value);
                break;
            case nameof(LiveTuningSnapshot.TurnAngleThresholdDeg):
                _tuningState.SetTurnAngleThresholdDeg(value);
                break;
            case nameof(LiveTuningSnapshot.TurnHysteresisDeg):
                _tuningState.SetTurnHysteresisDeg(value);
                break;
            case nameof(LiveTuningSnapshot.LateralResponseMultiplier):
                _tuningState.SetLateralResponseMultiplier(value);
                break;
            case nameof(LiveTuningSnapshot.ForwardResponseMultiplier):
                _tuningState.SetForwardResponseMultiplier(value);
                break;
            case nameof(LiveTuningSnapshot.EngageResponseMultiplier):
                _tuningState.SetEngageResponseMultiplier(value);
                break;
            case nameof(LiveTuningSnapshot.ReleaseResponseMultiplier):
                _tuningState.SetReleaseResponseMultiplier(value);
                break;
            case nameof(LiveTuningSnapshot.TurnResponseMultiplier):
                _tuningState.SetTurnResponseMultiplier(value);
                break;
            case nameof(LiveTuningSnapshot.MaxTurnRateDegPerSec):
                _tuningState.SetMaxTurnRateDegPerSec(value);
                break;
            case nameof(LiveTuningSnapshot.AntiDeadzone):
                _tuningState.SetAntiDeadzone(value);
                break;
        }
    }

    private void SendSaveResult(bool success, string message)
    {
        if (!_webViewReady || _webView.CoreWebView2 is null)
        {
            return;
        }

        var payload = new
        {
            type = "save-result",
            success,
            message
        };

        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
    }

    private void SendState()
    {
        if (!_webViewReady || _webView.CoreWebView2 is null)
        {
            return;
        }

        var snapshot = _tuningState.Current;
        var payload = new
        {
            type = "state",
            payload = new
            {
                config = new
                {
                    snapshot.ForwardDiagonalAngleDeg,
                    snapshot.BackwardDiagonalAngleDeg,
                    snapshot.Smoothing,
                    snapshot.Deadzone,
                    snapshot.OutputEpsilon,
                    snapshot.CurveStrength,
                    snapshot.OutputEpsilonHysteresis,
                    snapshot.AccelerationPerSecond,
                    snapshot.DecelerationPerSecond,
                    snapshot.TurnResponseBoost,
                    snapshot.TurnAngleThresholdDeg,
                    snapshot.TurnHysteresisDeg,
                    snapshot.LateralResponseMultiplier,
                    snapshot.ForwardResponseMultiplier,
                    snapshot.EngageResponseMultiplier,
                    snapshot.ReleaseResponseMultiplier,
                    snapshot.TurnResponseMultiplier,
                    snapshot.MaxTurnRateDegPerSec,
                    snapshot.AntiDeadzone
                },
                responseCurve = snapshot.ResponseCurve,
                theme = _currentThemeMode,
                debugMode = _debugMode,
                globalHotkeysEnabled = _globalHotkeysEnabled,
                autoSaveEnabled = _autoSaveEnabled,
                minimizeToTrayEnabled = _minimizeToTrayEnabled,
                toggleHotkey = _toggleHotkey,
                hasChanges = HasUnsavedChanges(),
                statusMessage = _statusMessage
            }
        };

        _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
    }

    private bool SaveCurrentSnapshot(bool showMessageOnError, out string message)
    {
        var error = _saveSnapshot(_tuningState.Current, _currentThemeMode);
        if (!string.IsNullOrWhiteSpace(error))
        {
            message = error;
            _statusMessage = "Save failed.";

            if (showMessageOnError)
            {
                MessageBox.Show(
                    this,
                    error,
                    "Save Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }

            return false;
        }

        _tuningState.MarkSaved();
        _savedThemeMode = _currentThemeMode;
        _statusMessage = $"Saved to disk at {DateTime.Now:HH:mm:ss}.";
        message = _statusMessage;
        return true;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_isExitingFromTray
            && _minimizeToTrayEnabled
            && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            MinimizeToTray();
            return;
        }

        if (!HasUnsavedChanges())
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "You have unsaved tuning changes. Save before closing?",
            "Unsaved Changes",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question);

        if (result == DialogResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (result == DialogResult.Yes && !SaveCurrentSnapshot(showMessageOnError: true, out _))
        {
            e.Cancel = true;
            return;
        }

        SendState();
    }

    private void HandleFormClosed(object? sender, FormClosedEventArgs e)
    {
        if (_closeNotified)
        {
            return;
        }

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _autoSaveTimer.Stop();
        _autoSaveTimer.Dispose();

        _closeNotified = true;
        _onExitRequested();
    }

    private bool HasUnsavedChanges()
    {
        return _tuningState.HasUnsavedChanges()
            || !string.Equals(_currentThemeMode, _savedThemeMode, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeThemeMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "dark";
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized is "dark" or "light"
            ? normalized
            : "dark";
    }
}
