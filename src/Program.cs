using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SnipDog
{
    public static class IconFactory
    {
        public static Bitmap BuildPoodleBitmap(int size = 64, bool showUpdateBadge = false)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 64f, size / 64f);

                // Option C: Crisp white rounded square badge
                using (var path = GeometryHelper.RoundedRectPath(new RectangleF(2, 2, 60, 60), 14))
                using (var bg = new SolidBrush(ColorTranslator.FromHtml("#FFFFFF")))
                using (var border = new Pen(ColorTranslator.FromHtml("#CBD5E1"), 2.0f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                // Red collar bar + gold tag dot
                using (var collar = GeometryHelper.RoundedRectPath(new RectangleF(16, 47.5f, 32, 7.0f), 3.5f))
                using (var cBrush = new SolidBrush(ColorTranslator.FromHtml("#E53935")))
                {
                    g.FillPath(cBrush, collar);
                }
                FillPuff(g, 32f, 51f, 2.6f, "#FDE047");

                // Bold black Oreo poodle ears + head
                FillOval(g, 15.8f, 31.5f, 7.2f, 12.5f, "#111827");
                FillOval(g, 48.2f, 31.5f, 7.2f, 12.5f, "#111827");
                FillPuff(g, 32f, 26.5f, 15.2f, "#111827");
                FillPuff(g, 25f, 15.5f, 6.0f, "#111827");
                FillPuff(g, 32f, 13.5f, 6.6f, "#111827");
                FillPuff(g, 39f, 15.5f, 6.0f, "#111827");

                // Crisp white muzzle & expressive eyes
                FillOval(g, 32f, 36.8f, 9.2f, 7.2f, "#FFFFFF");
                FillPuff(g, 25.8f, 25.8f, 3.2f, "#FFFFFF");
                FillPuff(g, 38.2f, 25.8f, 3.2f, "#FFFFFF");
                FillPuff(g, 25.8f, 25.8f, 1.8f, "#111827");
                FillPuff(g, 38.2f, 25.8f, 1.8f, "#111827");
                FillOval(g, 32f, 33.8f, 3.6f, 2.6f, "#111827");
                FillPuff(g, 31f, 33f, 0.9f, "#FFFFFF");

                // Optional bright red update notification dot in top-right corner
                if (showUpdateBadge)
                {
                    FillPuff(g, 50f, 14f, 11.5f, "#FFFFFF");
                    FillPuff(g, 50f, 14f, 8.8f, "#EF4444");
                }
            }
            return bmp;
        }

        private static void FillOval(Graphics g, float cx, float cy, float rx, float ry, string hex)
        {
            using (var b = new SolidBrush(ColorTranslator.FromHtml(hex)))
            {
                g.FillEllipse(b, cx - rx, cy - ry, rx * 2f, ry * 2f);
            }
        }

        public static Icon BuildTrayIcon(int size = 32, bool showUpdateBadge = false)
        {
            using (var bmp = BuildPoodleBitmap(size, showUpdateBadge))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    Win32.DestroyIcon(hIcon);
                }
            }
        }

        private static void FillPuff(Graphics g, float cx, float cy, float r, string hex)
        {
            using (var b = new SolidBrush(ColorTranslator.FromHtml(hex)))
            {
                g.FillEllipse(b, cx - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    internal sealed class SnipDogTrayContext : ApplicationContext
    {
        private readonly SingleInstanceGuard _guard;
        private readonly SettingsStore _store;
        private AppSettings _settings;
        private readonly HotkeyWindow _hotkeys;
        private readonly CaptureOverlay _overlay;
        private readonly ScrollCaptureController _scrollCtrl;
        private readonly VideoRecorderController _videoCtrl;
        private readonly ColorPickerOverlay _colorPicker;
        private bool _pendingVideoRegion;
        private bool _pickerAppliesAnnotation;
        private bool _editorWasVisible;
        private FormWindowState _editorPrevState = FormWindowState.Normal;
        private VideoPreviewForm _videoPreview;
        private readonly EditorForm _editor;
        private readonly NotifyIcon _tray;
        private readonly Icon _trayIcon;
        private Icon _trayBadgeIcon;
        private readonly ToolStripMenuItem _installUpdateMenuItem;
        private readonly ToolStripMenuItem _menuNewSnip;
        private readonly ToolStripMenuItem _menuScroll;
        private readonly ToolStripMenuItem _menuRecord;
        private readonly ToolStripMenuItem _menuThemeSystem;
        private readonly ToolStripMenuItem _menuThemeLight;
        private readonly ToolStripMenuItem _menuThemeDark;
        private readonly Timer _periodicUpdateTimer;
        private readonly Timer _trayClickTimer;
        private UpdateInfo _availableUpdate;

        public SnipDogTrayContext(SingleInstanceGuard guard, bool showUpdatedToast, bool skipAutoUpdate = false)
        {
            _guard = guard;
            _store = new SettingsStore();
            _settings = _store.Load();

            _trayIcon = IconFactory.BuildTrayIcon(32);
            _editor = new EditorForm(_settings) { Icon = _trayIcon };
            _overlay = new CaptureOverlay();
            _scrollCtrl = new ScrollCaptureController();
            _videoCtrl = new VideoRecorderController();
            _colorPicker = new ColorPickerOverlay();
            _hotkeys = new HotkeyWindow(guard.WakeMessageId);

            _editor.NewSnipRequested += () => BeginRegionCapture(true);
            _editor.ScrollSnipRequested += () => BeginScrollCapture(true);
            _editor.RecordVideoRequested += () => BeginVideoCapture(true);
            _editor.ColorPickerRequested += () => BeginColorPicker(true);
            _editor.SettingsChanged += OnSettingsChanged;
            if (!AppConfig.IsStoreBuild)
            {
                _editor.CheckUpdateRequested += repo => GitHubUpdater.CheckForUpdateAsync(repo, AppConfig.Version);
                _editor.ApplyUpdateRequested += OnApplyUpdate;
            }

            _overlay.Captured += bmp => OnSnipCompleted(bmp);
            _overlay.ScrollRegionSelected += (rect, bmp, pt) =>
            {
                if (_pendingVideoRegion)
                {
                    _pendingVideoRegion = false;
                    if (bmp != null) bmp.Dispose();
                    bool usedFallback;
                    string warning;
                    string dir = AppConfig.EnsureSaveDirWithFallback(_settings.SaveFolder, out usedFallback, out warning);
                    if (usedFallback)
                    {
                        _tray.ShowBalloonTip(3500, "SnipDog", warning, ToolTipIcon.Warning);
                    }
                    _videoCtrl.Prepare(rect, dir, _settings.FilenameFormat);
                }
                else
                {
                    _scrollCtrl.Start(rect, bmp);
                }
            };
            _overlay.Cancelled += () =>
            {
                _pendingVideoRegion = false;
                RestoreEditorIfNeeded();
            };

            _scrollCtrl.Completed += bmp => OnSnipCompleted(bmp);
            _scrollCtrl.Cancelled += msg =>
            {
                RestoreEditorIfNeeded();
                if (_editor.Visible) _editor.ShowToast(msg);
            };

            _videoCtrl.RecordingCompleted += (path, frames, durMs, clipboardOk) =>
            {
                OpenVideoPreview(path, frames, durMs, clipboardOk);
            };
            _videoCtrl.RecordingCancelled += msg =>
            {
                RestoreEditorIfNeeded();
                if (_editor.Visible) _editor.ShowToast(msg, 2600);
            };
            _videoCtrl.RecordingFailed += msg =>
            {
                _tray.ShowBalloonTip(4000, "SnipDog Video Error", msg, ToolTipIcon.Error);
                RestoreEditorIfNeeded(true);
                _editor.ShowToast(msg, 5000);
            };

            _colorPicker.ColorPicked += (c, formatted, copiedRgb) =>
            {
                bool applied = _pickerAppliesAnnotation;
                _pickerAppliesAnnotation = false;
                if (applied)
                {
                    RestoreEditorIfNeeded(true);
                    // Apply annotation color FIRST (UndoStack.Changed copies image), THEN copy text
                    _editor.ApplyPickedColor(c);
                }
                else
                {
                    RestoreEditorIfNeeded();
                }

                bool copied = ColorPickerHelper.CopyText(formatted);
                string formatName = copiedRgb ? "RGB" : "HEX";
                string msg;
                if (applied && copied)
                    msg = "Applied " + formatName + " " + formatted + " and copied";
                else if (applied)
                    msg = "Applied " + formatted + " (clipboard busy)";
                else if (copied)
                    msg = "Copied " + formatName + ": " + formatted;
                else
                    msg = "Picked " + formatted + " (clipboard busy)";

                if (_editor.Visible) _editor.ShowToast(msg, 3400);
                else _tray.ShowBalloonTip(2200, "SnipDog Color Picker", msg, copied ? ToolTipIcon.None : ToolTipIcon.Warning);
            };
            _colorPicker.Cancelled += () =>
            {
                _pickerAppliesAnnotation = false;
                RestoreEditorIfNeeded();
            };

            _hotkeys.CaptureTriggered += () => BeginRegionCapture(false);
            _hotkeys.ScrollTriggered += () => BeginScrollCapture(false);
            _hotkeys.RecordTriggered += () => BeginVideoCapture(false);
            _hotkeys.ColorPickerTriggered += () => BeginColorPicker(false);
            _hotkeys.WakeRequested += ShowEditor;

            var menu = new ContextMenuStrip();
            _installUpdateMenuItem = new ToolStripMenuItem("Install Update", null, (s, e) =>
            {
                if (_availableUpdate != null) OnApplyUpdate(_availableUpdate);
            }) { Visible = false, Font = new Font("Segoe UI Semibold", 9f), ForeColor = ColorTranslator.FromHtml("#C93B32") };
            _menuNewSnip = new ToolStripMenuItem("", null, (s, e) => BeginRegionCapture(false));
            _menuScroll = new ToolStripMenuItem("", null, (s, e) => BeginScrollCapture(false));
            _menuRecord = new ToolStripMenuItem("", null, (s, e) => BeginVideoCapture(false));
            var themeMenu = new ToolStripMenuItem("Appearance");
            _menuThemeSystem = new ToolStripMenuItem("System", null, (s, e) => SetThemeFromTray(ThemeManager.ModeSystem));
            _menuThemeLight = new ToolStripMenuItem("Light", null, (s, e) => SetThemeFromTray(ThemeManager.ModeLight));
            _menuThemeDark = new ToolStripMenuItem("Dark", null, (s, e) => SetThemeFromTray(ThemeManager.ModeDark));
            themeMenu.DropDownItems.AddRange(new ToolStripItem[] { _menuThemeSystem, _menuThemeLight, _menuThemeDark });

            menu.Items.Add(_installUpdateMenuItem);
            menu.Items.Add(_menuNewSnip);
            menu.Items.Add(_menuScroll);
            menu.Items.Add(_menuRecord);
            menu.Items.Add("Open Editor", null, (s, e) => ShowEditor());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(themeMenu);
            if (!AppConfig.IsStoreBuild)
            {
                menu.Items.Add("Check for Updates", null, async (s, e) => await ManualUpdateCheckAsync());
            }
            menu.Items.Add("Exit SnipDog", null, (s, e) => ExitApp());

            _tray = new NotifyIcon
            {
                Icon = _trayIcon,
                Text = "SnipDog v" + AppConfig.Version,
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayClickTimer = new Timer { Interval = Math.Max(150, SystemInformation.DoubleClickTime) };
            _trayClickTimer.Tick += (s, e) =>
            {
                _trayClickTimer.Stop();
                BeginRegionCapture(false);
            };
            _tray.DoubleClick += (s, e) =>
            {
                _trayClickTimer.Stop();
                ShowEditor();
            };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    _trayClickTimer.Stop();
                    _trayClickTimer.Start();
                }
            };

            RefreshTrayMenuLabels();
            RefreshTrayThemeChecks();
            RegisterHotkeys(true);
            SystemEvents.UserPreferenceChanged += OnSystemUserPreferenceChanged;

            if (showUpdatedToast)
            {
                ShowEditor();
                _editor.ShowToast("Updated to SnipDog v" + AppConfig.Version, 4000);
            }

            _periodicUpdateTimer = new Timer { Interval = 24 * 60 * 60 * 1000 }; // 1 day
            _periodicUpdateTimer.Tick += async (s, e) => await SilentPeriodicUpdateCheckAsync();
            if (!AppConfig.IsStoreBuild && _settings.AutoCheckUpdates && !skipAutoUpdate)
            {
                var _ = SilentStartupUpdateCheckAsync();
                _periodicUpdateTimer.Start();
            }

            // Trim initial working set so idle RAM is minimal
            Win32.TrimMemory();
        }

        private string GetShortcut(string key)
        {
            string val;
            return _settings.Shortcuts.TryGetValue(key, out val) ? val : "";
        }

        private void RefreshTrayMenuLabels()
        {
            _menuNewSnip.Text = FormatTrayLabel("New Snip", GetShortcut("global_capture"));
            _menuScroll.Text = FormatTrayLabel("Scroll Capture", GetShortcut("global_scroll_capture"));
            _menuRecord.Text = FormatTrayLabel("Record Video", GetShortcut("global_record_video"));
        }

        private static string FormatTrayLabel(string title, string shortcut)
        {
            return string.IsNullOrWhiteSpace(shortcut) ? title : (title + " (" + shortcut.Trim() + ")");
        }

        private void RegisterHotkeys(bool notifyOnFailure)
        {
            List<string> failed;
            _hotkeys.RegisterAll(
                GetShortcut("global_capture"),
                GetShortcut("global_scroll_capture"),
                GetShortcut("global_record_video"),
                GetShortcut("global_color_picker"),
                out failed);

            if (notifyOnFailure && failed.Count > 0)
            {
                string msg = "Hotkey unavailable (already in use?): " + string.Join(", ", failed);
                if (_editor.Visible) _editor.ShowToast(msg, 5500);
                _tray.ShowBalloonTip(4000, "SnipDog Hotkey Warning", msg, ToolTipIcon.Warning);
            }
        }

        private void OnSettingsChanged(AppSettings updated)
        {
            _settings = _store.Save(updated);
            _editor.UpdateSettings(_settings);
            RefreshTrayMenuLabels();
            RefreshTrayThemeChecks();
            RegisterHotkeys(true);
            if (!AppConfig.IsStoreBuild)
            {
                if (_settings.AutoCheckUpdates)
                {
                    if (!_periodicUpdateTimer.Enabled) _periodicUpdateTimer.Start();
                }
                else
                {
                    if (_periodicUpdateTimer.Enabled) _periodicUpdateTimer.Stop();
                }
            }
        }

        private void SetThemeFromTray(string mode)
        {
            var next = _settings.Clone();
            next.Theme = ThemeManager.NormalizeMode(mode);
            OnSettingsChanged(next);
        }

        private void RefreshTrayThemeChecks()
        {
            string mode = ThemeManager.NormalizeMode(_settings.Theme);
            if (_menuThemeSystem != null) _menuThemeSystem.Checked = mode == ThemeManager.ModeSystem;
            if (_menuThemeLight != null) _menuThemeLight.Checked = mode == ThemeManager.ModeLight;
            if (_menuThemeDark != null) _menuThemeDark.Checked = mode == ThemeManager.ModeDark;
        }

        private void OnSystemUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color)
                return;
            if (ThemeManager.NormalizeMode(_settings.Theme) != ThemeManager.ModeSystem)
                return;
            try
            {
                if (_editor.IsHandleCreated && _editor.InvokeRequired)
                    _editor.BeginInvoke((Action)(() => _editor.RefreshSystemTheme()));
                else
                    _editor.RefreshSystemTheme();
            }
            catch { }
        }

        private void CaptureEditorVisibility(bool fromEditor)
        {
            if (fromEditor)
            {
                _editorWasVisible = _editor.Visible && _editor.WindowState != FormWindowState.Minimized;
                _editorPrevState = _editor.WindowState == FormWindowState.Minimized ? FormWindowState.Normal : _editor.WindowState;
                if (_editor.Visible) _editor.Hide();
            }
            else
            {
                _editorWasVisible = false;
            }
        }

        private void RestoreEditorIfNeeded(bool forceShow = false)
        {
            if (!forceShow && !_editorWasVisible) return;
            _editorWasVisible = false;
            if (!_editor.Visible) _editor.Show();
            _editor.WindowState = _editorPrevState == FormWindowState.Minimized ? FormWindowState.Normal : _editorPrevState;
            _editor.BringToFront();
            _editor.Activate();
        }

        private void OpenVideoPreview(string path, int frames, long durMs, bool clipboardOk)
        {
            if (_videoPreview != null && !_videoPreview.IsDisposed)
            {
                try { _videoPreview.Close(); _videoPreview.Dispose(); } catch { }
            }
            string saveFolder = AppConfig.ResolveSaveDir(_settings.SaveFolder);
            _videoPreview = new VideoPreviewForm(path, frames, durMs, clipboardOk, saveFolder, _settings)
            {
                Icon = _trayIcon
            };
            _videoPreview.Show();
            _videoPreview.BringToFront();
            _videoPreview.Activate();

            string fileName = Path.GetFileName(path);
            _tray.ShowBalloonTip(2600, "SnipDog",
                clipboardOk ? (fileName + " copied — preview opened") : (fileName + " saved — preview opened"),
                ToolTipIcon.Info);
        }

        private void ShowEditor()
        {
            if (!_editor.Visible) _editor.Show();
            if (_editor.WindowState == FormWindowState.Minimized) _editor.WindowState = FormWindowState.Normal;
            _editor.BringToFront();
            _editor.Activate();
        }

        private void OnSnipCompleted(Bitmap bmp)
        {
            string mode = (_settings.AfterSnipAction ?? "minimized").Trim().ToLowerInvariant();
            _editor.ShowImage(bmp, true, mode);
            if (mode == "minimized")
            {
                _tray.ShowBalloonTip(1800, "SnipDog", "Copied to clipboard. Click SnipDog in the taskbar to edit.", ToolTipIcon.None);
            }
            else if (mode == "tray")
            {
                _tray.ShowBalloonTip(1800, "SnipDog", "Copied to clipboard. Double-click the tray icon to edit.", ToolTipIcon.None);
            }
        }

        private void BeginRegionCapture(bool fromEditor = false)
        {
            if (_overlay.Visible || _scrollCtrl.IsActive || _videoCtrl.IsActive || _colorPicker.Visible) return;
            _pendingVideoRegion = false;
            CaptureEditorVisibility(fromEditor);
            _overlay.StartCapture("Drag to select region  ·  Enter for full screen  ·  Esc to cancel", false);
        }

        private void BeginScrollCapture(bool fromEditor = false)
        {
            if (_overlay.Visible || _scrollCtrl.IsActive || _videoCtrl.IsActive || _colorPicker.Visible) return;
            _pendingVideoRegion = false;
            CaptureEditorVisibility(fromEditor);
            _overlay.StartCapture("Drag the scrollable area to capture  ·  Esc to cancel", true);
        }

        private void BeginVideoCapture(bool fromEditor = false)
        {
            if (_overlay.Visible || _scrollCtrl.IsActive || _videoCtrl.IsActive || _colorPicker.Visible) return;
            _pendingVideoRegion = true;
            CaptureEditorVisibility(fromEditor);
            _overlay.StartCapture("Drag the area to record (no audio)  ·  Esc to cancel", true);
        }

        private void BeginColorPicker(bool fromEditor = false)
        {
            if (_overlay.Visible || _scrollCtrl.IsActive || _videoCtrl.IsActive || _colorPicker.Visible) return;
            _pickerAppliesAnnotation = fromEditor;
            CaptureEditorVisibility(fromEditor);
            _colorPicker.StartPicker();
        }

        private void ApplyUpdateIndicator(UpdateInfo info)
        {
            if (info == null || !info.UpdateAvailable) return;
            _availableUpdate = info;
            if (_trayBadgeIcon == null) _trayBadgeIcon = IconFactory.BuildTrayIcon(32, true);
            _tray.Icon = _trayBadgeIcon;
            _tray.Text = "SnipDog v" + AppConfig.Version + " — Update " + info.TagName + " available";
            _installUpdateMenuItem.Text = "Install Update " + info.TagName;
            _installUpdateMenuItem.Visible = true;
            _editor.SetAvailableUpdate(info);
        }

        private async Task SilentStartupUpdateCheckAsync()
        {
            if (AppConfig.IsStoreBuild) return;
            await Task.Delay(2500);
            await SilentPeriodicUpdateCheckAsync();
        }

        private async Task SilentPeriodicUpdateCheckAsync()
        {
            if (AppConfig.IsStoreBuild || !_settings.AutoCheckUpdates) return;
            try
            {
                var info = await GitHubUpdater.CheckForUpdateAsync(_settings.UpdateRepo, AppConfig.Version);
                if (string.IsNullOrEmpty(info.ErrorMessage))
                {
                    _settings.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o");
                    _store.Save(_settings);
                }
                if (info.UpdateAvailable)
                {
                    if (_editor.IsHandleCreated && _editor.InvokeRequired)
                        _editor.BeginInvoke((Action)(() => ApplyUpdateIndicator(info)));
                    else
                        ApplyUpdateIndicator(info);
                    _tray.ShowBalloonTip(5000, "SnipDog Update Available",
                        "SnipDog " + info.TagName + " is ready to install from GitHub.", ToolTipIcon.Info);
                }
            }
            catch { }
            finally
            {
                if (!_editor.Visible) Win32.TrimMemory();
            }
        }

        private async Task ManualUpdateCheckAsync()
        {
            if (AppConfig.IsStoreBuild) return;
            var info = await GitHubUpdater.CheckForUpdateAsync(_settings.UpdateRepo, AppConfig.Version);
            ShowEditor();
            if (!string.IsNullOrEmpty(info.ErrorMessage))
            {
                _editor.ShowToast(info.ErrorMessage, 4000);
            }
            else if (info.UpdateAvailable)
            {
                ApplyUpdateIndicator(info);
            }
            else
            {
                _editor.ShowToast("SnipDog v" + AppConfig.Version + " is up to date");
            }
        }

        private async void OnApplyUpdate(UpdateInfo info)
        {
            if (AppConfig.IsStoreBuild) return;
            try
            {
                _editor.ShowToast("Downloading update " + info.TagName + "…", 20000);
                string exePath = Application.ExecutablePath;
                string scriptPath = await GitHubUpdater.DownloadAndStageUpdateAsync(info, exePath);
                GitHubUpdater.LaunchApplyScript(scriptPath);
                ExitApp();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Auto-update failed: " + ex.Message, "SnipDog Update", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExitApp()
        {
            SystemEvents.UserPreferenceChanged -= OnSystemUserPreferenceChanged;
            _tray.Visible = false;
            _trayClickTimer.Stop();
            _trayClickTimer.Dispose();
            _periodicUpdateTimer.Stop();
            _periodicUpdateTimer.Dispose();
            _hotkeys.Dispose();
            _scrollCtrl.Dispose();
            _videoCtrl.Dispose();
            _colorPicker.Dispose();
            if (_videoPreview != null && !_videoPreview.IsDisposed) { _videoPreview.Close(); _videoPreview.Dispose(); }
            _overlay.Dispose();
            _editor.SetForceClose();
            _editor.Close();
            _editor.Dispose();
            _trayIcon.Dispose();
            if (_trayBadgeIcon != null) _trayBadgeIcon.Dispose();
            _tray.Dispose();
            _guard.Release();
            Application.Exit();
        }
    }

    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var startupSw = Stopwatch.StartNew();
            Win32.EnablePerMonitorDpiAwareness();

            if (args != null && args.Length > 0)
            {
                if (args[0] == "--version")
                {
                    Console.WriteLine("SnipDog " + AppConfig.Version);
                    return 0;
                }
                if (args[0] == "--self-test" && args.Length >= 2)
                {
                    return RunSelfTest(args[1], startupSw);
                }
            }

            bool showUpdated = false;
            bool allowMulti = false;
            bool skipAutoUpdate = false;
            if (args != null)
            {
                foreach (var a in args)
                {
                    if (a == "--updated") showUpdated = true;
                    else if (a == "--allow-multi") allowMulti = true;
                    else if (a == "--no-auto-update") skipAutoUpdate = true;
                }
            }

            string mutexName = allowMulti
                ? "Local\\SnipDog_Test_" + Process.GetCurrentProcess().Id
                : SingleInstanceGuard.DefaultMutexName;

            using (var guard = new SingleInstanceGuard(mutexName))
            {
                if (!guard.Acquire())
                {
                    guard.NotifyExisting();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new SnipDogTrayContext(guard, showUpdated, skipAutoUpdate));
            }
            return 0;
        }

        private static int RunSelfTest(string outJsonPath, Stopwatch startupSw)
        {
            var report = new Dictionary<string, object>();
            try
            {
                string exePath = Application.ExecutablePath;
                long exeBytes = File.Exists(exePath) ? new FileInfo(exePath).Length : 0;

                // 1. Icon generation
                using (var icon = IconFactory.BuildTrayIcon(32))
                {
                    report["icon_ok"] = icon != null && icon.Width == 32;
                }

                // 2. Config & hotkey parsing
                var hk = AppConfig.ParseHotkey("Alt+Shift+S");
                report["hotkey_ok"] = hk.IsValid && hk.VirtualKey == (uint)'S';

                // 3. Canvas draw / blur / export
                using (var canvas = new SnipCanvas())
                using (var bmp = new Bitmap(240, 180, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.White);
                        g.FillRectangle(Brushes.Black, 20, 20, 80, 60);
                        g.FillRectangle(Brushes.White, 40, 30, 20, 20);
                    }
                    canvas.LoadImage(bmp, false);
                    canvas.Items.Add(new ArrowItem(new PointF(10, 10), new PointF(120, 90)));
                    canvas.Items.Add(new BlurItem(new RectangleF(20, 20, 80, 60), () => canvas.BaseImage, 10));
                    using (var exp = canvas.ExportImage())
                    {
                        report["canvas_ok"] = exp != null && exp.Width == 240 && exp.Height == 180;
                    }
                }

                // 4. OCR availability check
                string ocrLang;
                bool ocrAvail = SnipDogOcr.IsEngineAvailable(out ocrLang);
                report["ocr_available"] = ocrAvail;
                report["ocr_lang"] = ocrLang;

                // 5. Updater JSON parsing check
                string sampleJson = "{\"tag_name\":\"v9.9.9\",\"html_url\":\"https://example.com\",\"assets\":[{\"name\":\"SnipDog.exe\",\"browser_download_url\":\"https://example.com/SnipDog.exe\",\"size\":12345}]}";
                var upd = GitHubUpdater.ParseReleaseJson(sampleJson);
                report["updater_ok"] = upd.TagName == "v9.9.9" && upd.AssetName == "SnipDog.exe" && GitHubUpdater.CompareSemVer(AppConfig.Version, upd.TagName) < 0;

                // 6. Save folder + color picker + MP4 normalization check
                report["save_dir_ok"] = AppConfig.ResolveSaveDir("").EndsWith("SnipDog", StringComparison.OrdinalIgnoreCase);
                report["color_picker_ok"] = ColorPickerHelper.FormatHex(Color.FromArgb(0xE5, 0x39, 0x35)) == "#E53935";
                var even = Mp4VideoWriter.NormalizeEvenSize(new Size(301, 203));
                report["video_norm_ok"] = even.Width == 300 && even.Height == 202;

                startupSw.Stop();
                report["ok"] = true;
                report["version"] = AppConfig.Version;
                report["exe_bytes"] = exeBytes;
                report["exe_kb"] = Math.Round(exeBytes / 1024.0, 1);
                report["startup_ms"] = startupSw.ElapsedMilliseconds;
                report["working_set_mb"] = Math.Round(Win32.GetWorkingSetMb(), 2);

                string dir = Path.GetDirectoryName(outJsonPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var ser = new JavaScriptSerializer();
                File.WriteAllText(outJsonPath, ser.Serialize(report));
                return 0;
            }
            catch (Exception ex)
            {
                report["ok"] = false;
                report["error"] = ex.Message;
                try
                {
                    var ser = new JavaScriptSerializer();
                    File.WriteAllText(outJsonPath, ser.Serialize(report));
                }
                catch { }
                return 1;
            }
        }
    }
}
