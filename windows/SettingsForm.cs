namespace Vocee;

sealed class SettingsForm : Form
{
    readonly AppSettings settings;
    readonly TextBox urlBox = new() { Width = 420, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    readonly ComboBox modelBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly ComboBox languageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly HotkeyTextBox hotkeyBox = new() { ReadOnly = true, Width = 240, Cursor = Cursors.Hand };
    readonly NumericUpDown barScaleBox = new() { Minimum = 0.5m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 1, Width = 70 };
    readonly CheckBox pasteBox = new() { Text = "Paste into the active window after transcribing", AutoSize = true };
    readonly CheckBox startupBox = new() { Text = "Start Vocee when I sign in to Windows", AutoSize = true };
    readonly Label statusLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(330, 0), Margin = new Padding(6, 8, 3, 3) };
    readonly Label hotkeyHint = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(420, 0) };
    Hotkey hotkey;

    public SettingsForm(AppSettings settings)
    {
        this.settings = settings;

        Text = "Vocee Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var testButton = new Button { Text = "Test", AutoSize = true };
        testButton.Click += async (_, _) => await TestConnectionAsync();
        var testRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        testRow.Controls.AddRange([testButton, statusLabel]);

        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true };
        AddRow(layout, "Vocee server", urlBox);
        AddRow(layout, "", testRow);
        AddRow(layout, "Server model", modelBox);
        AddRow(layout, "Language", languageBox);
        AddRow(layout, "Hotkey", hotkeyBox);
        AddRow(layout, "", hotkeyHint);
        AddRow(layout, "Waveform size", barScaleBox);
        AddRow(layout, "", pasteBox);
        AddRow(layout, "", startupBox);

        var save = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true };
        save.Click += (_, _) => SaveAndClose();
        cancel.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, save]);
        int buttonRow = layout.RowCount++;
        layout.Controls.Add(buttons, 0, buttonRow);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        ClearFocusOnBackgroundClick(this);
        AcceptButton = save;
        CancelButton = cancel;

        urlBox.Text = settings.SttBaseUrl;
        modelBox.Items.AddRange(Enum.GetValues<WhisperModel>().Cast<object>().ToArray());
        modelBox.SelectedItem = settings.WhisperModel;
        languageBox.Items.AddRange(Enum.GetValues<WhisperLanguage>().Cast<object>().ToArray());
        languageBox.SelectedItem = settings.WhisperLanguage;
        if (!Hotkey.TryParse(settings.Hotkey, out hotkey)) hotkey = new Hotkey(HotkeyModifiers.Control, Keys.Space);
        hotkeyBox.Text = hotkey.ToString();
        hotkeyBox.KeyDown += OnHotkeyKeyDown;
        hotkeyBox.KeyUp += OnHotkeyKeyUp;
        hotkeyBox.Enter += (_, _) => StartHotkeyCapture();
        hotkeyBox.Leave += (_, _) => StopHotkeyCapture();
        StopHotkeyCapture();
        barScaleBox.Value = Math.Clamp((decimal)settings.BarScale, barScaleBox.Minimum, barScaleBox.Maximum);
        pasteBox.Checked = settings.PasteOnFinish;
        startupBox.Checked = StartWithWindows.IsEnabled;
    }

    static void AddRow(TableLayoutPanel layout, string label, Control control)
    {
        int row = layout.RowCount++;
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 3) }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    // Clicks on the form, panels and labels don't take focus in WinForms, so the hotkey box
    // would stay in capture mode. Clear the active control so it loses focus (and Leave fires).
    void ClearFocusOnBackgroundClick(Control control)
    {
        if (control is Form or Panel or Label)
            control.MouseDown += (_, _) => ActiveControl = null;
        foreach (Control child in control.Controls)
            ClearFocusOnBackgroundClick(child);
    }

    static readonly Color CaptureBackColor = Color.FromArgb(255, 244, 196);
    static readonly Color CapturedBackColor = Color.FromArgb(214, 240, 214);
    static readonly Color CaptureHintColor = Color.FromArgb(0, 102, 204);
    static readonly Color WarningHintColor = Color.FromArgb(196, 43, 28);

    void StartHotkeyCapture()
    {
        hotkeyBox.BackColor = CaptureBackColor;
        hotkeyBox.Text = "Press new hotkey…";
        SetHotkeyHint("Press the new key combination.", CaptureHintColor);
    }

    void StopHotkeyCapture()
    {
        hotkeyBox.BackColor = SystemColors.Window;
        hotkeyBox.Text = hotkey.ToString();
        SetHotkeyHint("Click the box, then press the new key combination.", SystemColors.GrayText);
    }

    void SetHotkeyHint(string text, Color color)
    {
        hotkeyHint.Text = text;
        hotkeyHint.ForeColor = color;
    }

    void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (Hotkey.FromKeyEvent(e) is not { } pressed)
        {
            ShowHeldModifiers(e.Modifiers);
            return;
        }
        bool isFunctionKey = pressed.Key >= Keys.F1 && pressed.Key <= Keys.F24;
        if (pressed.Modifiers == HotkeyModifiers.None && !isFunctionKey)
        {
            hotkeyBox.BackColor = CaptureBackColor;
            hotkeyBox.Text = pressed.ToString();
            SetHotkeyHint("Add Ctrl, Alt or Shift so normal typing isn't captured.", WarningHintColor);
            return;
        }
        hotkey = pressed;
        hotkeyBox.BackColor = CapturedBackColor;
        hotkeyBox.Text = hotkey.ToString();
        SetHotkeyHint("Click Save to apply.", CaptureHintColor);
    }

    void OnHotkeyKeyUp(object? sender, KeyEventArgs e)
    {
        // While nothing has been captured yet, keep the box in sync with the modifiers still held.
        if (hotkeyBox.BackColor == CaptureBackColor) ShowHeldModifiers(e.Modifiers);
    }

    void ShowHeldModifiers(Keys modifiers)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(Keys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(Keys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(Keys.Shift)) parts.Add("Shift");
        hotkeyBox.BackColor = CaptureBackColor;
        hotkeyBox.Text = parts.Count == 0 ? "Press new hotkey…" : string.Join("+", parts) + "+…";
    }

    async Task TestConnectionAsync()
    {
        var url = urlBox.Text.Trim();
        statusLabel.Text = "Checking…";
        try
        {
            await SttClient.PingAsync(url);
            statusLabel.Text = $"Connected to {url}";
        }
        catch (Exception ex)
        {
            statusLabel.Text = $"Not reachable: {ex.Message}";
        }
    }

    void SaveAndClose()
    {
        var url = urlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            statusLabel.Text = "Enter a URL like http://192.168.1.20:9991";
            return;
        }

        settings.SttBaseUrl = url;
        settings.WhisperModel = (WhisperModel)modelBox.SelectedItem!;
        settings.WhisperLanguage = (WhisperLanguage)languageBox.SelectedItem!;
        settings.Hotkey = hotkey.ToString();
        settings.BarScale = (double)barScaleBox.Value;
        settings.PasteOnFinish = pasteBox.Checked;
        try
        {
            settings.Save();
            StartWithWindows.SetEnabled(startupBox.Checked);
        }
        catch (Exception ex)
        {
            statusLabel.Text = $"Could not save: {ex.Message}";
            return;
        }
        Close();
    }

    // A read-only TextBox still shows a blinking caret while focused, which makes the
    // hotkey box look editable. The edit control recreates its caret on focus, clicks
    // and text changes, so hide it again after every message while we have focus.
    sealed class HotkeyTextBox : TextBox
    {
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (Focused) NativeMethods.HideCaret(Handle);
        }
    }
}
