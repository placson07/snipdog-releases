using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SnipDog
{
    public sealed class SettingsForm : Form
    {
        private readonly Dictionary<string, TextBox> _shortcutBoxes = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        private readonly AppSettings _working;
        private ThemePalette _theme;

        private string _selectedThemeMode;
        private readonly Dictionary<string, Button> _themeModeBtns = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly ComboBox _afterSnipCombo;
        private readonly TextBox _saveFolderBox;
        private readonly TextBox _filenameFormatBox;
        private readonly Label _filenamePreviewLbl;
        private readonly TextBox _repoBox;
        private readonly CheckBox _autoUpdateCheck;
        private readonly Label _errorLabel;
        private readonly Label _updateStatusLabel;
        private readonly Label _hintLabel;
        private readonly Panel _scrollPanel;
        private readonly TableLayoutPanel _bodyPanel;
        private readonly List<GroupBox> _groups = new List<GroupBox>();
        private readonly List<Label> _fieldLabels = new List<Label>();
        private readonly List<Button> _secondaryBtns = new List<Button>();
        private readonly LinkLabel _supportLink;
        private readonly LinkLabel _shareLink;
        private Button _saveBtn;

        public AppSettings ResultSettings { get; private set; }
        public event Func<string, System.Threading.Tasks.Task<string>> CheckUpdatesRequested;

        public SettingsForm(AppSettings current)
        {
            _working = current.Clone();
            ResultSettings = current.Clone();
            _theme = ThemeManager.Resolve(_working.Theme);

            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "SnipDog Settings";
            Size = new Size(710, 780);
            MinimumSize = new Size(610, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = true;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(16)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            _hintLabel = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Text = "Click any shortcut field and press a key combination to change it.",
                Margin = new Padding(0, 0, 0, 12)
            };
            root.Controls.Add(_hintLabel, 0, 0);

            _scrollPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            root.Controls.Add(_scrollPanel, 0, 1);

            _bodyPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(0, 0, 10, 8)
            };
            _bodyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _bodyPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _bodyPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _bodyPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _bodyPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _scrollPanel.Controls.Add(_bodyPanel);

            // 1. General (Theme + After taking a snip + Save folder + Filename format)
            var generalGroup = CreateGroup("General");
            var genGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 4,
                Margin = new Padding(0)
            };
            genGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165f));
            genGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            genGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            genGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            genGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            genGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var themeLbl = CreateFieldLabel("Appearance:");
            _selectedThemeMode = ThemeManager.NormalizeMode(_working.Theme);
            var themeFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 4, 0, 4),
                Padding = new Padding(0)
            };
            foreach (var item in new[]
            {
                new KeyValuePair<string, string>(ThemeManager.ModeSystem, "System"),
                new KeyValuePair<string, string>(ThemeManager.ModeLight, "Light"),
                new KeyValuePair<string, string>(ThemeManager.ModeDark, "Dark")
            })
            {
                string modeKey = item.Key;
                var btn = MakeCompactButton(item.Value);
                btn.MinimumSize = new Size(80, 28);
                btn.Margin = new Padding(0, 0, 8, 0);
                btn.Click += (s, e) => SelectThemeMode(modeKey);
                _themeModeBtns[modeKey] = btn;
                themeFlow.Controls.Add(btn);
            }

            var afterLbl = CreateFieldLabel("After taking a snip:");
            _afterSnipCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 4, 0, 4)
            };
            _afterSnipCombo.Items.AddRange(new object[]
            {
                "Minimize to taskbar",
                "Pop up in front",
                "Do not display (stay in tray)"
            });
            _afterSnipCombo.SelectedIndex = ActionToIndex(_working.AfterSnipAction);

            var folderLbl = CreateFieldLabel("Save folder:");
            var folderPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 4, 0, 2)
            };
            folderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            folderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _saveFolderBox = new TextBox
            {
                Text = AppConfig.ResolveSaveDir(_working.SaveFolder),
                Dock = DockStyle.Fill,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 3, 6, 3)
            };
            var browseBtn = MakeCompactButton("Browse…");
            var openFolderBtn = MakeCompactButton("Open");
            var defaultFolderBtn = MakeCompactButton("Default");
            browseBtn.Margin = new Padding(0, 2, 4, 2);
            openFolderBtn.Margin = new Padding(0, 2, 4, 2);
            defaultFolderBtn.Margin = new Padding(0, 2, 0, 2);
            _secondaryBtns.Add(browseBtn);
            _secondaryBtns.Add(openFolderBtn);
            _secondaryBtns.Add(defaultFolderBtn);

            browseBtn.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "Choose where SnipDog saves screenshots (.png) and video clips (.mp4)";
                    string cur = AppConfig.ResolveSaveDir(_saveFolderBox.Text);
                    if (System.IO.Directory.Exists(cur)) dlg.SelectedPath = cur;
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _saveFolderBox.Text = dlg.SelectedPath;
                    }
                }
            };
            openFolderBtn.Click += (s, e) =>
            {
                try
                {
                    string target = AppConfig.EnsureSaveDir(_saveFolderBox.Text);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = target,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    _errorLabel.Text = "Could not open folder: " + ex.Message;
                }
            };
            defaultFolderBtn.Click += (s, e) =>
            {
                _saveFolderBox.Text = AppConfig.GetSaveDir();
            };

            folderPanel.Controls.Add(_saveFolderBox, 0, 0);
            folderPanel.Controls.Add(browseBtn, 1, 0);
            folderPanel.Controls.Add(openFolderBtn, 2, 0);
            folderPanel.Controls.Add(defaultFolderBtn, 3, 0);

            var fmtLbl = CreateFieldLabel("Filename format:");
            var fmtWrap = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0, 4, 0, 2)
            };
            fmtWrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            fmtWrap.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            fmtWrap.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fmtWrap.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _filenameFormatBox = new TextBox
            {
                Text = AppConfig.ResolveFilenameFormat(_working.FilenameFormat),
                Dock = DockStyle.Fill,
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 3, 6, 2)
            };
            var defaultFmtBtn = MakeCompactButton("Default");
            defaultFmtBtn.Margin = new Padding(0, 2, 0, 2);
            _secondaryBtns.Add(defaultFmtBtn);
            defaultFmtBtn.Click += (s, e) => { _filenameFormatBox.Text = AppConfig.DefaultFilenameFormat; };

            _filenamePreviewLbl = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Regular),
                Margin = new Padding(0, 1, 0, 2)
            };
            _fieldLabels.Add(_filenamePreviewLbl);
            _filenameFormatBox.TextChanged += (s, e) => UpdateFilenamePreview();
            UpdateFilenamePreview();

            fmtWrap.Controls.Add(_filenameFormatBox, 0, 0);
            fmtWrap.Controls.Add(defaultFmtBtn, 1, 0);
            fmtWrap.Controls.Add(_filenamePreviewLbl, 0, 1);
            fmtWrap.SetColumnSpan(_filenamePreviewLbl, 2);

            genGrid.Controls.Add(themeLbl, 0, 0);
            genGrid.Controls.Add(themeFlow, 1, 0);
            genGrid.Controls.Add(afterLbl, 0, 1);
            genGrid.Controls.Add(_afterSnipCombo, 1, 1);
            genGrid.Controls.Add(folderLbl, 0, 2);
            genGrid.Controls.Add(folderPanel, 1, 2);
            genGrid.Controls.Add(fmtLbl, 0, 3);
            genGrid.Controls.Add(fmtWrap, 1, 3);
            generalGroup.Controls.Add(genGrid);
            _bodyPanel.Controls.Add(generalGroup, 0, 0);

            // 2. Global hotkeys
            _bodyPanel.Controls.Add(BuildShortcutGroup("Global hotkeys", AppConfig.GlobalShortcutKeys), 0, 1);

            // 3. Editor shortcuts
            _bodyPanel.Controls.Add(BuildShortcutGroup("Editor shortcuts", AppConfig.EditorShortcutKeys), 0, 2);

            // 4. Updates
            GroupBox updateGroup;
            if (AppConfig.IsStoreBuild)
            {
                updateGroup = CreateGroup("Updates");
                _updateStatusLabel = new Label
                {
                    Text = "Updates are managed by Microsoft Store.\nCurrent version: v" + AppConfig.Version,
                    AutoSize = true,
                    Dock = DockStyle.Top,
                    Margin = new Padding(0, 4, 0, 4)
                };
                updateGroup.Controls.Add(_updateStatusLabel);
            }
            else
            {
                updateGroup = CreateGroup("Updates");
                var updGrid = new TableLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 3,
                    RowCount = 3,
                    Margin = new Padding(0)
                };
                updGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                updGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                updGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                updGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                var repoLbl = CreateFieldLabel("GitHub repository:");
                _repoBox = new TextBox
                {
                    Text = _working.UpdateRepo,
                    Dock = DockStyle.Fill,
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    BorderStyle = BorderStyle.FixedSingle,
                    Margin = new Padding(0, 4, 8, 4)
                };
                var checkNowBtn = MakeCompactButton("Check Now");
                _secondaryBtns.Add(checkNowBtn);
                checkNowBtn.Click += async (s, e) =>
                {
                    _updateStatusLabel.Text = "Checking GitHub…";
                    if (CheckUpdatesRequested != null)
                    {
                        string msg = await CheckUpdatesRequested(_repoBox.Text.Trim());
                        _updateStatusLabel.Text = msg;
                    }
                };
                _autoUpdateCheck = new CheckBox
                {
                    Text = "Check for updates automatically (startup + daily)",
                    Checked = _working.AutoCheckUpdates,
                    AutoSize = true,
                    Margin = new Padding(0, 8, 0, 4)
                };
                _updateStatusLabel = new Label
                {
                    Text = "Current version: v" + AppConfig.Version,
                    AutoSize = true,
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0, 4, 0, 0)
                };

                updGrid.Controls.Add(repoLbl, 0, 0);
                updGrid.Controls.Add(_repoBox, 1, 0);
                updGrid.Controls.Add(checkNowBtn, 2, 0);
                updGrid.Controls.Add(_autoUpdateCheck, 0, 1);
                updGrid.SetColumnSpan(_autoUpdateCheck, 3);
                updGrid.Controls.Add(_updateStatusLabel, 0, 2);
                updGrid.SetColumnSpan(_updateStatusLabel, 3);
                updateGroup.Controls.Add(updGrid);
            }
            _bodyPanel.Controls.Add(updateGroup, 0, 3);

            _errorLabel = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 6, 0, 4),
                Text = ""
            };
            root.Controls.Add(_errorLabel, 0, 2);

            var footer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 8, 0, 0),
                Margin = new Padding(0)
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _supportLink = new LinkLabel
            {
                Text = "Support SnipDog",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(0)
            };
            _supportLink.LinkClicked += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = AppConfig.SupportUrl,
                        UseShellExecute = true
                    });
                }
                catch { }
            };

            var footerLinks = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 2),
                Padding = new Padding(0)
            };
            _shareLink = new LinkLabel
            {
                Text = "Share SnipDog",
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(0, 0, 14, 0)
            };
            _shareLink.LinkClicked += (s, e) =>
            {
                bool ok = ColorPickerHelper.CopyText(AppConfig.ShareUrl);
                _errorLabel.ForeColor = ok ? _theme.TextSecondary : _theme.ErrorFg;
                _errorLabel.Text = ok
                    ? (AppConfig.IsStoreBuild ? "Store link copied" : "Download link copied")
                    : "Clipboard busy — try again";
            };
            footerLinks.Controls.Add(_shareLink);
            footerLinks.Controls.Add(_supportLink);

            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _saveBtn = MakeButton("Save", true);
            _saveBtn.Click += OnSaveClick;
            var cancelBtn = MakeButton("Cancel", false);
            _secondaryBtns.Add(cancelBtn);
            cancelBtn.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var resetBtn = MakeButton("Reset Defaults", false);
            _secondaryBtns.Add(resetBtn);
            resetBtn.Click += OnResetDefaults;

            btnRow.Controls.Add(_saveBtn);
            btnRow.Controls.Add(cancelBtn);
            btnRow.Controls.Add(resetBtn);
            footer.Controls.Add(footerLinks, 0, 0);
            footer.Controls.Add(btnRow, 1, 0);
            root.Controls.Add(footer, 0, 3);

            ApplyTheme(_theme);
        }

        public void ApplyTheme(ThemePalette t)
        {
            _theme = t ?? ThemeManager.Resolve(ThemeManager.ModeSystem);
            BackColor = _theme.WindowBg;
            ForeColor = _theme.TextPrimary;
            _scrollPanel.BackColor = _theme.WindowBg;
            _bodyPanel.BackColor = _theme.WindowBg;
            _hintLabel.ForeColor = _theme.TextSecondary;
            _updateStatusLabel.ForeColor = _theme.TextSecondary;
            _errorLabel.ForeColor = _theme.ErrorFg;
            if (_autoUpdateCheck != null)
            {
                _autoUpdateCheck.ForeColor = _theme.TextPrimary;
            }

            foreach (var g in _groups)
            {
                g.BackColor = _theme.GroupBg;
                g.ForeColor = _theme.GroupTitleFg;
            }
            foreach (var l in _fieldLabels)
            {
                l.ForeColor = _theme.TextPrimary;
            }
            foreach (var tb in _shortcutBoxes.Values)
            {
                tb.BackColor = _theme.InputBg;
                tb.ForeColor = _theme.InputFg;
            }
            if (_saveFolderBox != null)
            {
                _saveFolderBox.BackColor = _theme.InputBg;
                _saveFolderBox.ForeColor = _theme.InputFg;
            }
            if (_filenameFormatBox != null)
            {
                _filenameFormatBox.BackColor = _theme.InputBg;
                _filenameFormatBox.ForeColor = _theme.InputFg;
            }
            if (_filenamePreviewLbl != null)
            {
                _filenamePreviewLbl.ForeColor = _theme.TextSecondary;
            }
            if (_repoBox != null)
            {
                _repoBox.BackColor = _theme.InputBg;
                _repoBox.ForeColor = _theme.InputFg;
            }
            RefreshThemeModeButtons();
            _afterSnipCombo.BackColor = _theme.InputBg;
            _afterSnipCombo.ForeColor = _theme.InputFg;

            foreach (var b in _secondaryBtns)
            {
                b.BackColor = _theme.ButtonBg;
                b.ForeColor = _theme.ButtonFg;
                b.FlatAppearance.BorderColor = _theme.ButtonBorder;
                b.FlatAppearance.MouseOverBackColor = _theme.ButtonHoverBg;
                b.FlatAppearance.MouseDownBackColor = _theme.ButtonDownBg;
            }
            if (_supportLink != null)
            {
                _supportLink.LinkColor = _theme.GroupTitleFg;
                _supportLink.ActiveLinkColor = _theme.TextPrimary;
                _supportLink.VisitedLinkColor = _theme.GroupTitleFg;
            }
            if (_shareLink != null)
            {
                _shareLink.LinkColor = _theme.GroupTitleFg;
                _shareLink.ActiveLinkColor = _theme.TextPrimary;
                _shareLink.VisitedLinkColor = _theme.GroupTitleFg;
            }
            if (_saveBtn != null)
            {
                _saveBtn.BackColor = _theme.PrimaryBg;
                _saveBtn.ForeColor = _theme.PrimaryFg;
                _saveBtn.FlatAppearance.BorderColor = _theme.PrimaryBg;
            }

            if (IsHandleCreated)
            {
                Win32.EnableDarkTitleBar(Handle, _theme.IsDark);
            }
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win32.EnableDarkTitleBar(Handle, _theme.IsDark);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var tb = ActiveControl as TextBox;
            if (tb != null && tb.ReadOnly && _shortcutBoxes.ContainsValue(tb))
            {
                Keys keyCode = keyData & Keys.KeyCode;
                if (keyCode == Keys.Tab)
                    return base.ProcessCmdKey(ref msg, keyData);

                if (keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu ||
                    keyCode == Keys.LWin || keyCode == Keys.RWin || keyCode == Keys.None)
                {
                    return true;
                }

                var parts = new List<string>();
                if ((keyData & Keys.Control) != 0) parts.Add("Ctrl");
                if ((keyData & Keys.Alt) != 0) parts.Add("Alt");
                if ((keyData & Keys.Shift) != 0) parts.Add("Shift");
                parts.Add(FormatKeyName(keyCode));
                tb.Text = string.Join("+", parts);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private GroupBox CreateGroup(string title)
        {
            var g = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 8, 12, 12),
                Margin = new Padding(0, 6, 0, 6)
            };
            _groups.Add(g);
            return g;
        }

        private Label CreateFieldLabel(string text)
        {
            var l = new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 10, 6)
            };
            _fieldLabels.Add(l);
            return l;
        }

        private GroupBox BuildShortcutGroup(string title, string[] keys)
        {
            var box = CreateGroup(title);
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3,
                RowCount = keys.Length,
                Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            for (int i = 0; i < keys.Length; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                string key = keys[i];
                string labelText = AppConfig.ShortcutLabels.ContainsKey(key) ? AppConfig.ShortcutLabels[key] : key;
                var lbl = CreateFieldLabel(labelText);

                string curVal = _working.Shortcuts.ContainsKey(key) ? _working.Shortcuts[key] : "";
                var tb = new TextBox
                {
                    Text = curVal,
                    ReadOnly = true,
                    Dock = DockStyle.Fill,
                    Anchor = AnchorStyles.Left | AnchorStyles.Right,
                    BorderStyle = BorderStyle.FixedSingle,
                    TextAlign = HorizontalAlignment.Center,
                    Margin = new Padding(0, 4, 8, 4)
                };
                tb.KeyDown += (s, e) => CaptureShortcutKey(tb, e);
                _shortcutBoxes[key] = tb;

                var clr = MakeCompactButton("Clear");
                _secondaryBtns.Add(clr);
                clr.Click += (s, e) => { tb.Text = ""; };

                grid.Controls.Add(lbl, 0, i);
                grid.Controls.Add(tb, 1, i);
                grid.Controls.Add(clr, 2, i);
            }
            box.Controls.Add(grid);
            return box;
        }

        private static void CaptureShortcutKey(TextBox tb, KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu ||
                e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin)
                return;

            var parts = new List<string>();
            if (e.Control) parts.Add("Ctrl");
            if (e.Alt) parts.Add("Alt");
            if (e.Shift) parts.Add("Shift");
            parts.Add(FormatKeyName(e.KeyCode));
            tb.Text = string.Join("+", parts);
        }

        private static string FormatKeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (k - Keys.D0))).ToString();
            if (k == Keys.Snapshot) return "PrintScreen";
            return k.ToString();
        }

        private void OnResetDefaults(object sender, EventArgs e)
        {
            foreach (var kv in AppConfig.DefaultShortcuts)
            {
                TextBox tb;
                if (_shortcutBoxes.TryGetValue(kv.Key, out tb))
                {
                    tb.Text = kv.Value;
                }
            }
            if (_repoBox != null) _repoBox.Text = AppConfig.DefaultUpdateRepo;
            if (_autoUpdateCheck != null) _autoUpdateCheck.Checked = true;
            if (_saveFolderBox != null) _saveFolderBox.Text = AppConfig.GetSaveDir();
            if (_filenameFormatBox != null) _filenameFormatBox.Text = AppConfig.DefaultFilenameFormat;
            SelectThemeMode(ThemeManager.ModeSystem);
            _afterSnipCombo.SelectedIndex = 0;
            _errorLabel.Text = "";
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            var seenGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in AppConfig.GlobalShortcutKeys)
            {
                string seq = _shortcutBoxes[key].Text.Trim();
                if (seq.Length > 0)
                {
                    var spec = AppConfig.ParseHotkey(seq);
                    if (!spec.IsValid)
                    {
                        _errorLabel.Text = string.Format("Invalid global hotkey for '{0}': '{1}'. Include Ctrl/Alt/Shift + key.", AppConfig.ShortcutLabels[key], seq);
                        return;
                    }
                    string dup;
                    if (seenGlobal.TryGetValue(seq, out dup))
                    {
                        _errorLabel.Text = string.Format("Duplicate global hotkey '{0}' on {1} and {2}.", seq, dup, AppConfig.ShortcutLabels[key]);
                        return;
                    }
                    seenGlobal[seq] = AppConfig.ShortcutLabels[key];
                }
            }

            string rawFolder = _saveFolderBox != null ? _saveFolderBox.Text.Trim() : "";
            string defaultDir = AppConfig.GetSaveDir();
            string saveFolderToStore = "";
            if (rawFolder.Length > 0 && !string.Equals(rawFolder, defaultDir, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string full = System.IO.Path.GetFullPath(rawFolder);
                    if (!string.Equals(full, defaultDir, StringComparison.OrdinalIgnoreCase))
                        saveFolderToStore = full;
                }
                catch
                {
                    _errorLabel.Text = "Save folder path is invalid. Pick an existing folder or click Default.";
                    return;
                }
            }

            string rawFmt = _filenameFormatBox != null ? _filenameFormatBox.Text.Trim() : "";
            string fmtToStore = (rawFmt.Length == 0 || string.Equals(rawFmt, AppConfig.DefaultFilenameFormat, StringComparison.Ordinal))
                ? ""
                : rawFmt;

            var updated = new AppSettings
            {
                UpdateRepo = (_repoBox != null && !string.IsNullOrWhiteSpace(_repoBox.Text)) ? _repoBox.Text.Trim() : (_repoBox != null ? AppConfig.DefaultUpdateRepo : _working.UpdateRepo),
                AutoCheckUpdates = _autoUpdateCheck != null ? _autoUpdateCheck.Checked : _working.AutoCheckUpdates,
                Theme = _selectedThemeMode,
                AfterSnipAction = IndexToAction(_afterSnipCombo.SelectedIndex),
                SaveFolder = saveFolderToStore,
                FilenameFormat = fmtToStore,
                LastUpdateCheckUtc = _working.LastUpdateCheckUtc
            };
            foreach (var kv in _shortcutBoxes)
            {
                updated.Shortcuts[kv.Key] = kv.Value.Text.Trim();
            }

            ResultSettings = updated;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void UpdateFilenamePreview()
        {
            if (_filenamePreviewLbl == null || _filenameFormatBox == null) return;
            string stem = AppConfig.FormatFilenameStem(_filenameFormatBox.Text);
            _filenamePreviewLbl.Text = "Preview: " + stem + ".png";
        }

        private void SelectThemeMode(string mode)
        {
            _selectedThemeMode = ThemeManager.NormalizeMode(mode);
            ApplyTheme(ThemeManager.Resolve(_selectedThemeMode));
        }

        private void RefreshThemeModeButtons()
        {
            foreach (var kv in _themeModeBtns)
            {
                bool active = string.Equals(kv.Key, _selectedThemeMode, StringComparison.OrdinalIgnoreCase);
                kv.Value.BackColor = active ? _theme.SelectedBg : _theme.ButtonBg;
                kv.Value.ForeColor = active ? _theme.SelectedFg : _theme.ButtonFg;
                kv.Value.FlatAppearance.BorderSize = active ? 2 : 1;
                kv.Value.FlatAppearance.BorderColor = active ? _theme.SelectedBorder : _theme.ButtonBorder;
                kv.Value.FlatAppearance.MouseOverBackColor = active ? _theme.SelectedBg : _theme.ButtonHoverBg;
                kv.Value.FlatAppearance.MouseDownBackColor = _theme.ButtonDownBg;
            }
        }

        private static int ActionToIndex(string action)
        {
            if (string.Equals(action, "open", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(action, "tray", StringComparison.OrdinalIgnoreCase)) return 2;
            return 0;
        }

        private static string IndexToAction(int idx)
        {
            if (idx == 1) return "open";
            if (idx == 2) return "tray";
            return "minimized";
        }

        private static Button MakeCompactButton(string text)
        {
            return new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 2, 8, 2),
                MinimumSize = new Size(58, 28),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 3, 0, 3),
                FlatAppearance = { BorderSize = 1 }
            };
        }

        private static Button MakeButton(string text, bool isPrimary)
        {
            return new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = new Font("Segoe UI", 9f, isPrimary ? FontStyle.Bold : FontStyle.Regular),
                Padding = new Padding(12, 4, 12, 4),
                MinimumSize = new Size(92, 32),
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 0, 0, 0),
                FlatAppearance = { BorderSize = 1 }
            };
        }
    }
}
