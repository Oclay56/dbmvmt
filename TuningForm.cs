using System.Drawing;
using System.Windows.Forms;

internal sealed class TuningForm : Form
{
    private sealed class RowBinding
    {
        public required TrackBar Slider { get; init; }
        public required NumericUpDown Numeric { get; init; }
        public required int Scale { get; init; }
        public required Func<LiveTuningSnapshot, double> GetValue { get; init; }
        public required Action<double> SetValue { get; init; }
    }

    private sealed record ThemePalette(
        Color FormBack,
        Color Surface,
        Color SurfaceAlt,
        Color TextPrimary,
        Color TextSecondary,
        Color InputBack,
        Color InputFore,
        Color ButtonBack,
        Color ButtonFore,
        Color Border,
        Color Accent);

    private readonly LiveTuningState _tuningState;
    private readonly Func<LiveTuningSnapshot, string, string?> _saveSnapshot;
    private readonly Action _onExitRequested;
    private readonly List<RowBinding> _bindings = [];
    private readonly ComboBox _responseCurveCombo;
    private readonly ComboBox _themeModeCombo;
    private readonly Label _statusLabel;
    private readonly Label _headerLabel;
    private bool _syncing;
    private bool _closeNotified;
    private string _currentThemeMode;
    private string _savedThemeMode;

