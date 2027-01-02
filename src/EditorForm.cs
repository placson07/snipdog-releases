using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SnipDog
{
    public static class ClipboardHelper
    {
        /// <summary>
        /// Builds a universal DataObject containing BOTH standard Bitmap (Word, Teams, Paint, Slack)
        /// and lossless PNG stream (Chrome, Edge, Google Docs, Google Chat, AI chat windows).
        /// </summary>
        public static DataObject BuildImageDataObject(Bitmap img)
        {
            var data = new DataObject();
            data.SetImage(img);
            var pngStream = new MemoryStream();
            img.Save(pngStream, ImageFormat.Png);
            pngStream.Position = 0;
            data.SetData("PNG", false, pngStream);
            return data;
        }

        public static bool CopyImage(Bitmap img)
        {
            if (img == null) return false;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    var data = BuildImageDataObject(img);
                    Clipboard.SetDataObject(data, true);
                    return true;
                }
                catch
                {
                    if (attempt < 2) System.Threading.Thread.Sleep(25);
                }
            }
            return false;
        }
    }

    public sealed class EditorForm : Form
    {
        public readonly SnipCanvas Canvas;

        private readonly TableLayoutPanel _topBar;
        private readonly Panel _rowDivider;
        private readonly FlowLayoutPanel _row1;
        private readonly FlowLayoutPanel _row2;
        private readonly List<Panel> _vDividers = new List<Panel>();
        private readonly List<Label> _groupCaptions = new List<Label>();
        private readonly List<Button> _standardBtns = new List<Button>();
        private readonly List<Button> _toolIdleBtns = new List<Button>();

        private readonly Panel _updateBanner;
        private readonly Label _updateBannerLabel;
        private readonly Button _bannerUpdateNow;
        private readonly Button _bannerLater;
        private readonly Panel _cropBar;
        private readonly Label _cropLbl;
        private readonly Button _cropApply;
        private readonly Button _cropCancel;
        private readonly Panel _welcomePane;
        private readonly PictureBox _welcomeIconBox;
        private readonly Label _welcomeTitle;
        private readonly Label _welcomeSub;
        private readonly Label _welcomeFeatures;
        private readonly LinkLabel _welcomeBugLink;
        private readonly TableLayoutPanel _welcomeShortcutsTable;
        private readonly List<Panel> _welcomeRowPanels = new List<Panel>();
        private readonly List<Label> _welcomeKeyLabels = new List<Label>();
        private readonly List<Label> _welcomeDescLabels = new List<Label>();
        private readonly Label _wKeySnip;
        private readonly Label _wKeyScroll;
        private readonly Label _wKeyRecord;
        private readonly Label _wKeyOpen;
        private readonly StatusStrip _statusStrip;
        private readonly ToolStripStatusLabel _lblDims;
        private readonly ToolStripStatusLabel _lblZoomOut;
        private readonly ToolStripStatusLabel _lblZoom;
        private readonly ToolStripStatusLabel _lblZoomIn;
        private readonly ToolStripStatusLabel _lblZoom100;
        private readonly ToolStripStatusLabel _lblZoomFit;
        private readonly ToolStripStatusLabel _lblMsg;
        private readonly Label _toastLabel;
        private readonly Timer _toastTimer;
        private string _toastActionPath;
        private readonly ToolTip _toolTip;
        private readonly Dictionary<Control, string> _hoverTips = new Dictionary<Control, string>();
        private readonly HashSet<Control> _hoverWired = new HashSet<Control>();
        private string _defaultStatusHint = "";

        public string StatusMessage { get { return _lblMsg != null ? _lblMsg.Text : ""; } }
        public bool IsCropBarVisible { get { return _cropBar != null && _cropBar.Visible; } }
        public string GetToolTipText(Control ctrl) { return (_toolTip != null && ctrl != null) ? _toolTip.GetToolTip(ctrl) : ""; }

        private readonly Button _newSnipBtn;
        private readonly Button _scrollBtn;
        private readonly Button _recordBtn;
        private readonly Button _openBtn;
        private readonly Button _colorPickerBtn;
        private readonly Button _customSwatchBtn;
        private readonly FlowLayoutPanel _sizeGroup;
        private readonly FlowLayoutPanel _opacityGroup;
        private readonly ComboBox _opacityCombo;
        private readonly Label _opacityCap;
        private readonly Label _sizeCap;
        private bool _syncingOpacity;
        private readonly Button _undoBtn;
        private readonly Button _redoBtn;
        private readonly Button _cropBtn;
        private readonly Button _grabTextBtn;
        private readonly Button _copyBtn;
        private readonly Button _copySaveBtn;
        private readonly Button _settingsBtn;
        private readonly Button _updateBtn;
        private readonly Panel _styleSlot;
        private readonly Panel _colorSlot;
        private readonly Panel _row2ToolsDivider;
        private readonly Panel _row2StyleDivider;
        private SnipTool _toolBeforeCrop = SnipTool.Arrow;
        private bool _inCropMode;

        public Button ColorPickerToolbarButton { get { return _colorPickerBtn; } }
        public Button CustomSwatchButton { get { return _customSwatchBtn; } }
        public bool ColorPickerIsInsideStyleRow
        {
            get
            {
                Control p = _colorPickerBtn;
                while (p != null) { if (p == _row2) return true; p = p.Parent; }
                return false;
            }
        }

        private readonly Dictionary<SnipTool, Button> _toolButtons = new Dictionary<SnipTool, Button>();
        private readonly Dictionary<string, Button> _sizeButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _colorButtons = new Dictionary<string, Button>();

        private AppSettings _settings;
        private ThemePalette _theme;
        private UpdateInfo _pendingUpdate;
        private bool _forceClose;
        private bool _showWithoutActivation;

        protected override bool ShowWithoutActivation { get { return _showWithoutActivation; } }

        public event Action NewSnipRequested;
        public event Action ScrollSnipRequested;
        public event Action RecordVideoRequested;
        public event Action ColorPickerRequested;
        public event Action<AppSettings> SettingsChanged;
        public event Action<UpdateInfo> ApplyUpdateRequested;
        public event Func<string, Task<UpdateInfo>> CheckUpdateRequested;

        public EditorForm(AppSettings settings)
        {
            _settings = settings.Clone();
            _theme = ThemeManager.Resolve(_settings.Theme);

            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "SnipDog · Fast Capture & Annotate";
            Size = new Size(1180, 680);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9f);
            KeyPreview = true;
            AllowDrop = true;

            _toolTip = new ToolTip
            {
                InitialDelay = 300,
                AutoPopDelay = 7000,
                ReshowDelay = 150,
                ShowAlways = true
            };

            // Two-row structured toolbar (Row 1 Actions, Row 2 Tools + Style)
            _topBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12, 8, 12, 8),
                Margin = new Padding(0)
            };
            _topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _topBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _topBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
            _topBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Row 1: [New Snip] Scroll Record Open | Undo Redo | Crop… | Grab Text  Copy Image  Copy & Save | Settings [Update]
            _row1 = MakeRowPanel();
            var gCapture = MakeGroupFlow();
            _newSnipBtn = MakeBtn("New Snip", true, (s, e) => { if (NewSnipRequested != null) NewSnipRequested(); });
            _scrollBtn = MakeBtn("Scroll", false, (s, e) => { if (ScrollSnipRequested != null) ScrollSnipRequested(); });
            _recordBtn = MakeBtn("Record", false, (s, e) => { if (RecordVideoRequested != null) RecordVideoRequested(); });
            _openBtn = MakeBtn("Open", false, (s, e) => OpenImageDialog());
            _standardBtns.Add(_scrollBtn);
            _standardBtns.Add(_recordBtn);
            _standardBtns.Add(_openBtn);
            gCapture.Controls.AddRange(new Control[] { _newSnipBtn, _scrollBtn, _recordBtn, _openBtn });

            var gHistory = MakeGroupFlow();
            _undoBtn = MakeBtn("Undo", false, (s, e) => PerformUndo());
            _redoBtn = MakeBtn("Redo", false, (s, e) => PerformRedo());
            _undoBtn.Paint += OnDisabledReadablePaint;
            _redoBtn.Paint += OnDisabledReadablePaint;
            _standardBtns.Add(_undoBtn);
            _standardBtns.Add(_redoBtn);
            gHistory.Controls.AddRange(new Control[] { _undoBtn, _redoBtn });

            var gTransform = MakeGroupFlow();
            _cropBtn = MakeBtn("Crop…", false, (s, e) => ToggleCropMode());
            _cropBtn.Paint += OnDisabledReadablePaint;
            _standardBtns.Add(_cropBtn);
            gTransform.Controls.Add(_cropBtn);

            var gOutput = MakeGroupFlow();
            _grabTextBtn = MakeBtn("Grab Text", false, async (s, e) => await GrabTextAsync());
            _copyBtn = MakeBtn("Copy Image", false, (s, e) => CopyToClipboard());
            _copySaveBtn = MakeBtn("Copy & Save", false, (s, e) => CopyAndSave());
            _grabTextBtn.Paint += OnDisabledReadablePaint;
            _copyBtn.Paint += OnDisabledReadablePaint;
            _copySaveBtn.Paint += OnDisabledReadablePaint;
            _standardBtns.Add(_grabTextBtn);
            _standardBtns.Add(_copyBtn);
            _standardBtns.Add(_copySaveBtn);
            gOutput.Controls.AddRange(new Control[] { _grabTextBtn, _copyBtn, _copySaveBtn });

            var gApp = MakeGroupFlow();
            _settingsBtn = MakeBtn("Settings", false, (s, e) => OpenSettings());
            _standardBtns.Add(_settingsBtn);
            _updateBtn = MakeBtn("Update", true, (s, e) => OnUpdateButtonClick());
            _updateBtn.Visible = false;
            gApp.Controls.AddRange(new Control[] { _settingsBtn, _updateBtn });

            _row1.Controls.Add(gCapture);
            _row1.Controls.Add(MakeVerticalDivider(24, 6));
            _row1.Controls.Add(gHistory);
            _row1.Controls.Add(MakeVerticalDivider(24, 6));
            _row1.Controls.Add(gTransform);
            _row1.Controls.Add(MakeVerticalDivider(24, 6));
            _row1.Controls.Add(gOutput);
            _row1.Controls.Add(MakeVerticalDivider(24, 6));
            _row1.Controls.Add(gApp);
            foreach (Control grp in _row1.Controls)
            {
                var fp = grp as FlowLayoutPanel;
                if (fp == null) continue;
                foreach (Control child in fp.Controls)
                {
                    var b = child as Button;
                    if (b != null) b.Padding = new Padding(6, 2, 6, 2);
                }
            }

            // Hairline horizontal row divider
            _rowDivider = new Panel
            {
                Dock = DockStyle.Fill,
                Height = 1,
                Margin = new Padding(0, 4, 0, 4)
            };

            // Row 2: Select [Arrow] Box Oval Text Step Highlight | [Fixed-width Size / Opacity slot] | Color [7 swatches] [Custom slot] [Eyedropper]
            _row2 = MakeRowPanel();
            var gTools = MakeGroupFlow();
            AddToolBtn(gTools, SnipTool.Select, "Select");
            AddToolBtn(gTools, SnipTool.Arrow, "Arrow");
            AddToolBtn(gTools, SnipTool.Box, "Box");
            AddToolBtn(gTools, SnipTool.Oval, "Oval");
            AddToolBtn(gTools, SnipTool.Text, "Text");
            AddToolBtn(gTools, SnipTool.Step, "Step");
            AddToolBtn(gTools, SnipTool.Highlight, "Highlight");

            // Fixed-width contextual style slot so Color swatches NEVER jump horizontally between Arrow & Highlight
            var gStyle = MakeGroupFlow();
            _styleSlot = new Panel
            {
                Width = 176,
                Height = 40,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            _sizeGroup = MakeGroupFlow();
            _sizeCap = MakeCaption("Size");
            _sizeGroup.Controls.Add(_sizeCap);
            foreach (var key in new[] { "S", "M", "L" })
            {
                string k = key;
                var b = MakeBtn(k, false, (s, e) => SelectSize(k));
                b.MinimumSize = new Size(34, 30);
                _sizeButtons[k] = b;
                _sizeGroup.Controls.Add(b);
            }
            _styleSlot.Controls.Add(_sizeGroup);

            _opacityGroup = MakeGroupFlow();
            _opacityCap = MakeCaption("Opacity");
            _opacityGroup.Controls.Add(_opacityCap);
            _opacityCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Width = 58,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(0, 5, 2, 2)
            };
            _opacityCombo.Items.AddRange(new object[] { "20%", "30%", "40%", "50%", "60%", "75%", "90%", "100%" });
            _opacityCombo.SelectedItem = "40%";
            _opacityCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_syncingOpacity) return;
                string txt = (_opacityCombo.SelectedItem as string ?? "40%").TrimEnd('%');
                int pct;
                if (int.TryParse(txt, out pct)) Canvas.SetHighlightOpacity(pct);
            };
            BindHoverTip(_opacityCombo, "Opacity (%): 20–60% for highlighting, 100% + dark color for solid redaction");
            _opacityGroup.Controls.Add(_opacityCombo);
            _opacityGroup.Visible = false;
            _styleSlot.Controls.Add(_opacityGroup);
            gStyle.Controls.Add(_styleSlot);

            _row2StyleDivider = MakeVerticalDivider(22, 8);
            gStyle.Controls.Add(_row2StyleDivider);

            _colorSlot = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            var gColor = MakeGroupFlow();
            var colorCap = MakeCaption("Color");
            gColor.Controls.Add(colorCap);
            foreach (var entry in AppConfig.Palette)
            {
                var pe = entry;
                var sw = new Button
                {
                    Width = 24,
                    Height = 24,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = pe.Color,
                    Margin = new Padding(2, 4, 2, 4),
                    Cursor = Cursors.Hand,
                    Tag = pe.Hex,
                    Text = "",
                    TabStop = false
                };
                sw.FlatAppearance.BorderSize = 0;
                sw.Paint += OnSwatchPaint;
                sw.Click += (s, e) => SelectColor(pe.Hex);
                _colorButtons[pe.Hex] = sw;
                BindHoverTip(sw, "Color: " + pe.Name + " (" + pe.Hex + ")");
                gColor.Controls.Add(sw);
            }

            // Matched 24x24 vector eyedropper button sitting right beside the 7 palette swatches
            _colorPickerBtn = new Button
            {
                Width = 24,
                Height = 24,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(3, 4, 2, 4),
                Cursor = Cursors.Hand,
                Text = "",
                TabStop = false
            };
            _colorPickerBtn.FlatAppearance.BorderSize = 1;
            _colorPickerBtn.Paint += OnEyedropperPaint;
            _colorPickerBtn.Click += (s, e) => { if (ColorPickerRequested != null) ColorPickerRequested(); };
            _standardBtns.Add(_colorPickerBtn);
            gColor.Controls.Add(_colorPickerBtn);

            // Reserved custom swatch slot sits to the RIGHT of the eyedropper and stays completely invisible until filled
            _customSwatchBtn = new Button
            {
                Width = 24,
                Height = 24,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                Margin = new Padding(2, 4, 2, 4),
                Cursor = Cursors.Default,
                Tag = "",
                Text = "",
                TabStop = false,
                Enabled = false,
                Visible = true
            };
            _customSwatchBtn.FlatAppearance.BorderSize = 0;
            _customSwatchBtn.Paint += OnSwatchPaint;
            _customSwatchBtn.Click += (s, e) =>
            {
                string hex = _customSwatchBtn.Tag as string;
                if (!string.IsNullOrEmpty(hex)) SelectColor(hex);
            };
            BindHoverTip(_customSwatchBtn, "");
            gColor.Controls.Add(_customSwatchBtn);

            _colorSlot.Controls.Add(gColor);
            gStyle.Controls.Add(_colorSlot);

            // Vertical divider tighter spacing inside Row 2 so Tools + Style fit comfortably on one line
            _row2.Controls.Add(gTools);
            _row2ToolsDivider = MakeVerticalDivider(24, 6);
            _row2.Controls.Add(_row2ToolsDivider);
            _row2.Controls.Add(gStyle);

            _topBar.Controls.Add(_row1, 0, 0);
            _topBar.Controls.Add(_rowDivider, 0, 1);
            _topBar.Controls.Add(_row2, 0, 2);

            // Top update banner
            _updateBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                Visible = false,
                Padding = new Padding(12, 4, 12, 4)
            };
            _updateBannerLabel = new Label
            {
                Text = "Update available",
                Font = new Font("Segoe UI Semibold", 9f),
                AutoSize = true,
                Dock = DockStyle.Left,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _bannerLater = MakeBtn("Later", false, (s, e) => { _updateBanner.Visible = false; });
            _bannerLater.Dock = DockStyle.Right;
            _bannerUpdateNow = MakeBtn("Update Now", true, (s, e) => OnUpdateButtonClick());
            _bannerUpdateNow.Dock = DockStyle.Right;
            _updateBanner.Controls.Add(_bannerUpdateNow);
            _updateBanner.Controls.Add(_bannerLater);
            _updateBanner.Controls.Add(_updateBannerLabel);

            // Crop confirmation bar (left-aligned FlowLayoutPanel so buttons stay visible on ultrawide monitors)
            _cropBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                Visible = false,
                Padding = new Padding(12, 4, 12, 4)
            };
            var cropFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            _cropApply = MakeBtn("Apply Crop (Enter)", true, (s, e) => ApplyCropWithFeedback());
            _cropApply.Margin = new Padding(0, 0, 8, 0);
            _cropCancel = MakeBtn("Cancel (Esc)", false, (s, e) => { Canvas.ClearCropSelection(); ExitCropMode(); });
            _cropCancel.Margin = new Padding(0, 0, 12, 0);
            _standardBtns.Add(_cropCancel);
            _cropLbl = new Label
            {
                Text = "Crop area selected",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 9f),
                Margin = new Padding(0, 8, 0, 0)
            };
            cropFlow.Controls.Add(_cropApply);
            cropFlow.Controls.Add(_cropCancel);
            cropFlow.Controls.Add(_cropLbl);
            _cropBar.Controls.Add(cropFlow);

            // Status bar
            _statusStrip = new StatusStrip { SizingGrip = true };
            _lblDims = new ToolStripStatusLabel("No image");
            _lblZoomOut = new ToolStripStatusLabel(" − ") { ToolTipText = "Zoom out (Ctrl+Wheel down)" };
            _lblZoomOut.Click += (s, e) => Canvas.ZoomBy(1f / 1.2f);
            _lblZoom = new ToolStripStatusLabel("100%") { ToolTipText = "Click to toggle 100% / Fit" };
            _lblZoom.Click += (s, e) =>
            {
                if (!Canvas.HasImage) return;
                if (Math.Abs(Canvas.Zoom - 1.0f) < 0.02f) Canvas.FitToWindow();
                else Canvas.SetZoom(1.0f);
            };
            _lblZoomIn = new ToolStripStatusLabel(" + ") { ToolTipText = "Zoom in (Ctrl+Wheel up)" };
            _lblZoomIn.Click += (s, e) => Canvas.ZoomBy(1.2f);
            _lblZoom100 = new ToolStripStatusLabel("100%") { ToolTipText = "Actual size (100%) — scroll with mouse wheel" };
            _lblZoom100.Click += (s, e) => Canvas.SetZoom(1.0f);
            _lblZoomFit = new ToolStripStatusLabel("Fit") { ToolTipText = "Fit entire image to window" };
            _lblZoomFit.Click += (s, e) => Canvas.FitToWindow();
            _lblMsg = new ToolStripStatusLabel("") { Spring = true, TextAlign = ContentAlignment.MiddleRight };
            _statusStrip.Items.AddRange(new ToolStripItem[]
            {
                _lblDims,
                new ToolStripSeparator(),
                _lblZoomOut, _lblZoom, _lblZoomIn,
                new ToolStripSeparator(),
                _lblZoom100, _lblZoomFit,
                _lblMsg
            });

            // Canvas
            Canvas = new SnipCanvas { Dock = DockStyle.Fill };
            Canvas.ImageChanged += (w, h) =>
            {
                bool has = w > 0 && h > 0;
                _welcomePane.Visible = !has;
                Canvas.Visible = has;
                _lblDims.Text = has ? (w + " × " + h + " px") : "No image";
                UpdateActionStates();
            };
            Canvas.ZoomChanged += z => { _lblZoom.Text = Math.Round(z * 100) + "%"; };
            Canvas.CropSelectionChanged += vis =>
            {
                _cropBar.Visible = vis;
                if (vis)
                {
                    _cropLbl.Text = string.Format("Crop area: {0} × {1} px — Enter to apply", Canvas.CropRect.Width, Canvas.CropRect.Height);
                }
                UpdateActionStates();
                PerformLayout();
            };
            Canvas.UndoStack.Changed += () =>
            {
                UpdateActionStates();
                if (Canvas.HasImage && Canvas.UndoStack.Count > 0)
                {
                    using (var exp = Canvas.ExportImage())
                    {
                        ClipboardHelper.CopyImage(exp);
                    }
                }
            };
            Canvas.SelectionChanged += item => UpdateContextualStyleControls(item);

            // Welcome pane (Oreo icon + Option 1 hook + unique features + clickable shortcut rows + Report a bug)
            _welcomePane = BuildWelcomePane(out _welcomeIconBox, out _welcomeTitle, out _welcomeSub, out _welcomeFeatures, out _welcomeShortcutsTable,
                out _wKeySnip, out _wKeyScroll, out _wKeyRecord, out _wKeyOpen, out _welcomeBugLink);

            // Toast overlay
            _toastLabel = new Label
            {
                AutoSize = true,
                Padding = new Padding(16, 8, 16, 8),
                Font = new Font("Segoe UI Semibold", 9f),
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };
            _toastTimer = new Timer { Interval = 2600 };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toastActionPath = null; _toastLabel.Cursor = Cursors.Default; _toastLabel.Visible = false; };
            _toastLabel.MouseEnter += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_toastActionPath)) _toastTimer.Stop();
            };
            _toastLabel.MouseLeave += (s, e) =>
            {
                if (!string.IsNullOrEmpty(_toastActionPath) && _toastLabel.Visible) _toastTimer.Start();
            };
            _toastLabel.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                string target = _toastActionPath;
                if (string.IsNullOrEmpty(target)) return;
                _toastTimer.Stop();
                _toastActionPath = null;
                _toastLabel.Cursor = Cursors.Default;
                _toastLabel.Visible = false;
                try
                {
                    if (File.Exists(target))
                    {
                        System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + target + "\"");
                    }
                    else
                    {
                        string folder = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                        {
                            System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\"");
                        }
                    }
                }
                catch (Exception ex)
                {
                    ShowToast("Could not open folder: " + ex.Message, 3500);
                }
            };

            Controls.Add(_toastLabel);
            Controls.Add(Canvas);
            Controls.Add(_welcomePane);
            Controls.Add(_cropBar);
            Controls.Add(_topBar);
            Controls.Add(_updateBanner);
            Controls.Add(_statusStrip);
            _toastLabel.BringToFront();

            // Apply initial state & theme
            RefreshShortcutHints();
            SelectTool(SnipTool.Arrow);
            SelectSize(AppConfig.DefaultSizeKey);
            SelectColor(AppConfig.DefaultColorHex);
            ApplyTheme(_theme);
            UpdateActionStates();
            Canvas.Visible = false;
            _welcomePane.Visible = true;

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            Activated += (s, e) => RearmToolTips();
            Resize += (s, e) =>
            {
                if (WindowState != FormWindowState.Minimized) RearmToolTips();
            };
        }

        private void BindHoverTip(Control ctrl, string text)
        {
            if (ctrl == null) return;
            _hoverTips[ctrl] = text ?? "";
            if (_toolTip != null) _toolTip.SetToolTip(ctrl, text ?? "");
            if (_hoverWired.Add(ctrl))
            {
                ctrl.MouseEnter += (s, e) =>
                {
                    string tip;
                    if (_hoverTips.TryGetValue(ctrl, out tip) && !string.IsNullOrEmpty(tip) && _lblMsg != null)
                    {
                        _lblMsg.Text = tip;
                    }
                };
                ctrl.MouseLeave += (s, e) =>
                {
                    if (_lblMsg != null) _lblMsg.Text = _defaultStatusHint;
                };
            }
        }

        private void RearmToolTips()
        {
            if (_toolTip == null) return;
            _toolTip.Active = false;
            _toolTip.RemoveAll();
            _toolTip.Active = true;
            foreach (var kv in _hoverTips)
            {
                if (kv.Key != null && !kv.Key.IsDisposed)
                {
                    _toolTip.SetToolTip(kv.Key, kv.Value);
                }
            }
        }

        private void ApplyCropWithFeedback()
        {
            if (!Canvas.HasCropSelection) return;
            if (Canvas.ApplyCrop())
            {
                int w = Canvas.ImageSize.Width;
                int h = Canvas.ImageSize.Height;
                ExitCropMode();
                ShowToast(string.Format("Cropped to {0} × {1} px and copied", w, h), 3000);
            }
        }

        private void ToggleCropMode()
        {
            if (!Canvas.HasImage) return;
            if (_inCropMode)
            {
                Canvas.ClearCropSelection();
                ExitCropMode();
                return;
            }
            _toolBeforeCrop = Canvas.CurrentTool == SnipTool.Crop ? SnipTool.Arrow : Canvas.CurrentTool;
            _inCropMode = true;
            SelectTool(SnipTool.Crop);
            ShowToast("Drag the area to keep — Enter to apply or Esc to cancel", 2800);
        }

        private void ExitCropMode()
        {
            _inCropMode = false;
            if (Canvas.CurrentTool == SnipTool.Crop)
            {
                SelectTool(_toolBeforeCrop);
            }
            else
            {
                RefreshToolStyles();
                UpdateContextualStyleControls(Canvas.PrimarySelectedItem);
            }
        }

        private string ShortcutText(string key)
        {
            string val;
            if (_settings.Shortcuts != null && _settings.Shortcuts.TryGetValue(key, out val) && !string.IsNullOrWhiteSpace(val))
                return val.Trim();
            return "";
        }

        private void RefreshShortcutHints()
        {
            string cap = ShortcutText("global_capture");
            string scr = ShortcutText("global_scroll_capture");
            string rec = ShortcutText("global_record_video");
            string pick = ShortcutText("global_color_picker");
            string open = ShortcutText("open_image");
            string undo = ShortcutText("undo");
            string redo = ShortcutText("redo");
            string ocr = ShortcutText("grab_text");
            string copy = ShortcutText("copy");
            string save = ShortcutText("copy_save");
            string saveFolder = AppConfig.ResolveSaveDir(_settings.SaveFolder);

            BindHoverTip(_newSnipBtn, TipWithKey("New Snip", cap, "Drag to capture a region, or Enter for full screen"));
            BindHoverTip(_scrollBtn, TipWithKey("Scroll Capture", scr, "Drag a scrollable area, click Start, scroll manually, then Stop or Esc"));
            BindHoverTip(_recordBtn, TipWithKey("Record Video", rec, "Drag a region to record a silent MP4 clip"));
            BindHoverTip(_colorPickerBtn, TipWithKey("Pick Color", pick, "Sample any screen pixel (Right-click or Shift for RGB)"));
            BindHoverTip(_openBtn, TipWithKey("Open Image", open, "Open a PNG, JPG, BMP, or GIF file"));
            BindHoverTip(_undoBtn, TipWithKey("Undo", undo, "Undo the last change"));
            BindHoverTip(_redoBtn, TipWithKey("Redo", redo, "Redo the last change"));
            BindHoverTip(_grabTextBtn, TipWithKey("Grab Text", ocr, "Copy text from the image using offline Windows OCR"));
            BindHoverTip(_copyBtn, TipWithKey("Copy Image", copy, "Copy the annotated image to clipboard"));
            BindHoverTip(_copySaveBtn, TipWithKey("Copy & Save", save, "Copy to clipboard and save PNG to " + saveFolder));
            BindHoverTip(_settingsBtn, "Settings: Theme, save folder, post-snip behavior, shortcuts, and updates");
            BindHoverTip(_updateBtn, "Update available — click to download and restart");
            BindHoverTip(_bannerLater, "Hide this banner for now");
            BindHoverTip(_bannerUpdateNow, "Download the latest release and restart");
            BindHoverTip(_cropBtn, TipWithKey("Crop", ShortcutText("tool_crop"), "Drag an area to trim the image"));
            BindHoverTip(_cropCancel, "Cancel crop selection (Esc)");
            BindHoverTip(_cropApply, "Apply crop (Enter)");

            SetToolTipForTool(SnipTool.Select, "Select", "tool_select", "Move, resize, rotate arrows, or press Delete");
            SetToolTipForTool(SnipTool.Arrow, "Arrow", "tool_arrow", "Draw an arrow (Shift snaps to 45°)");
            SetToolTipForTool(SnipTool.Box, "Box", "tool_box", "Draw a rectangle (Shift for a square)");
            SetToolTipForTool(SnipTool.Oval, "Oval", "tool_oval", "Draw an ellipse (Shift for a circle)");
            SetToolTipForTool(SnipTool.Step, "Step", "tool_step", "Stamp numbered steps (1, 2, 3)");
            SetToolTipForTool(SnipTool.Highlight, "Highlight", "tool_highlight", "Highlight text (40%) or redact (100% + dark color)");
            SetToolTipForTool(SnipTool.Text, "Text", "tool_text", "Click inside the image to add text (Enter to commit)");

            foreach (var kv in _sizeButtons)
            {
                string desc = AppConfig.StrokeLabels.ContainsKey(kv.Key) ? AppConfig.StrokeLabels[kv.Key] : kv.Key;
                BindHoverTip(kv.Value, "Size " + kv.Key + " — " + desc);
            }

            _defaultStatusHint = "v" + AppConfig.Version;
            _lblMsg.Text = _defaultStatusHint;

            if (_welcomeSub != null)
            {
                string sizeTxt = "235 KB";
                try
                {
                    string asmPath = typeof(AppConfig).Assembly.Location;
                    if (!string.IsNullOrEmpty(asmPath) && File.Exists(asmPath))
                    {
                        long bytes = new FileInfo(asmPath).Length;
                        if (bytes > 0) sizeTxt = Math.Round(bytes / 1024.0) + " KB";
                    }
                }
                catch { }
                _welcomeSub.Text = sizeTxt + " — smaller than a single screenshot. No install, 100% local.";
            }
            if (_welcomeFeatures != null)
            {
                _welcomeFeatures.Text = "Region snip  ·  Scrolling capture  ·  Video clip  ·  Offline OCR  ·  Annotate";
            }
            if (_wKeySnip != null) _wKeySnip.Text = string.IsNullOrEmpty(cap) ? "New Snip" : cap;
            if (_wKeyScroll != null) _wKeyScroll.Text = string.IsNullOrEmpty(scr) ? "Scroll" : scr;
            if (_wKeyRecord != null) _wKeyRecord.Text = string.IsNullOrEmpty(rec) ? "Record" : rec;
            if (_wKeyOpen != null) _wKeyOpen.Text = string.IsNullOrEmpty(open) ? "Open" : open;
        }

        private void SetToolTipForTool(SnipTool tool, string name, string shortcutKey, string desc)
        {
            Button btn;
            if (_toolButtons.TryGetValue(tool, out btn))
            {
                BindHoverTip(btn, TipWithKey(name, ShortcutText(shortcutKey), desc));
            }
        }

        private static string TipWithKey(string title, string key, string desc)
        {
            return string.IsNullOrEmpty(key) ? (title + ": " + desc) : (title + " (" + key + "): " + desc);
        }

        private void UpdateActionStates()
        {
            bool has = Canvas.HasImage;
            bool cropPending = Canvas.HasCropSelection;
            bool canOutput = has && !cropPending;
            _cropBtn.Enabled = has;
            _copyBtn.Enabled = canOutput;
            _copySaveBtn.Enabled = canOutput;
            _grabTextBtn.Enabled = canOutput;
            _undoBtn.Enabled = has && Canvas.UndoStack.CanUndo;
            _redoBtn.Enabled = has && Canvas.UndoStack.CanRedo;
            _undoBtn.Invalidate();
            _redoBtn.Invalidate();

            // Disable all annotation tools & style controls until there is an image to edit
            foreach (var b in _toolButtons.Values)
            {
                b.Enabled = has;
                b.Cursor = has ? Cursors.Hand : Cursors.Default;
            }
            foreach (var b in _sizeButtons.Values) b.Enabled = has;
            foreach (var b in _colorButtons.Values) b.Enabled = has;
            if (_opacityCombo != null) _opacityCombo.Enabled = has;
            if (_colorPickerBtn != null) _colorPickerBtn.Enabled = has;
            if (_customSwatchBtn != null)
            {
                string customHex = _customSwatchBtn.Tag as string;
                _customSwatchBtn.Enabled = has && !string.IsNullOrEmpty(customHex);
            }

            RefreshCropButtonStyle();
            RefreshToolStyles();
            UpdateContextualStyleControls(Canvas.PrimarySelectedItem);
        }

        private void OnDisabledReadablePaint(object sender, PaintEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || btn.Enabled) return;
            var g = e.Graphics;
            g.Clear(_theme.TopBarBg);
            using (var border = new Pen(_theme.Divider, 1f))
            {
                g.DrawRectangle(border, 0, 0, btn.Width - 1, btn.Height - 1);
            }
            TextRenderer.DrawText(
                g,
                btn.Text,
                btn.Font,
                new Rectangle(0, 0, btn.Width, btn.Height),
                _theme.DisabledFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void RefreshCropButtonStyle()
        {
            if (_cropBtn == null) return;
            bool active = _inCropMode || Canvas.CurrentTool == SnipTool.Crop;
            _cropBtn.BackColor = active ? _theme.SelectedBg : _theme.ButtonBg;
            _cropBtn.ForeColor = active ? _theme.SelectedFg : _theme.ButtonFg;
            _cropBtn.FlatAppearance.BorderSize = active ? 2 : 1;
            _cropBtn.FlatAppearance.BorderColor = active ? _theme.SelectedBorder : _theme.ButtonBorder;
        }

        public void ApplyTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemeManager.Resolve(ThemeManager.ModeSystem);

            BackColor = _theme.WindowBg;
            ForeColor = _theme.TextPrimary;
            _topBar.BackColor = _theme.TopBarBg;
            _row1.BackColor = _theme.TopBarBg;
            _row2.BackColor = _theme.TopBarBg;
            _rowDivider.BackColor = _theme.Divider;
            foreach (var d in _vDividers) d.BackColor = _theme.Divider;
            foreach (var c in _groupCaptions) c.ForeColor = _theme.TextSecondary;

            _statusStrip.BackColor = _theme.StatusBg;
            _statusStrip.ForeColor = _theme.StatusFg;
            _lblDims.ForeColor = _theme.TextPrimary;
            _lblZoomOut.ForeColor = _theme.TextPrimary;
            _lblZoom.ForeColor = _theme.SelectedFg;
            _lblZoomIn.ForeColor = _theme.TextPrimary;
            _lblZoom100.ForeColor = _theme.TextPrimary;
            _lblZoomFit.ForeColor = _theme.TextPrimary;
            _lblMsg.ForeColor = _theme.StatusFg;

            _welcomePane.BackColor = _theme.CanvasBg;
            _welcomeTitle.ForeColor = _theme.TextPrimary;
            _welcomeSub.ForeColor = _theme.TextSecondary;
            if (_welcomeFeatures != null) _welcomeFeatures.ForeColor = _theme.StatusFg;
            if (_welcomeBugLink != null)
            {
                _welcomeBugLink.LinkColor = _theme.TextSecondary;
                _welcomeBugLink.VisitedLinkColor = _theme.TextSecondary;
                _welcomeBugLink.ActiveLinkColor = _theme.SelectedFg;
                _welcomeBugLink.ForeColor = _theme.TextSecondary;
            }

            _toastLabel.BackColor = _theme.ToastBg;
            _toastLabel.ForeColor = _theme.ToastFg;

            _updateBanner.BackColor = _theme.BannerBg;
            _updateBannerLabel.ForeColor = _theme.BannerFg;
            _bannerUpdateNow.BackColor = _theme.BannerBtnBg;
            _bannerUpdateNow.ForeColor = _theme.BannerBtnFg;
            _bannerUpdateNow.FlatAppearance.BorderColor = _theme.BannerBtnBg;
            _bannerLater.BackColor = _theme.BannerBg;
            _bannerLater.ForeColor = _theme.BannerFg;
            _bannerLater.FlatAppearance.BorderColor = _theme.BannerFg;

            _cropBar.BackColor = _theme.BannerBg;
            _cropLbl.ForeColor = _theme.BannerFg;
            _cropApply.BackColor = _theme.BannerBtnBg;
            _cropApply.ForeColor = _theme.BannerBtnFg;
            _cropApply.FlatAppearance.BorderColor = _theme.BannerBtnBg;

            // Keep New Snip as the sole solid primary action on the toolbar; Grab Text & Copy & Save stay neutral
            _newSnipBtn.BackColor = _theme.PrimaryBg;
            _newSnipBtn.ForeColor = _theme.PrimaryFg;
            _newSnipBtn.FlatAppearance.BorderColor = _theme.PrimaryBg;

            _updateBtn.BackColor = _theme.BannerBtnBg;
            _updateBtn.ForeColor = _theme.BannerBtnFg;
            _updateBtn.FlatAppearance.BorderColor = _theme.BannerBtnBg;

            foreach (var b in _standardBtns)
            {
                b.BackColor = _theme.ButtonBg;
                b.ForeColor = _theme.ButtonFg;
                b.FlatAppearance.BorderColor = _theme.ButtonBorder;
                b.FlatAppearance.MouseOverBackColor = _theme.ButtonHoverBg;
                b.FlatAppearance.MouseDownBackColor = _theme.ButtonDownBg;
            }
            foreach (var rp in _welcomeRowPanels)
            {
                rp.BackColor = _theme.CanvasBg;
            }
            foreach (var kl in _welcomeKeyLabels)
            {
                kl.BackColor = _theme.TopBarBg;
                kl.ForeColor = _theme.TextPrimary;
            }
            foreach (var dl in _welcomeDescLabels)
            {
                dl.ForeColor = _theme.TextSecondary;
            }
            if (_welcomeShortcutsTable != null)
            {
                _welcomeShortcutsTable.BackColor = _theme.CanvasBg;
            }

            if (_opacityCombo != null)
            {
                _opacityCombo.BackColor = _theme.InputBg;
                _opacityCombo.ForeColor = _theme.InputFg;
            }
            if (_colorPickerBtn != null) _colorPickerBtn.Invalidate();
            Canvas.ApplyTheme(_theme);
            RefreshToolStyles();
            RefreshCropButtonStyle();
            RefreshSizeStyles();
            RefreshColorStyles();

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
            SyncStyleSlotSize();
        }

        public void SetForceClose()
        {
            _forceClose = true;
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings.Clone();
            RefreshShortcutHints();
            ApplyTheme(ThemeManager.Resolve(_settings.Theme));
        }

        public void RefreshSystemTheme()
        {
            if (ThemeManager.NormalizeMode(_settings.Theme) == ThemeManager.ModeSystem)
            {
                ApplyTheme(ThemeManager.Resolve(ThemeManager.ModeSystem));
            }
        }

        private void UpdateWindowTitle(string fileName = null)
        {
            if (!Canvas.HasImage)
            {
                Text = "SnipDog · Fast Capture & Annotate";
                return;
            }
            Text = string.IsNullOrWhiteSpace(fileName)
                ? "SnipDog — Unsaved Snip"
                : ("SnipDog — " + fileName.Trim());
        }

        public void ShowImage(Bitmap bmp, bool takeOwnership = true, string afterSnipAction = "open")
        {
            Canvas.LoadImage(bmp, takeOwnership);
            UpdateWindowTitle(null);
            if (Canvas.HasImage)
            {
                ClipboardHelper.CopyImage(Canvas.BaseImage);
            }
            string mode = (afterSnipAction ?? "open").Trim().ToLowerInvariant();
            if (mode == "tray")
            {
                if (Visible) Hide();
                return;
            }
            if (mode == "minimized")
            {
                ShowInTaskbar = true;
                if (!Visible)
                {
                    _showWithoutActivation = true;
                    try
                    {
                        WindowState = FormWindowState.Minimized;
                        Show();
                    }
                    finally
                    {
                        _showWithoutActivation = false;
                    }
                }
                else if (WindowState != FormWindowState.Minimized)
                {
                    Win32.ShowWindow(Handle, Win32.SW_SHOWMINNOACTIVE);
                }
                return;
            }
            ShowInTaskbar = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            BringToFront();
            Activate();
            RearmToolTips();
            Canvas.Focus();
            ShowToast("Copied to clipboard", 2400);
        }

        public void SetAvailableUpdate(UpdateInfo info)
        {
            if (info != null && info.UpdateAvailable)
            {
                _pendingUpdate = info;
                _updateBtn.Text = "Update " + info.TagName;
                _updateBtn.Visible = true;
                _updateBannerLabel.Text = "SnipDog " + info.TagName + " is ready to install";
                _updateBanner.Visible = true;
                ShowToast("SnipDog " + info.TagName + " is available", 4000);
            }
        }

        public void ShowToast(string message, int durationMs = 2600, string actionPath = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toastActionPath = actionPath;
            _toastLabel.Cursor = string.IsNullOrEmpty(actionPath) ? Cursors.Default : Cursors.Hand;
            _toastLabel.Text = message;
            _toastLabel.Location = new Point(
                Math.Max(12, (ClientSize.Width - _toastLabel.PreferredWidth) / 2),
                Math.Max(90, ClientSize.Height - 72));
            _toastLabel.Visible = true;
            _toastLabel.BringToFront();
            _toastTimer.Interval = Math.Max(1200, durationMs);
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private Panel BuildWelcomePane(
            out PictureBox iconOut,
            out Label titleOut,
            out Label subOut,
            out Label featuresOut,
            out TableLayoutPanel tableOut,
            out Label keySnip,
            out Label keyScroll,
            out Label keyRecord,
            out Label keyOpen,
            out LinkLabel bugLinkOut)
        {
            var pane = new Panel { Dock = DockStyle.Fill };
            var card = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true
            };

            // Title row with built-in Oreo icon (46x46) vertically centered with "SnipDog vX.Y.Z"
            var titleRow = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(0)
            };
            titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            titleRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            iconOut = new PictureBox
            {
                Size = new Size(46, 46),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = IconFactory.BuildPoodleBitmap(64),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 12, 0),
                BackColor = Color.Transparent
            };
            titleOut = new Label
            {
                Text = "SnipDog  v" + AppConfig.Version,
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 20f),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0)
            };
            titleRow.Controls.Add(iconOut, 0, 0);
            titleRow.Controls.Add(titleOut, 1, 0);

            subOut = new Label
            {
                Text = "",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10f),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            featuresOut = new Label
            {
                Text = "",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 20)
            };

            tableOut = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            tableOut.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            keySnip = AddWelcomeActionRow(tableOut, 0, "Alt+Shift+S", "Capture a region (Enter for full screen)", () => { if (NewSnipRequested != null) NewSnipRequested(); });
            keyScroll = AddWelcomeActionRow(tableOut, 1, "Alt+Shift+W", "Scrolling capture for long pages", () => { if (ScrollSnipRequested != null) ScrollSnipRequested(); });
            keyRecord = AddWelcomeActionRow(tableOut, 2, "Alt+Shift+R", "Record a silent video clip", () => { if (RecordVideoRequested != null) RecordVideoRequested(); });
            keyOpen = AddWelcomeActionRow(tableOut, 3, "Ctrl+O", "Open an image, or drop one here", OpenImageDialog);

            bugLinkOut = new LinkLabel
            {
                Text = "Report a bug",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(4, 16, 0, 0),
                Cursor = Cursors.Hand
            };
            bugLinkOut.LinkClicked += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = AppConfig.BuildBugReportUrl(),
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            BindHoverTip(bugLinkOut, "Open GitHub Issues to report a bug");

            card.Controls.Add(titleRow);
            card.Controls.Add(subOut);
            card.Controls.Add(featuresOut);
            card.Controls.Add(tableOut);
            card.Controls.Add(bugLinkOut);
            pane.Controls.Add(card);
            pane.Resize += (s, e) =>
            {
                card.Location = new Point(
                    Math.Max(24, (pane.Width - card.Width) / 2),
                    Math.Max(24, (pane.Height - card.Height) / 2));
            };
            return pane;
        }

        private Label AddWelcomeActionRow(TableLayoutPanel table, int row, string keyText, string description, Action onClick)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var rowPanel = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 2, 0, 2),
                Padding = new Padding(4, 3, 12, 3),
                Cursor = Cursors.Hand
            };
            var inner = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Cursor = Cursors.Hand
            };
            var keyLbl = new Label
            {
                Text = keyText,
                UseMnemonic = false,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold),
                AutoSize = true,
                MinimumSize = new Size(124, 0),
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(10, 5, 10, 5),
                Margin = new Padding(0, 0, 14, 0),
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand
            };
            var descLbl = new Label
            {
                Text = description,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10f),
                AutoSize = true,
                Margin = new Padding(0, 5, 0, 0),
                Cursor = Cursors.Hand
            };

            EventHandler clickHandler = (s, e) => { if (onClick != null) onClick(); };
            EventHandler enterHandler = (s, e) => { rowPanel.BackColor = _theme.ButtonHoverBg; inner.BackColor = _theme.ButtonHoverBg; };
            EventHandler leaveHandler = (s, e) => { rowPanel.BackColor = _theme.CanvasBg; inner.BackColor = _theme.CanvasBg; };
            foreach (Control c in new Control[] { rowPanel, inner, keyLbl, descLbl })
            {
                c.Click += clickHandler;
                c.MouseEnter += enterHandler;
                c.MouseLeave += leaveHandler;
            }

            inner.Controls.Add(keyLbl);
            inner.Controls.Add(descLbl);
            rowPanel.Controls.Add(inner);

            _welcomeRowPanels.Add(rowPanel);
            _welcomeKeyLabels.Add(keyLbl);
            _welcomeDescLabels.Add(descLbl);
            table.Controls.Add(rowPanel, 0, row);
            return keyLbl;
        }

        private static FlowLayoutPanel MakeRowPanel()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
        }

        private static FlowLayoutPanel MakeGroupFlow()
        {
            return new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
        }

        private Panel MakeVerticalDivider(int height = 24, int sideMargin = 10)
        {
            var div = new Panel
            {
                Width = 1,
                Height = height,
                Margin = new Padding(sideMargin, 4, sideMargin, 4)
            };
            _vDividers.Add(div);
            return div;
        }

        private Label MakeCaption(string text)
        {
            var l = new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Margin = new Padding(2, 8, 4, 2)
            };
            _groupCaptions.Add(l);
            return l;
        }

        private void AddToolBtn(FlowLayoutPanel group, SnipTool tool, string label)
        {
            var b = MakeBtn(label, false, (s, e) => SelectTool(tool));
            b.Padding = new Padding(6, 2, 6, 2);
            b.FlatAppearance.BorderSize = 0;
            b.Paint += OnToolBtnPaint;
            _toolButtons[tool] = b;
            _toolIdleBtns.Add(b);
            group.Controls.Add(b);
        }

        private void OnToolBtnPaint(object sender, PaintEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null || btn.Enabled) return;
            var g = e.Graphics;
            g.Clear(_theme.TopBarBg);
            TextRenderer.DrawText(
                g,
                btn.Text,
                btn.Font,
                new Rectangle(0, 0, btn.Width, btn.Height),
                _theme.DisabledFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        public bool AreAnnotationToolsEnabled
        {
            get
            {
                foreach (var b in _toolButtons.Values)
                    if (!b.Enabled) return false;
                return _toolButtons.Count > 0;
            }
        }

        private static Button MakeBtn(string text, bool isPrimary, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                UseMnemonic = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, 32),
                FlatStyle = FlatStyle.Flat,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(2, 1, 2, 1),
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9f, isPrimary ? FontStyle.Bold : FontStyle.Regular)
            };
            b.FlatAppearance.BorderSize = 1;
            b.Click += onClick;
            return b;
        }

        public void SelectTool(SnipTool tool)
        {
            if (tool != SnipTool.Crop) _inCropMode = false;
            else _inCropMode = true;
            Canvas.SetTool(tool);
            RefreshToolStyles();
            RefreshCropButtonStyle();
            UpdateContextualStyleControls(Canvas.PrimarySelectedItem);
            if (Canvas.Visible) Canvas.Focus();
        }

        public bool IsOpacityControlVisible { get { return _opacityGroup != null && _opacityGroup.Visible; } }
        public bool IsSizeControlVisible { get { return _sizeGroup != null && _sizeGroup.Visible; } }
        public bool IsColorSlotVisible { get { return _colorSlot != null && _colorSlot.Visible; } }
        public bool IsCopyEnabled { get { return _copyBtn != null && _copyBtn.Enabled; } }
        public bool IsCopySaveEnabled { get { return _copySaveBtn != null && _copySaveBtn.Enabled; } }
        public bool IsGrabTextEnabled { get { return _grabTextBtn != null && _grabTextBtn.Enabled; } }
        public bool CropButtonInRow1 { get { return _cropBtn != null && _cropBtn.Parent != null && _cropBtn.Parent.Parent == _row1; } }
        public int ColorSlotLeftX { get { return _colorSlot != null ? _colorSlot.Left : -1; } }
        public string DisplayedOpacityText { get { return _opacityCombo != null ? (_opacityCombo.SelectedItem as string ?? "") : ""; } }

        private void SyncStyleSlotSize()
        {
            if (_styleSlot == null) return;
            Size szPref = _sizeGroup != null ? _sizeGroup.GetPreferredSize(Size.Empty) : Size.Empty;
            Size opPref = _opacityGroup != null ? _opacityGroup.GetPreferredSize(Size.Empty) : Size.Empty;
            // Reserve a small buffer so toggling BorderSize=2 across S/M/L never clips or shifts Color swatches.
            int targetW = Math.Max(szPref.Width, opPref.Width) + 8;
            int targetH = Math.Max(szPref.Height, opPref.Height) + 2;
            if (targetW > 0 && targetH > 0)
            {
                if (_styleSlot.Width < targetW) _styleSlot.Width = targetW;
                if (_styleSlot.Height < targetH) _styleSlot.Height = targetH;
            }
        }

        private void UpdateContextualStyleControls(AnnotationItem selected)
        {
            bool has = Canvas.HasImage;
            bool isSelect = Canvas.CurrentTool == SnipTool.Select;
            bool isCrop = Canvas.CurrentTool == SnipTool.Crop;
            bool showAnyStyle = has && !isCrop && (!isSelect || selected != null);

            bool showOpacity = showAnyStyle && (
                Canvas.CurrentTool == SnipTool.Highlight ||
                (isSelect && selected is HighlightItem));
            bool showSize = showAnyStyle && !showOpacity;

            if (_sizeGroup != null) _sizeGroup.Visible = showSize;
            if (_opacityGroup != null) _opacityGroup.Visible = showOpacity;
            if (_row2ToolsDivider != null) _row2ToolsDivider.Visible = showAnyStyle;
            if (_row2StyleDivider != null) _row2StyleDivider.Visible = showAnyStyle;
            if (_colorSlot != null) _colorSlot.Visible = showAnyStyle;

            // Always synchronize opacity dropdown to the ACTIVE context (selected highlight OR Highlight tool default)
            if (showOpacity && _opacityCombo != null)
            {
                var hl = isSelect ? (selected as HighlightItem) : null;
                int targetPct = hl != null ? hl.OpacityPercent : Canvas.CurrentHighlightOpacity;
                string target = targetPct + "%";
                _syncingOpacity = true;
                try
                {
                    if (_opacityCombo.Items.Contains(target))
                        _opacityCombo.SelectedItem = target;
                }
                finally
                {
                    _syncingOpacity = false;
                }
            }
            SyncStyleSlotSize();
            if (_styleSlot != null) _styleSlot.PerformLayout();
            if (_row2 != null) _row2.PerformLayout();
        }

        private void RefreshToolStyles()
        {
            bool has = Canvas.HasImage;
            foreach (var kv in _toolButtons)
            {
                bool active = has && kv.Key == Canvas.CurrentTool;
                kv.Value.BackColor = active ? _theme.SelectedBg : _theme.TopBarBg;
                kv.Value.ForeColor = active ? _theme.SelectedFg : (has ? _theme.ButtonFg : _theme.DisabledFg);
                kv.Value.FlatAppearance.BorderSize = active ? 2 : 0;
                kv.Value.FlatAppearance.BorderColor = _theme.SelectedBorder;
                kv.Value.FlatAppearance.MouseOverBackColor = active ? _theme.SelectedBg : (has ? _theme.ButtonHoverBg : _theme.TopBarBg);
                kv.Value.FlatAppearance.MouseDownBackColor = has ? _theme.ButtonDownBg : _theme.TopBarBg;
            }
        }

        public void SelectSize(string key)
        {
            Canvas.SetSizeKey(key);
            RefreshSizeStyles();
            SyncStyleSlotSize();
        }

        private void RefreshSizeStyles()
        {
            foreach (var kv in _sizeButtons)
            {
                bool active = kv.Key.Equals(Canvas.CurrentSizeKey, StringComparison.OrdinalIgnoreCase);
                kv.Value.BackColor = active ? _theme.SelectedBg : _theme.TopBarBg;
                kv.Value.ForeColor = active ? _theme.SelectedFg : _theme.ButtonFg;
                kv.Value.FlatAppearance.BorderSize = active ? 2 : 0;
                kv.Value.FlatAppearance.BorderColor = _theme.SelectedBorder;
                kv.Value.FlatAppearance.MouseOverBackColor = active ? _theme.SelectedBg : _theme.ButtonHoverBg;
                kv.Value.FlatAppearance.MouseDownBackColor = _theme.ButtonDownBg;
            }
        }

        public void SelectColor(string hex)
        {
            Canvas.SetColor(hex);
            RefreshColorStyles();
        }

        public void ApplyPickedColor(Color c)
        {
            string hex = ColorPickerHelper.FormatHex(c);
            bool inPalette = _colorButtons.ContainsKey(hex);
            if (!inPalette && _customSwatchBtn != null)
            {
                _customSwatchBtn.BackColor = c;
                _customSwatchBtn.Tag = hex;
                _customSwatchBtn.Enabled = true;
                _customSwatchBtn.Cursor = Cursors.Hand;
                BindHoverTip(_customSwatchBtn, "Custom color (" + hex + ")");
            }
            // Apply BEFORE caller copies text so UndoStack.Changed's image auto-copy doesn't overwrite HEX/RGB
            Canvas.SetColor(hex);
            RefreshColorStyles();
        }

        private void OnSwatchPaint(object sender, PaintEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            string hex = btn.Tag as string;

            // Empty reserved custom swatch slot stays cleanly invisible until the user picks a color
            if (btn == _customSwatchBtn && string.IsNullOrEmpty(hex))
            {
                g.Clear(_theme.TopBarBg);
                return;
            }

            bool active = !string.IsNullOrEmpty(hex) && hex.Equals(Canvas.CurrentColorHex, StringComparison.OrdinalIgnoreCase);

            var outer = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
            using (var bg = new SolidBrush(btn.BackColor))
            {
                g.FillRectangle(bg, outer);
            }

            if (active)
            {
                using (var p = new Pen(_theme.SelectedBorder, 2f))
                {
                    g.DrawRectangle(p, 1, 1, btn.Width - 3, btn.Height - 3);
                }
                // Crisp vector checkmark centered regardless of DPI / font metrics
                Color checkColor = ThemeManager.IsLightColor(btn.BackColor) ? Color.FromArgb(17, 24, 39) : Color.White;
                float w = btn.Width;
                float h = btn.Height;
                using (var cp = new Pen(checkColor, 2.2f)
                {
                    StartCap = System.Drawing.Drawing2D.LineCap.Round,
                    EndCap = System.Drawing.Drawing2D.LineCap.Round,
                    LineJoin = System.Drawing.Drawing2D.LineJoin.Round
                })
                {
                    g.DrawLines(cp, new[]
                    {
                        new PointF(w * 0.27f, h * 0.52f),
                        new PointF(w * 0.44f, h * 0.69f),
                        new PointF(w * 0.75f, h * 0.34f)
                    });
                }
            }
            else
            {
                using (var p = new Pen(_theme.Divider, 1f))
                {
                    g.DrawRectangle(p, outer);
                }
            }
        }

        private void OnEyedropperPaint(object sender, PaintEventArgs e)
        {
            var btn = sender as Button;
            if (btn == null) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(btn.BackColor);

            using (var border = new Pen(_theme.ButtonBorder, 1f))
            {
                g.DrawRectangle(border, 0, 0, btn.Width - 1, btn.Height - 1);
            }

            // Crisp diagonal vector eyedropper scaled to button box
            float s = Math.Min(btn.Width, btn.Height);
            g.TranslateTransform(s * 0.5f, s * 0.5f);
            g.RotateTransform(-45f);
            Color ink = _theme.ButtonFg;
            using (var pen = new Pen(ink, 1.5f)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round,
                LineJoin = System.Drawing.Drawing2D.LineJoin.Round
            })
            using (var fill = new SolidBrush(ink))
            {
                // Rubber bulb
                g.FillRectangle(fill, 2.2f, -2.5f, 4.4f, 5.0f);
                // Collar
                g.DrawLine(pen, 1.6f, -4.0f, 1.6f, 4.0f);
                // Glass barrel + tip pointing down-left
                g.DrawPolygon(pen, new[]
                {
                    new PointF(1.6f, -2.0f),
                    new PointF(-4.2f, -2.0f),
                    new PointF(-6.8f, 0f),
                    new PointF(-4.2f, 2.0f),
                    new PointF(1.6f, 2.0f)
                });
            }
            g.ResetTransform();
        }

        private void RefreshColorStyles()
        {
            foreach (var kv in _colorButtons)
            {
                kv.Value.Text = "";
                kv.Value.Invalidate();
            }
            if (_customSwatchBtn != null && _customSwatchBtn.Visible)
            {
                _customSwatchBtn.Text = "";
                _customSwatchBtn.Invalidate();
            }
        }

        private void PerformUndo()
        {
            if (Canvas.HasImage && Canvas.UndoStack.CanUndo) Canvas.UndoStack.Undo();
        }

        private void PerformRedo()
        {
            if (Canvas.HasImage && Canvas.UndoStack.CanRedo) Canvas.UndoStack.Redo();
        }

        private void OpenImageDialog()
        {
            using (var dlg = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif" })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        using (var bmp = new Bitmap(dlg.FileName))
                        {
                            Canvas.LoadImage(bmp, false);
                        }
                        string openedName = Path.GetFileName(dlg.FileName);
                        UpdateWindowTitle(openedName);
                        ShowToast("Opened " + openedName);
                    }
                    catch (Exception ex)
                    {
                        ShowToast("Open failed: " + ex.Message);
                    }
                }
            }
        }

        private void CopyToClipboard()
        {
            if (!Canvas.HasImage) return;
            if (Canvas.HasCropSelection) { ShowToast("Apply or cancel crop first (Enter / Esc)"); return; }
            bool ok;
            using (var img = Canvas.ExportImage())
            {
                ok = ClipboardHelper.CopyImage(img);
            }
            ShowToast(ok ? "Copied to clipboard" : "Clipboard busy — try again");
        }

        private void CopyAndSave()
        {
            if (!Canvas.HasImage) return;
            if (Canvas.HasCropSelection) { ShowToast("Apply or cancel crop first (Enter / Esc)"); return; }
            try
            {
                bool usedFallback;
                string warning;
                bool copyOk;
                string dir = AppConfig.EnsureSaveDirWithFallback(_settings.SaveFolder, out usedFallback, out warning);
                string file = Path.Combine(dir, AppConfig.MakeFilename(dir, null, _settings.FilenameFormat));
                using (var img = Canvas.ExportImage())
                {
                    copyOk = ClipboardHelper.CopyImage(img);
                    img.Save(file, ImageFormat.Png);
                }
                UpdateWindowTitle(Path.GetFileName(file));
                string msg;
                if (usedFallback)
                    msg = (copyOk ? warning : (warning + " (clipboard busy)")) + "  ·  Click to open folder";
                else if (copyOk)
                    msg = "Copied & saved  ·  " + file + "  (click to open)";
                else
                    msg = "Saved (clipboard busy)  ·  " + file + "  (click to open)";
                ShowToast(msg, 5000, file);
            }
            catch (Exception ex)
            {
                ShowToast("Save failed: " + ex.Message);
            }
        }

        private async Task GrabTextAsync()
        {
            if (!Canvas.HasImage) { ShowToast("Capture or open an image first"); return; }
            if (Canvas.HasCropSelection) { ShowToast("Apply or cancel crop first (Enter / Esc)"); return; }
            ShowToast("Scanning text offline…", 10000);
            Bitmap snapshot = Canvas.ExportImage();
            OcrResultData res;
            try
            {
                res = await SnipDogOcr.RecognizeAsync(snapshot);
            }
            finally
            {
                snapshot.Dispose();
            }

            if (!res.Success)
            {
                ShowToast("OCR error: " + res.ErrorMessage, 4000);
                return;
            }
            if (string.IsNullOrWhiteSpace(res.Text))
            {
                ShowToast("No readable text found (" + res.ElapsedMs + " ms)");
                return;
            }

            Clipboard.SetText(res.Text);
            ShowToast(string.Format("Copied {0} line(s) ({1} ms)", res.LineCount, res.ElapsedMs), 3500);
        }

        private void OpenSettings()
        {
            using (var dlg = new SettingsForm(_settings) { Icon = Icon })
            {
                dlg.CheckUpdatesRequested += async repo =>
                {
                    if (CheckUpdateRequested == null) return "Updater not wired";
                    var info = await CheckUpdateRequested(repo);
                    if (!string.IsNullOrEmpty(info.ErrorMessage)) return info.ErrorMessage;
                    if (info.UpdateAvailable)
                    {
                        SetAvailableUpdate(info);
                        return "Update available: " + info.TagName + " (click Update in the toolbar)";
                    }
                    return "You are on the latest version (v" + AppConfig.Version + ")";
                };

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _settings = dlg.ResultSettings.Clone();
                    RefreshShortcutHints();
                    ApplyTheme(ThemeManager.Resolve(_settings.Theme));
                    if (SettingsChanged != null) SettingsChanged(_settings.Clone());
                    ShowToast("Settings saved");
                }
            }
        }

        private void OnUpdateButtonClick()
        {
            if (_pendingUpdate == null) return;
            var res = MessageBox.Show(
                this,
                string.Format("Update SnipDog from v{0} to {1}?\n\nAsset: {2}\nSnipDog will download, swap in place, and restart.",
                    AppConfig.Version, _pendingUpdate.TagName, _pendingUpdate.AssetName ?? "release"),
                "SnipDog Auto-Update",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);
            if (res == DialogResult.Yes && ApplyUpdateRequested != null)
            {
                ApplyUpdateRequested(_pendingUpdate);
            }
        }

        public static bool MatchesShortcut(KeyEventArgs e, string configured)
        {
            if (string.IsNullOrWhiteSpace(configured)) return false;
            string[] parts = configured.Split('+');
            bool needCtrl = false, needAlt = false, needShift = false;
            string keyToken = null;
            foreach (var raw in parts)
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (t.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || t.Equals("Control", StringComparison.OrdinalIgnoreCase)) needCtrl = true;
                else if (t.Equals("Alt", StringComparison.OrdinalIgnoreCase)) needAlt = true;
                else if (t.Equals("Shift", StringComparison.OrdinalIgnoreCase)) needShift = true;
                else if (t.Equals("Win", StringComparison.OrdinalIgnoreCase) || t.Equals("Meta", StringComparison.OrdinalIgnoreCase)) continue;
                else keyToken = t;
            }
            if (keyToken == null) return false;
            if (e.Control != needCtrl || e.Alt != needAlt || e.Shift != needShift) return false;

            Keys parsed;
            if (keyToken.Length == 1 && keyToken[0] >= '0' && keyToken[0] <= '9')
                parsed = Keys.D0 + (keyToken[0] - '0');
            else if (!Enum.TryParse(keyToken, true, out parsed))
                return false;

            return e.KeyCode == parsed;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Canvas.IsEditingText)
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
            if (Canvas.HasCropSelection)
            {
                if (keyData == Keys.Enter || keyData == Keys.Return)
                {
                    ApplyCropWithFeedback();
                    return true;
                }
                if (keyData == Keys.Escape)
                {
                    Canvas.ClearCropSelection();
                    ExitCropMode();
                    return true;
                }
            }
            else if (_inCropMode && keyData == Keys.Escape)
            {
                ExitCropMode();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (ActiveControl is TextBox || Canvas.IsEditingText) return;

            if (Canvas.HasCropSelection)
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Return) { ApplyCropWithFeedback(); e.Handled = true; return; }
                if (e.KeyCode == Keys.Escape) { Canvas.ClearCropSelection(); e.Handled = true; return; }
            }

            if (MatchesShortcut(e, ShortcutText("grab_text"))) { var _ = GrabTextAsync(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("scroll_snip"))) { if (ScrollSnipRequested != null) ScrollSnipRequested(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("record_video"))) { if (RecordVideoRequested != null) RecordVideoRequested(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("color_picker"))) { if (ColorPickerRequested != null) ColorPickerRequested(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("new_snip"))) { if (NewSnipRequested != null) NewSnipRequested(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("open_image"))) { OpenImageDialog(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("copy"))) { CopyToClipboard(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("copy_save")) || (e.Control && e.KeyCode == Keys.Enter)) { CopyAndSave(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("undo"))) { PerformUndo(); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("redo"))) { PerformRedo(); e.Handled = true; return; }
            if (e.Control && !e.Alt && e.KeyCode == Keys.D0) { Canvas.FitToWindow(); e.Handled = true; return; }

            if (!Canvas.HasImage)
            {
                base.OnKeyDown(e);
                return;
            }

            if (MatchesShortcut(e, ShortcutText("tool_select"))) { SelectTool(SnipTool.Select); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_arrow"))) { SelectTool(SnipTool.Arrow); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_box"))) { SelectTool(SnipTool.Box); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_oval"))) { SelectTool(SnipTool.Oval); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_step"))) { SelectTool(SnipTool.Step); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_highlight"))) { SelectTool(SnipTool.Highlight); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_text"))) { SelectTool(SnipTool.Text); e.Handled = true; return; }
            if (MatchesShortcut(e, ShortcutText("tool_crop"))) { ToggleCropMode(); e.Handled = true; return; }

            if (!e.Control && !e.Alt && (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back))
            {
                Canvas.DeleteSelected();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            try
            {
                using (var bmp = new Bitmap(files[0]))
                {
                    Canvas.LoadImage(bmp, false);
                }
                string droppedName = Path.GetFileName(files[0]);
                UpdateWindowTitle(droppedName);
                ShowToast("Opened " + droppedName);
            }
            catch (Exception ex)
            {
                ShowToast("Could not open file: " + ex.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                Win32.TrimMemory();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toastTimer.Dispose();
                _toolTip.Dispose();
                if (_welcomeIconBox != null && _welcomeIconBox.Image != null)
                {
                    _welcomeIconBox.Image.Dispose();
                    _welcomeIconBox.Image = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
