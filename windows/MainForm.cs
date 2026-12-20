namespace Vocee;

/// <summary>
/// The window behind "Open Vocee" in the tray menu: a General tab with app actions
/// (app language, open log, quit, uninstall) and a Settings tab.
/// </summary>
sealed class MainForm : Form
{
    readonly AppSettings settings;
    readonly TabControl tabs = new();
    readonly TextBox urlBox = new() { Width = 420, Anchor = AnchorStyles.Left | AnchorStyles.Right };
    readonly ComboBox modelBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly ComboBox languageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly ComboBox appLanguageBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    readonly HotkeyTextBox hotkeyBox = new() { ReadOnly = true, Width = 240, Cursor = Cursors.Hand };
    readonly NumericUpDown barScaleBox = new() { Minimum = 0.5m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 1, Width = 70 };
    readonly CheckBox pasteBox = new() { AutoSize = true };
    readonly CheckBox startupBox = new() { AutoSize = true };
    readonly Label statusLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(330, 0), Margin = new Padding(6, 8, 3, 3) };
    readonly Label generalStatusLabel = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(330, 0) };
    // Every control whose text comes from Strings, so a language change can relabel the open window.
    readonly List<(Control Control, Func<string> Text)> texts = [];
    Hotkey hotkey;

    /// <param name="uninstall">Null when this copy can't uninstall itself (not installed).</param>
    public MainForm(AppSettings settings, Action openLog, Action quit, Action? uninstall)
    {
        this.settings = settings;

        Text = "Vocee";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        tabs.TabPages.Add(BuildGeneralPage(openLog, quit, uninstall));
        tabs.TabPages.Add(BuildSettingsPage());
        Controls.Add(tabs);
        ClearFocusOnBackgroundClick(this);
        ApplyTexts();
    }

    TabPage BuildGeneralPage(Action openLog, Action quit, Action? uninstall)
    {
        var page = NewPage(() => Strings.TabGeneral);

        var languageRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        languageRow.Controls.AddRange([NewLabel(() => Strings.LabelAppLanguage), appLanguageBox]);
        appLanguageBox.Format += (_, e) => e.Value = Strings.AppLanguageName((AppLanguage)e.ListItem!);
        appLanguageBox.Items.AddRange(Enum.GetValues<AppLanguage>().Cast<object>().ToArray());
        appLanguageBox.SelectedItem = settings.AppLanguage;
        appLanguageBox.SelectionChangeCommitted += (_, _) => ChangeAppLanguage((AppLanguage)appLanguageBox.SelectedItem!);

        var column = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill };
        column.Controls.Add(languageRow);
        column.Controls.Add(ActionButton(() => Strings.ButtonOpenLog, openLog));
        column.Controls.Add(ActionButton(() => Strings.ButtonQuit, quit));
        if (uninstall is not null)
            column.Controls.Add(ActionButton(() => Strings.ButtonUninstall, uninstall));
        column.Controls.Add(generalStatusLabel);
        page.Controls.Add(column);
        return page;
    }

    TabPage NewPage(Func<string> title) =>
        Localized(new TabPage { Padding = new Padding(8), UseVisualStyleBackColor = true }, title);

    Label NewLabel(Func<string> text) =>
        Localized(new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 3) }, text);

    Button ActionButton(Func<string> text, Action onClick)
    {
        var button = Localized(new Button { AutoSize = true, MinimumSize = new Size(180, 0), Margin = new Padding(3, 3, 3, 6) }, text);
        button.Click += (_, _) => onClick();
        return button;
    }

    T Localized<T>(T control, Func<string> text) where T : Control
    {
        texts.Add((control, text));
        return control;
    }

    TabPage BuildSettingsPage()
    {
        var testButton = Localized(new Button { AutoSize = true }, () => Strings.ButtonTest);
        testButton.Click += async (_, _) => await TestConnectionAsync();
        var testRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        testRow.Controls.AddRange([testButton, statusLabel]);
        Localized(pasteBox, () => Strings.PasteOnFinish);
        Localized(startupBox, () => Strings.StartWithWindows);

        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        AddRow(layout, () => Strings.LabelServer, urlBox);
        AddRow(layout, null, testRow);
        AddRow(layout, () => Strings.LabelModel, modelBox);
        AddRow(layout, () => Strings.LabelSpeechLanguage, languageBox);
        AddRow(layout, () => Strings.LabelHotkey, hotkeyBox);
        AddRow(layout, () => Strings.LabelWaveformSize, barScaleBox);
        AddRow(layout, null, pasteBox);
        AddRow(layout, null, startupBox);

        var save = Localized(new Button { AutoSize = true }, () => Strings.ButtonSave);
        var cancel = Localized(new Button { AutoSize = true }, () => Strings.ButtonCancel);
        save.Click += (_, _) => SaveAndClose();
        cancel.Click += (_, _) => Close();
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, save]);
        int buttonRow = layout.RowCount++;
        layout.Controls.Add(buttons, 0, buttonRow);
        layout.SetColumnSpan(buttons, 2);

        AcceptButton = save;
        CancelButton = cancel;

        urlBox.Text = settings.SttBaseUrl;
        modelBox.Items.AddRange(Enum.GetValues<WhisperModel>().Cast<object>().ToArray());
        modelBox.SelectedItem = settings.WhisperModel;
        languageBox.Format += (_, e) => e.Value = Strings.LanguageName((WhisperLanguage)e.ListItem!);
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

        var page = NewPage(() => Strings.TabSettings);
        page.Controls.Add(layout);
        return page;
    }

    /// <summary>
    /// The language takes effect at once (there is no Save on the General tab): it is saved,
    /// and this window is relabelled. The tray menu and tooltip follow when it next opens / this closes.
    /// Edits not yet saved on the Settings tab are kept.
    /// </summary>
    void ChangeAppLanguage(AppLanguage language)
    {
        if (language == settings.AppLanguage) return;
        var previous = settings.AppLanguage;
        settings.AppLanguage = language;
        try
        {
            settings.Save();
        }
        catch (Exception ex)
        {
            settings.AppLanguage = previous;
            appLanguageBox.SelectedItem = previous;
            generalStatusLabel.Text = Strings.CouldNotSave(ex.Message);
            return;
        }
        Strings.Apply(language);
        generalStatusLabel.Text = "";
        statusLabel.Text = "";
        ApplyTexts();
        FitTabs();
    }

    void ApplyTexts()
    {
        foreach (var (control, text) in texts) control.Text = text();
        // List items are formatted when added, so re-add them to show the new language.
        RefreshItems(languageBox);
        RefreshItems(appLanguageBox);
        if (!hotkeyBox.Focused) StopHotkeyCapture();
    }

    static void RefreshItems(ComboBox box)
    {
        var selected = box.SelectedItem;
        var items = box.Items.Cast<object>().ToArray();
        box.Items.Clear();
        box.Items.AddRange(items);
        box.SelectedItem = selected;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FitTabs();
    }

    // A TabControl doesn't size itself to its pages, so fit it to the larger one. Runs once the
    // form has been scaled for the screen's DPI, and again when the language changes the texts.
    void FitTabs()
    {
        var content = Size.Empty;
        foreach (TabPage page in tabs.TabPages)
        {
            var pageContent = page.Controls[0].GetPreferredSize(Size.Empty) + page.Padding.Size;
            content = new Size(Math.Max(content.Width, pageContent.Width), Math.Max(content.Height, pageContent.Height));
        }
        tabs.Size = content + (tabs.Size - tabs.DisplayRectangle.Size);
    }

    void AddRow(TableLayoutPanel layout, Func<string>? label, Control control)
    {
        int row = layout.RowCount++;
        layout.Controls.Add(NewLabel(label ?? (() => "")), 0, row);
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

    void StartHotkeyCapture()
    {
        hotkeyBox.BackColor = CaptureBackColor;
        hotkeyBox.Text = Strings.HotkeyPrompt;
    }

    void StopHotkeyCapture()
    {
        hotkeyBox.BackColor = SystemColors.Window;
        hotkeyBox.Text = hotkey.ToString();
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
            return;
        }
        hotkey = pressed;
        hotkeyBox.BackColor = CapturedBackColor;
        hotkeyBox.Text = hotkey.ToString();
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
        hotkeyBox.Text = parts.Count == 0 ? Strings.HotkeyPrompt : string.Join("+", parts) + "+…";
    }

    async Task TestConnectionAsync()
    {
        var url = urlBox.Text.Trim();
        statusLabel.Text = Strings.Checking;
        try
        {
            await SttClient.PingAsync(url);
            statusLabel.Text = Strings.ConnectedTo(url);
        }
        catch (Exception ex)
        {
            statusLabel.Text = Strings.NotReachable(ex.Message);
        }
    }

    void SaveAndClose()
    {
        var url = urlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            statusLabel.Text = Strings.EnterValidUrl;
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
            statusLabel.Text = Strings.CouldNotSave(ex.Message);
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