    public TuningForm(
        LiveTuningState tuningState,
        string profileName,
        string initialThemeMode,
        Func<LiveTuningSnapshot, string, string?> saveSnapshot,
        Action onExitRequested)
    {
        _tuningState = tuningState;
        _saveSnapshot = saveSnapshot;
        _onExitRequested = onExitRequested;
        _currentThemeMode = NormalizeThemeMode(initialThemeMode);
        _savedThemeMode = _currentThemeMode;

        Text = $"DBMVMT Live Tuning - {profileName}";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(1040, 920);
        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // Ignore icon extraction failures and keep default.
        }

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        _headerLabel = new Label
        {
            Text = $"Live tuning for {profileName}. Changes apply instantly; click Save to persist.",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold)
        };
        root.Controls.Add(_headerLabel, 0, 0);

        var rows = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 19,
            Padding = new Padding(0, 10, 0, 10)
        };
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        for (var i = 0; i < rows.RowCount; i++)
        {
            rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows.RowCount));
        }

        root.Controls.Add(rows, 0, 1);

        AddRow(
            rows,
            0,
            "ForwardDiagonalAngleDeg",
            LiveTuningState.ForwardDiagonalAngleMin,
            LiveTuningState.ForwardDiagonalAngleMax,
            0.1,
            10,
            1,
            snapshot => snapshot.ForwardDiagonalAngleDeg,
            _tuningState.SetForwardDiagonalAngleDeg);

        AddRow(
            rows,
            1,
            "BackwardDiagonalAngleDeg",
            LiveTuningState.BackwardDiagonalAngleMin,
            LiveTuningState.BackwardDiagonalAngleMax,
            0.1,
            10,
            1,
            snapshot => snapshot.BackwardDiagonalAngleDeg,
            _tuningState.SetBackwardDiagonalAngleDeg);

        AddRow(
            rows,
            2,
            "Smoothing",
            LiveTuningState.SmoothingMin,
            LiveTuningState.SmoothingMax,
            0.01,
            100,
            2,
            snapshot => snapshot.Smoothing,
            _tuningState.SetSmoothing);

        AddRow(
            rows,
            3,
            "Deadzone",
            LiveTuningState.DeadzoneMin,
            LiveTuningState.DeadzoneMax,
            0.01,
            100,
            2,
            snapshot => snapshot.Deadzone,
            _tuningState.SetDeadzone);

        AddRow(
            rows,
            4,
            "OutputEpsilon",
            LiveTuningState.OutputEpsilonMin,
            LiveTuningState.OutputEpsilonMax,
            0.001,
            1000,
            3,
            snapshot => snapshot.OutputEpsilon,
            _tuningState.SetOutputEpsilon);

        AddRow(
            rows,
            5,
            "CurveStrength",
            LiveTuningState.CurveStrengthMin,
            LiveTuningState.CurveStrengthMax,
            0.01,
            100,
            2,
            snapshot => snapshot.CurveStrength,
            _tuningState.SetCurveStrength);

        AddRow(
            rows,
            6,
            "OutputEpsilonHysteresis",
            LiveTuningState.OutputEpsilonHysteresisMin,
            LiveTuningState.OutputEpsilonHysteresisMax,
            0.001,
            1000,
            3,
            snapshot => snapshot.OutputEpsilonHysteresis,
            _tuningState.SetOutputEpsilonHysteresis);

        AddRow(
            rows,
            7,
            "AccelerationPerSecond",
            LiveTuningState.AccelerationPerSecondMin,
            LiveTuningState.AccelerationPerSecondMax,
            0.1,
            10,
            1,
            snapshot => snapshot.AccelerationPerSecond,
            _tuningState.SetAccelerationPerSecond);

        AddRow(
            rows,
            8,
            "DecelerationPerSecond",
            LiveTuningState.DecelerationPerSecondMin,
            LiveTuningState.DecelerationPerSecondMax,
            0.1,
            10,
            1,
            snapshot => snapshot.DecelerationPerSecond,
            _tuningState.SetDecelerationPerSecond);

        AddRow(
            rows,
            9,
            "TurnResponseBoost",
            LiveTuningState.TurnResponseBoostMin,
            LiveTuningState.TurnResponseBoostMax,
            0.1,
            10,
            1,
            snapshot => snapshot.TurnResponseBoost,
            _tuningState.SetTurnResponseBoost);

        AddRow(
            rows,
            10,
            "TurnAngleThresholdDeg",
            LiveTuningState.TurnAngleThresholdDegMin,
            LiveTuningState.TurnAngleThresholdDegMax,
            1.0,
            1,
            0,
            snapshot => snapshot.TurnAngleThresholdDeg,
            _tuningState.SetTurnAngleThresholdDeg);

        AddRow(
            rows,
            11,
            "TurnHysteresisDeg",
            LiveTuningState.TurnHysteresisDegMin,
            LiveTuningState.TurnHysteresisDegMax,
            0.1,
            10,
            1,
            snapshot => snapshot.TurnHysteresisDeg,
            _tuningState.SetTurnHysteresisDeg);

        AddRow(
            rows,
            12,
            "LateralResponseMultiplier",
            LiveTuningState.AxisResponseMultiplierMin,
            LiveTuningState.AxisResponseMultiplierMax,
            0.01,
            100,
            2,
            snapshot => snapshot.LateralResponseMultiplier,
            _tuningState.SetLateralResponseMultiplier);

        AddRow(
            rows,
            13,
            "ForwardResponseMultiplier",
            LiveTuningState.AxisResponseMultiplierMin,
            LiveTuningState.AxisResponseMultiplierMax,
            0.01,
            100,
            2,
            snapshot => snapshot.ForwardResponseMultiplier,
            _tuningState.SetForwardResponseMultiplier);

        AddRow(
            rows,
            14,
            "EngageResponseMultiplier",
            LiveTuningState.EngageResponseMultiplierMin,
            LiveTuningState.EngageResponseMultiplierMax,
            0.01,
            100,
            2,
            snapshot => snapshot.EngageResponseMultiplier,
            _tuningState.SetEngageResponseMultiplier);

        AddRow(
            rows,
            15,
            "ReleaseResponseMultiplier",
            LiveTuningState.ReleaseResponseMultiplierMin,
            LiveTuningState.ReleaseResponseMultiplierMax,
            0.01,
            100,
            2,
            snapshot => snapshot.ReleaseResponseMultiplier,
            _tuningState.SetReleaseResponseMultiplier);

        AddRow(
            rows,
            16,
            "TurnResponseMultiplier",
            LiveTuningState.TurnResponseMultiplierMin,
            LiveTuningState.TurnResponseMultiplierMax,
            0.01,
            100,
            2,
            snapshot => snapshot.TurnResponseMultiplier,
            _tuningState.SetTurnResponseMultiplier);

        AddRow(
            rows,
            17,
            "MaxTurnRateDegPerSec",
            LiveTuningState.MaxTurnRateDegPerSecMin,
            LiveTuningState.MaxTurnRateDegPerSecMax,
            10.0,
            1,
            0,
            snapshot => snapshot.MaxTurnRateDegPerSec,
            _tuningState.SetMaxTurnRateDegPerSec);

        AddRow(
            rows,
            18,
            "AntiDeadzone",
            LiveTuningState.AntiDeadzoneMin,
            LiveTuningState.AntiDeadzoneMax,
            0.001,
            1000,
            3,
            snapshot => snapshot.AntiDeadzone,
            _tuningState.SetAntiDeadzone);

        var buttonRow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Left
        };

        var saveButton = new Button
        {
            Text = "Save",
            AutoSize = true
        };
        saveButton.Click += (_, _) => _ = SaveCurrentSnapshot();

        var resetButton = new Button
        {
            Text = "Reset OG",
            AutoSize = true
        };
        resetButton.Click += (_, _) =>
        {
            _tuningState.SetAll(LiveTuningSnapshot.OgDefaults);
            RefreshFromState();
        };

        buttonRow.Controls.Add(saveButton);
        buttonRow.Controls.Add(resetButton);

        _responseCurveCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 120,
            FlatStyle = FlatStyle.Flat
        };
        _responseCurveCombo.Items.AddRange(new object[] { "power", "expo", "linear" });
        _responseCurveCombo.SelectedIndexChanged += (_, _) => HandleCurveSelectionChanged();

        _themeModeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 100,
            FlatStyle = FlatStyle.Flat
        };
        _themeModeCombo.Items.AddRange(new object[] { "dark", "light" });
        _themeModeCombo.SelectedIndexChanged += (_, _) => HandleThemeSelectionChanged();

        var curveGroup = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 0, 12, 0)
        };
        curveGroup.Controls.Add(new Label { Text = "ResponseCurve", AutoSize = true, Anchor = AnchorStyles.Left });
        curveGroup.Controls.Add(_responseCurveCombo);

        var themeGroup = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false
        };
        themeGroup.Controls.Add(new Label { Text = "Theme", AutoSize = true, Anchor = AnchorStyles.Left });
        themeGroup.Controls.Add(_themeModeCombo);

        var selectorRow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right
        };
        selectorRow.Controls.Add(curveGroup);
        selectorRow.Controls.Add(themeGroup);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(buttonRow, 0, 0);
        footer.Controls.Add(selectorRow, 1, 0);
        root.Controls.Add(footer, 0, 2);

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true
        };
        root.Controls.Add(_statusLabel, 0, 3);

        FormClosing += HandleFormClosing;
        FormClosed += HandleFormClosed;

        RefreshFromState();
        ApplyTheme();
    }

    private void AddRow(
        TableLayoutPanel rows,
        int rowIndex,
        string labelText,
        double min,
        double max,
        double increment,
        int scale,
        int decimalPlaces,
        Func<LiveTuningSnapshot, double> getValue,
        Action<double> setValue)
    {
        var label = new Label
        {
            Text = labelText,
            AutoSize = true,
            Anchor = AnchorStyles.Left
        };

        var slider = new TrackBar
        {
            Minimum = ToSlider(min, scale),
            Maximum = ToSlider(max, scale),
            TickStyle = TickStyle.None,
            SmallChange = 1,
            LargeChange = Math.Max(1, (int)Math.Round(increment * scale * 5)),
            Dock = DockStyle.Fill
        };

        var numeric = new NumericUpDown
        {
            DecimalPlaces = decimalPlaces,
            Increment = (decimal)increment,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Anchor = AnchorStyles.Left,
            Width = 100
        };

        var binding = new RowBinding
        {
            Slider = slider,
            Numeric = numeric,
            Scale = scale,
            GetValue = getValue,
            SetValue = setValue
        };

        slider.ValueChanged += (_, _) => HandleSliderChanged(binding);
        numeric.ValueChanged += (_, _) => HandleNumericChanged(binding);

        _bindings.Add(binding);

        rows.Controls.Add(label, 0, rowIndex);
        rows.Controls.Add(slider, 1, rowIndex);
        rows.Controls.Add(numeric, 2, rowIndex);
    }

    private void HandleSliderChanged(RowBinding binding)
    {
        if (_syncing)
        {
            return;
        }

        var value = binding.Slider.Value / (double)binding.Scale;
        binding.SetValue(value);
        _syncing = true;
        try
        {
            SyncBinding(binding, _tuningState.Current);
        }
        finally
        {
            _syncing = false;
        }

        UpdateStatus();
    }

    private void HandleNumericChanged(RowBinding binding)
    {
        if (_syncing)
        {
            return;
        }

        var value = (double)binding.Numeric.Value;
        binding.SetValue(value);
        _syncing = true;
        try
        {
            SyncBinding(binding, _tuningState.Current);
        }
        finally
        {
            _syncing = false;
        }

        UpdateStatus();
    }

    private void RefreshFromState()
    {
        var snapshot = _tuningState.Current;
        _syncing = true;
        try
        {
            foreach (var binding in _bindings)
            {
                SyncBinding(binding, snapshot);
            }

            SyncCurveFromState(snapshot);
            SyncThemeFromState();
        }
        finally
        {
            _syncing = false;
        }

        ApplyTheme();
        UpdateStatus();
    }

    private void SyncBinding(RowBinding binding, LiveTuningSnapshot snapshot)
    {
        var value = binding.GetValue(snapshot);
        binding.Slider.Value = Math.Clamp(ToSlider(value, binding.Scale), binding.Slider.Minimum, binding.Slider.Maximum);

        var numericValue = (decimal)value;
        if (numericValue < binding.Numeric.Minimum)
        {
            numericValue = binding.Numeric.Minimum;
        }
        else if (numericValue > binding.Numeric.Maximum)
        {
            numericValue = binding.Numeric.Maximum;
        }

        binding.Numeric.Value = numericValue;
    }

    private void HandleCurveSelectionChanged()
    {
        if (_syncing)
        {
            return;
        }

        var selected = _responseCurveCombo.SelectedItem as string ?? "linear";
        _tuningState.SetResponseCurve(selected);

        _syncing = true;
        try
        {
            SyncCurveFromState(_tuningState.Current);
        }
        finally
        {
            _syncing = false;
        }

        UpdateStatus();
    }

    private void HandleThemeSelectionChanged()
    {
        if (_syncing)
        {
            return;
        }

        _currentThemeMode = NormalizeThemeMode(_themeModeCombo.SelectedItem as string);

        _syncing = true;
        try
        {
            SyncThemeFromState();
        }
        finally
        {
            _syncing = false;
        }

        ApplyTheme();
        UpdateStatus();
    }

    private void SyncCurveFromState(LiveTuningSnapshot snapshot)
    {
        var normalized = snapshot.ResponseCurve;
        if (!_responseCurveCombo.Items.Contains(normalized))
        {
            normalized = "linear";
        }

        _responseCurveCombo.SelectedItem = normalized;
    }

    private void SyncThemeFromState()
    {
        if (!_themeModeCombo.Items.Contains(_currentThemeMode))
        {
            _currentThemeMode = "dark";
        }

        _themeModeCombo.SelectedItem = _currentThemeMode;
    }

    private bool SaveCurrentSnapshot()
    {
        var snapshot = _tuningState.Current;
        var error = _saveSnapshot(snapshot, _currentThemeMode);
        if (!string.IsNullOrWhiteSpace(error))
        {
            MessageBox.Show(
                this,
                error,
                "Save Failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return false;
        }

        _tuningState.MarkSaved();
        _savedThemeMode = _currentThemeMode;
        _statusLabel.Text = $"Saved to disk at {DateTime.Now:HH:mm:ss}.";
        return true;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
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

        if (result == DialogResult.Yes && !SaveCurrentSnapshot())
        {
            e.Cancel = true;
        }
    }

    private void HandleFormClosed(object? sender, FormClosedEventArgs e)
    {
        if (_closeNotified)
        {
            return;
        }

        _closeNotified = true;
        _onExitRequested();
    }

    private bool HasUnsavedChanges()
    {
        return _tuningState.HasUnsavedChanges()
            || !string.Equals(_currentThemeMode, _savedThemeMode, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateStatus()
    {
        _statusLabel.Text = HasUnsavedChanges()
            ? "Unsaved changes."
            : "No pending changes.";
    }

    private void ApplyTheme()
    {
        var palette = GetPalette(_currentThemeMode);
        ApplyThemeRecursive(this, palette, isRoot: true);
        _headerLabel.ForeColor = palette.TextPrimary;
        _statusLabel.ForeColor = palette.TextSecondary;
        Invalidate(true);
    }

    private static ThemePalette GetPalette(string mode)
    {
        if (string.Equals(mode, "light", StringComparison.OrdinalIgnoreCase))
        {
            return new ThemePalette(
                Color.FromArgb(245, 245, 248),
                Color.FromArgb(255, 255, 255),
                Color.FromArgb(237, 237, 242),
                Color.FromArgb(34, 34, 38),
                Color.FromArgb(90, 90, 98),
                Color.FromArgb(255, 255, 255),
                Color.FromArgb(34, 34, 38),
                Color.FromArgb(240, 240, 246),
                Color.FromArgb(34, 34, 38),
                Color.FromArgb(191, 191, 202),
                Color.FromArgb(0, 102, 204));
        }

        return new ThemePalette(
            Color.FromArgb(24, 24, 28),
            Color.FromArgb(34, 34, 40),
            Color.FromArgb(42, 42, 50),
            Color.FromArgb(236, 236, 242),
            Color.FromArgb(168, 168, 180),
            Color.FromArgb(48, 48, 58),
            Color.FromArgb(236, 236, 242),
            Color.FromArgb(60, 60, 72),
            Color.FromArgb(236, 236, 242),
            Color.FromArgb(82, 82, 96),
            Color.FromArgb(96, 156, 255));
    }

    private static void ApplyThemeRecursive(Control control, ThemePalette palette, bool isRoot = false)
    {
        if (control is Form)
        {
            control.BackColor = palette.FormBack;
            control.ForeColor = palette.TextPrimary;
        }
        else if (control is TableLayoutPanel or FlowLayoutPanel or Panel)
        {
            control.BackColor = palette.Surface;
            control.ForeColor = palette.TextPrimary;
        }
        else if (control is Label label)
        {
            label.BackColor = Color.Transparent;
            label.ForeColor = palette.TextPrimary;
        }
        else if (control is Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.SurfaceAlt;
            button.BackColor = palette.ButtonBack;
            button.ForeColor = palette.ButtonFore;
        }
        else if (control is NumericUpDown numeric)
        {
            numeric.BackColor = palette.InputBack;
            numeric.ForeColor = palette.InputFore;
            numeric.BorderStyle = BorderStyle.FixedSingle;
        }
        else if (control is ComboBox combo)
        {
            combo.BackColor = palette.InputBack;
            combo.ForeColor = palette.InputFore;
            combo.FlatStyle = FlatStyle.Flat;
        }
        else if (control is TrackBar track)
        {
            track.BackColor = palette.SurfaceAlt;
            track.ForeColor = palette.Accent;
        }
        else
        {
            if (!isRoot)
            {
                control.BackColor = palette.Surface;
                control.ForeColor = palette.TextPrimary;
            }
        }

        foreach (Control child in control.Controls)
        {
            ApplyThemeRecursive(child, palette);
        }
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

    private static int ToSlider(double value, int scale)
    {
        return (int)Math.Round(value * scale, MidpointRounding.AwayFromZero);
    }
}
