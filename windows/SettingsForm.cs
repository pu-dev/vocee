namespace Vocee;

sealed class SettingsForm : Form
{
    readonly AppSettings settings;
    readonly TextBox urlBox = new() { Width = 240 };
    readonly ComboBox modelBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly ComboBox languageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly TextBox hotkeyBox = new() { ReadOnly = true, Width = 240, Cursor = Cursors.Hand };
    readonly NumericUpDown barScaleBox = new() { Minimum = 0.5m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 1, Width = 70 };
    readonly CheckBox pasteBox = new() { Text = "Paste into the active window after transcribing", AutoSize = true };
    readonly CheckBox startupBox = new() { Text = "Start Vocee when I sign in to Windows", AutoSize = true };
    readonly Label statusLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(320, 0) };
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
        var urlRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        urlRow.Controls.AddRange([urlBox, testButton]);

        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true };
        AddRow(layout, "Whisper server", urlRow);
        AddRow(layout, "", statusLabel);
        AddRow(layout, "Whisper model", modelBox);
        AddRow(layout, "Language", languageBox);
        AddRow(layout, "Hotkey", hotkeyBox);
        AddRow(layout, "", new Label { Text = "Click the box, then press the new key combination.", AutoSize = true, ForeColor = SystemColors.GrayText });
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

    void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (Hotkey.FromKeyEvent(e) is not { } pressed) return; // only modifiers so far
        bool isFunctionKey = pressed.Key >= Keys.F1 && pressed.Key <= Keys.F24;
        if (pressed.Modifiers == HotkeyModifiers.None && !isFunctionKey)
        {
            statusLabel.Text = "Add Ctrl, Alt or Shift so normal typing isn't captured.";
            return;
        }
        hotkey = pressed;
        hotkeyBox.Text = hotkey.ToString();
        statusLabel.Text = "";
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
}
