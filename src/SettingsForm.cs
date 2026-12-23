using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CursorFlowApp
{
    public class SettingsForm : Form
    {
        private readonly Settings _settings;
        private readonly OverlayForm _overlay;
        private ThemePalette _p;
        private float _dpi = 1.0f;
        private bool _loading = false;

        private Label _lblTitle, _lblSub, _lblStatus, _lblActive;
        private PillToggle _tglEnabled;
        private PillTabs _tabs;
        private Panel[] _pages = new Panel[4];

        // Page 0: Appearance
        private RoundedCard _cardStyle, _cardColors;
        private Label _secStyle, _secColors;
        private Label _lStyle, _lSize, _vSize, _lOutline, _vOutline, _lColors, _lShadow, _lShadowOp, _vShadowOp;
        private PillSelector _selStyle;
        private PillSlider _slSize, _slOutline, _slShadowOp;
        private PillButton _btnFill, _btnOutline, _btnSwap;
        private PillToggle _tglShadow;

        // Page 1: Physics
        private RoundedCard _cardMotion, _cardEffects;
        private Label _secMotion, _secEffects;
        private Label _lTilt, _vTilt, _lMaxAng, _vMaxAng, _lStiff, _vStiff, _lDamp, _vDamp, _lSquish, _lFps, _vFps;
        private PillSlider _slTilt, _slMaxAng, _slStiff, _slDamp, _slFps;
        private PillToggle _tglSquish;

        // Page 2: Custom Cursor
        private RoundedCard _cardCustom, _cardHotspot;
        private Label _secCustom, _secHotspot;
        private Label _lSlot, _lFile, _vFile, _lHotX, _vHotX, _lHotY, _vHotY, _lCustomHint;
        private PillSelector _selSlot;
        private PillButton _btnChooseFile, _btnMouseX, _btnClearFile;
        private PillSlider _slHotX, _slHotY;

        // Page 3: System & Themes
        private RoundedCard _cardTheme, _cardBehavior;
        private Label _secTheme, _secBehavior;
        private Label _lTheme, _lLang, _lAutoHide, _lAutoHideSec, _vAutoHideSec, _lHideCapture, _lAutoPause, _lStartup;
        private PillSelector _selTheme, _selLang;
        private PillToggle _tglAutoHide, _tglHideCapture, _tglAutoPause, _tglStartup;
        private PillSlider _slAutoHideSec;
        private List<LanguageInfo> _languages = new List<LanguageInfo>();

        // Footer
        private PillButton _btnReset, _btnHide;

        public event Action LanguageOrThemeChanged;

        public SettingsForm(Settings settings, OverlayForm overlay)
        {
            _settings = settings;
            _overlay = overlay;
            _p = ThemePalette.ForMode(_settings.Theme);

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;

            using (Graphics g = CreateGraphics())
            {
                _dpi = Math.Max(1.0f, g.DpiX / 96f);
            }

            ClientSize = new Size(S(476), S(506));
            Font = UiFonts.Make(9.2f, FontStyle.Regular);

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "app.ico");
                if (File.Exists(icoPath)) Icon = new Icon(icoPath);
            }
            catch { }

            BuildUi();
            ApplyTheme();
            ApplyLocalization();
            LoadFromSettings();
        }

        private int S(int v) { return (int)Math.Round(v * _dpi); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDwmWindowChrome();
        }

        private void ApplyDwmWindowChrome()
        {
            if (!IsHandleCreated) return;
            try
            {
                int dark = _p.IsDark ? 1 : 0;
                Native.DwmSetWindowAttribute(Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
                int round = Native.DWMWCP_ROUND;
                Native.DwmSetWindowAttribute(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
                int captionColor = _p.WindowBg.R | (_p.WindowBg.G << 8) | (_p.WindowBg.B << 16);
                Native.DwmSetWindowAttribute(Handle, Native.DWMWA_CAPTION_COLOR, ref captionColor, 4);
            }
            catch { }
        }

        private void BuildUi()
        {
            // Compact Header
            _lblTitle = MakeLabel(20, 14, 14.2f, FontStyle.Bold);
            Controls.Add(_lblTitle);

            _lblStatus = MakeLabel(134, 21, 7.8f, FontStyle.Regular);
            Controls.Add(_lblStatus);

            _lblSub = MakeLabel(20, 41, 8.2f, FontStyle.Regular);
            Controls.Add(_lblSub);

            _lblActive = MakeLabel(334, 19, 8.8f, FontStyle.Regular);
            _lblActive.TextAlign = ContentAlignment.MiddleRight;
            _lblActive.AutoSize = false;
            _lblActive.Size = new Size(S(72), S(24));
            Controls.Add(_lblActive);

            _tglEnabled = new PillToggle();
            _tglEnabled.Location = new Point(S(412), S(19));
            _tglEnabled.Size = new Size(S(44), S(24));
            _tglEnabled.CheckedChanged += delegate
            {
                if (_loading) return;
                _overlay.SetEnabled(_tglEnabled.Checked);
            };
            Controls.Add(_tglEnabled);

            // Segmented Tabs
            _tabs = new PillTabs();
            _tabs.Font = UiFonts.Make(8.6f, FontStyle.Bold);
            _tabs.Location = new Point(S(20), S(68));
            _tabs.Size = new Size(S(436), S(36));
            _tabs.SelectedIndexChanged += delegate { SwitchPage(_tabs.SelectedIndex); };
            Controls.Add(_tabs);

            // 4 Pages (compact height 336)
            for (int i = 0; i < 4; i++)
            {
                Panel page = new Panel();
                page.Location = new Point(S(20), S(114));
                page.Size = new Size(S(436), S(336));
                page.Visible = (i == 0);
                _pages[i] = page;
                Controls.Add(page);
            }

            BuildAppearancePage(_pages[0]);
            BuildPhysicsPage(_pages[1]);
            BuildCustomPage(_pages[2]);
            BuildSystemPage(_pages[3]);

            // Footer
            _btnReset = new PillButton();
            _btnReset.Location = new Point(S(20), S(458));
            _btnReset.Size = new Size(S(124), S(34));
            _btnReset.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            _btnReset.Click += delegate { ResetDefaults(); };
            Controls.Add(_btnReset);

            _btnHide = new PillButton();
            _btnHide.IsPrimary = true;
            _btnHide.Location = new Point(S(306), S(458));
            _btnHide.Size = new Size(S(150), S(34));
            _btnHide.Font = UiFonts.Make(8.8f, FontStyle.Bold);
            _btnHide.Click += delegate { Hide(); };
            Controls.Add(_btnHide);
        }

        private void BuildAppearancePage(Panel page)
        {
            _cardStyle = MakeCard(0, 0, 436, 160);
            page.Controls.Add(_cardStyle);
            _secStyle = MakeSec(_cardStyle, 14, 11);

            _lStyle = MakeRowLabel(_cardStyle, 14, 41);
            _selStyle = new PillSelector();
            _selStyle.Location = new Point(S(162), S(35));
            _selStyle.Size = new Size(S(258), S(30));
            _selStyle.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            _selStyle.SelectedIndexChanged += delegate { ApplyUi(); };
            _cardStyle.Controls.Add(_selStyle);

            _lSize = MakeRowLabel(_cardStyle, 14, 81);
            _slSize = MakeSlider(_cardStyle, 162, 77, 196, 14, 52);
            _slSize.ValueChanged += delegate { ApplyUi(); };
            _vSize = MakeValLabel(_cardStyle, 362, 81);

            _lOutline = MakeRowLabel(_cardStyle, 14, 119);
            _slOutline = MakeSlider(_cardStyle, 162, 115, 196, 4, 35);
            _slOutline.ValueChanged += delegate { ApplyUi(); };
            _vOutline = MakeValLabel(_cardStyle, 362, 119);

            _cardColors = MakeCard(0, 170, 436, 158);
            page.Controls.Add(_cardColors);
            _secColors = MakeSec(_cardColors, 14, 11);

            _lColors = MakeRowLabel(_cardColors, 14, 41);
            _btnFill = new PillButton();
            _btnFill.Location = new Point(S(162), S(35));
            _btnFill.Size = new Size(S(102), S(30));
            _btnFill.Font = UiFonts.Make(8.6f, FontStyle.Regular);
            _btnFill.Click += delegate { OpenColorPopover(_btnFill, true); };
            _cardColors.Controls.Add(_btnFill);

            _btnOutline = new PillButton();
            _btnOutline.Location = new Point(S(270), S(35));
            _btnOutline.Size = new Size(S(102), S(30));
            _btnOutline.Font = UiFonts.Make(8.6f, FontStyle.Regular);
            _btnOutline.Click += delegate { OpenColorPopover(_btnOutline, false); };
            _cardColors.Controls.Add(_btnOutline);

            _btnSwap = new PillButton();
            _btnSwap.Text = "⇄";
            _btnSwap.Location = new Point(S(378), S(35));
            _btnSwap.Size = new Size(S(42), S(30));
            _btnSwap.Font = UiFonts.Make(10.0f, FontStyle.Regular);
            _btnSwap.Click += delegate
            {
                int tmp = _settings.FillColorArgb;
                _settings.FillColorArgb = _settings.OutlineColorArgb;
                _settings.OutlineColorArgb = tmp;
                UpdateSwatches();
                ApplyAndSave();
            };
            _cardColors.Controls.Add(_btnSwap);

            _lShadow = MakeRowLabel(_cardColors, 14, 82);
            _tglShadow = MakeToggle(_cardColors, 376, 78);
            _tglShadow.CheckedChanged += delegate { ApplyUi(); };

            _lShadowOp = MakeRowLabel(_cardColors, 14, 118);
            _slShadowOp = MakeSlider(_cardColors, 162, 114, 196, 0, 70);
            _slShadowOp.ValueChanged += delegate { ApplyUi(); };
            _vShadowOp = MakeValLabel(_cardColors, 362, 118);
        }

        private void BuildPhysicsPage(Panel page)
        {
            _cardMotion = MakeCard(0, 0, 436, 198);
            page.Controls.Add(_cardMotion);
            _secMotion = MakeSec(_cardMotion, 14, 11);

            _lTilt = MakeRowLabel(_cardMotion, 14, 41);
            _slTilt = MakeSlider(_cardMotion, 162, 37, 196, 0, 120);
            _slTilt.ValueChanged += delegate { ApplyUi(); };
            _vTilt = MakeValLabel(_cardMotion, 362, 41);

            _lMaxAng = MakeRowLabel(_cardMotion, 14, 79);
            _slMaxAng = MakeSlider(_cardMotion, 162, 75, 196, 0, 45);
            _slMaxAng.ValueChanged += delegate { ApplyUi(); };
            _vMaxAng = MakeValLabel(_cardMotion, 362, 79);

            _lStiff = MakeRowLabel(_cardMotion, 14, 117);
            _slStiff = MakeSlider(_cardMotion, 162, 113, 196, 60, 450);
            _slStiff.ValueChanged += delegate { ApplyUi(); };
            _vStiff = MakeValLabel(_cardMotion, 362, 117);

            _lDamp = MakeRowLabel(_cardMotion, 14, 155);
            _slDamp = MakeSlider(_cardMotion, 162, 151, 196, 8, 40);
            _slDamp.ValueChanged += delegate { ApplyUi(); };
            _vDamp = MakeValLabel(_cardMotion, 362, 155);

            _cardEffects = MakeCard(0, 208, 436, 120);
            page.Controls.Add(_cardEffects);
            _secEffects = MakeSec(_cardEffects, 14, 11);

            _lSquish = MakeRowLabel(_cardEffects, 14, 42);
            _tglSquish = MakeToggle(_cardEffects, 376, 38);
            _tglSquish.CheckedChanged += delegate { ApplyUi(); };

            _lFps = MakeRowLabel(_cardEffects, 14, 79);
            _slFps = MakeSlider(_cardEffects, 162, 75, 196, 60, 240);
            _slFps.ValueChanged += delegate { ApplyUi(); };
            _vFps = MakeValLabel(_cardEffects, 362, 79);
        }

        private void BuildCustomPage(Panel page)
        {
            _cardCustom = MakeCard(0, 0, 436, 174);
            page.Controls.Add(_cardCustom);
            _secCustom = MakeSec(_cardCustom, 14, 11);

            _lSlot = MakeRowLabel(_cardCustom, 14, 41);
            _selSlot = new PillSelector();
            _selSlot.Location = new Point(S(162), S(35));
            _selSlot.Size = new Size(S(258), S(30));
            _selSlot.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            _selSlot.SelectedIndexChanged += delegate { LoadCustomSlotUi(); };
            _cardCustom.Controls.Add(_selSlot);

            _lFile = MakeRowLabel(_cardCustom, 14, 81);
            _vFile = MakeRowLabel(_cardCustom, 162, 81);
            _vFile.AutoSize = false;
            _vFile.Size = new Size(S(258), S(22));

            _btnChooseFile = new PillButton();
            _btnChooseFile.IsPrimary = true;
            _btnChooseFile.Location = new Point(S(14), S(120));
            _btnChooseFile.Size = new Size(S(140), S(32));
            _btnChooseFile.Font = UiFonts.Make(8.6f, FontStyle.Bold);
            _btnChooseFile.Click += delegate { ChooseCustomFile(null); };
            _cardCustom.Controls.Add(_btnChooseFile);

            _btnMouseX = new PillButton();
            _btnMouseX.Text = "Mouse X / Cursors";
            _btnMouseX.Location = new Point(S(162), S(120));
            _btnMouseX.Size = new Size(S(154), S(32));
            _btnMouseX.Font = UiFonts.Make(8.4f, FontStyle.Regular);
            _btnMouseX.Click += delegate { ChooseFromMouseXOrSystem(); };
            _cardCustom.Controls.Add(_btnMouseX);

            _btnClearFile = new PillButton();
            _btnClearFile.Location = new Point(S(324), S(120));
            _btnClearFile.Size = new Size(S(96), S(32));
            _btnClearFile.Font = UiFonts.Make(8.6f, FontStyle.Regular);
            _btnClearFile.Click += delegate { ClearCustomFile(); };
            _cardCustom.Controls.Add(_btnClearFile);

            _cardHotspot = MakeCard(0, 184, 436, 144);
            page.Controls.Add(_cardHotspot);
            _secHotspot = MakeSec(_cardHotspot, 14, 11);

            _lHotX = MakeRowLabel(_cardHotspot, 14, 40);
            _slHotX = MakeSlider(_cardHotspot, 162, 36, 196, 0, 64);
            _slHotX.ValueChanged += delegate { ApplyCustomHotspot(); };
            _vHotX = MakeValLabel(_cardHotspot, 362, 40);

            _lHotY = MakeRowLabel(_cardHotspot, 14, 76);
            _slHotY = MakeSlider(_cardHotspot, 162, 72, 196, 0, 64);
            _slHotY.ValueChanged += delegate { ApplyCustomHotspot(); };
            _vHotY = MakeValLabel(_cardHotspot, 362, 76);

            _lCustomHint = MakeRowLabel(_cardHotspot, 14, 106);
            _lCustomHint.Font = UiFonts.Make(7.8f, FontStyle.Regular);
            _lCustomHint.AutoSize = false;
            _lCustomHint.Size = new Size(S(408), S(32));
        }

        private void BuildSystemPage(Panel page)
        {
            _cardTheme = MakeCard(0, 0, 436, 118);
            page.Controls.Add(_cardTheme);
            _secTheme = MakeSec(_cardTheme, 14, 11);

            _lTheme = MakeRowLabel(_cardTheme, 14, 41);
            _selTheme = new PillSelector();
            _selTheme.Location = new Point(S(172), S(35));
            _selTheme.Size = new Size(S(248), S(30));
            _selTheme.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            _selTheme.SelectedIndexChanged += delegate
            {
                if (_loading) return;
                _settings.Theme = (ThemeMode)_selTheme.SelectedIndex;
                _settings.Save();
                _p = ThemePalette.ForMode(_settings.Theme);
                ApplyTheme();
                ApplyDwmWindowChrome();
                if (LanguageOrThemeChanged != null) LanguageOrThemeChanged();
            };
            _cardTheme.Controls.Add(_selTheme);

            _lLang = MakeRowLabel(_cardTheme, 14, 79);
            _selLang = new PillSelector();
            _selLang.Location = new Point(S(172), S(73));
            _selLang.Size = new Size(S(248), S(30));
            _selLang.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            _selLang.SelectedIndexChanged += delegate
            {
                if (_loading) return;
                if (_selLang.SelectedIndex >= 0 && _selLang.SelectedIndex < _languages.Count)
                {
                    _settings.Language = _languages[_selLang.SelectedIndex].Code;
                    _settings.Save();
                    Loc.Load(_settings.Language);
                    ApplyLocalization();
                    UpdateLabels();
                    if (LanguageOrThemeChanged != null) LanguageOrThemeChanged();
                }
            };
            _cardTheme.Controls.Add(_selLang);

            _cardBehavior = MakeCard(0, 128, 436, 200);
            page.Controls.Add(_cardBehavior);
            _secBehavior = MakeSec(_cardBehavior, 14, 11);

            _lAutoHide = MakeRowLabel(_cardBehavior, 14, 40);
            _tglAutoHide = MakeToggle(_cardBehavior, 376, 36);
            _tglAutoHide.CheckedChanged += delegate { ApplyUi(); };

            _lAutoHideSec = MakeRowLabel(_cardBehavior, 14, 73);
            _slAutoHideSec = MakeSlider(_cardBehavior, 172, 69, 186, 1, 30);
            _slAutoHideSec.ValueChanged += delegate { ApplyUi(); };
            _vAutoHideSec = MakeValLabel(_cardBehavior, 362, 73);

            _lHideCapture = MakeRowLabel(_cardBehavior, 14, 107);
            _tglHideCapture = MakeToggle(_cardBehavior, 376, 103);
            _tglHideCapture.CheckedChanged += delegate { ApplyUi(); };

            _lAutoPause = MakeRowLabel(_cardBehavior, 14, 137);
            _tglAutoPause = MakeToggle(_cardBehavior, 376, 133);
            _tglAutoPause.CheckedChanged += delegate { ApplyUi(); };

            _lStartup = MakeRowLabel(_cardBehavior, 14, 167);
            _tglStartup = MakeToggle(_cardBehavior, 376, 163);
            _tglStartup.CheckedChanged += delegate
            {
                if (_loading) return;
                _settings.StartWithWindows = _tglStartup.Checked;
                Settings.SetStartupEnabled(_tglStartup.Checked);
            };
        }

        private void SwitchPage(int idx)
        {
            for (int i = 0; i < _pages.Length; i++)
                _pages[i].Visible = (i == idx);
        }

        private void ApplyTheme()
        {
            BackColor = _p.WindowBg;
            ForeColor = _p.TextPrimary;
            foreach (Panel pg in _pages) pg.BackColor = _p.WindowBg;

            ApplyPaletteRecursive(this, _p.WindowBg);

            _lblTitle.ForeColor = _p.TextPrimary;
            _lblSub.ForeColor = _p.TextSecondary;
            _lblStatus.ForeColor = _p.Accent;
            _lblActive.ForeColor = _p.TextPrimary;

            Label[] secs = new Label[] { _secStyle, _secColors, _secMotion, _secEffects, _secCustom, _secHotspot, _secTheme, _secBehavior };
            foreach (Label l in secs) l.ForeColor = _p.Accent;

            Label[] dims = new Label[] { _vSize, _vOutline, _vShadowOp, _vTilt, _vMaxAng, _vStiff, _vDamp, _vFps, _vFile, _vHotX, _vHotY, _lCustomHint, _vAutoHideSec };
            foreach (Label l in dims) l.ForeColor = _p.TextSecondary;

            UpdateSwatches();
            Invalidate(true);
        }

        private void ApplyPaletteRecursive(Control parent, Color surfaceBg)
        {
            foreach (Control c in parent.Controls)
            {
                Color childSurface = surfaceBg;
                if (c is RoundedCard)
                {
                    ((RoundedCard)c).Palette = _p;
                    childSurface = _p.CardBg;
                }
                else if (c is PillToggle) ((PillToggle)c).Palette = _p;
                else if (c is PillSlider) ((PillSlider)c).Palette = _p;
                else if (c is PillButton) ((PillButton)c).Palette = _p;
                else if (c is PillTabs) ((PillTabs)c).Palette = _p;
                else if (c is PillSelector) ((PillSelector)c).Palette = _p;
                else if (c is Label)
                {
                    c.BackColor = surfaceBg;
                    c.ForeColor = _p.TextPrimary;
                }

                if (c.HasChildren) ApplyPaletteRecursive(c, childSurface);
            }
        }

        private void ApplyLocalization()
        {
            Text = Loc.T("app.title") + " — " + Loc.T("app.tray.settings").TrimEnd('.');
            _lblTitle.Text = Loc.T("app.title");
            _lblStatus.Text = Loc.T("app.status");
            _lblSub.Text = Loc.T("app.subtitle");
            _lblActive.Text = Loc.T("app.enabled");

            _tabs.Items = new string[] { Loc.T("tab.appearance"), Loc.T("tab.physics"), Loc.T("tab.custom"), Loc.T("tab.system") };

            _secStyle.Text = Loc.T("sec.style");
            _secColors.Text = Loc.T("sec.colors");
            _secMotion.Text = Loc.T("sec.motion");
            _secEffects.Text = Loc.T("sec.effects");
            _secCustom.Text = Loc.T("sec.custom_cursor");
            _secHotspot.Text = Loc.T("sec.hotspot");
            _secTheme.Text = Loc.T("sec.theme");
            _secBehavior.Text = Loc.T("sec.behavior");

            _lStyle.Text = Loc.T("lbl.style");
            _lSize.Text = Loc.T("lbl.size");
            _lOutline.Text = Loc.T("lbl.outline");
            _lColors.Text = Loc.T("lbl.fill") + " / " + Loc.T("lbl.border");
            _btnFill.Text = Loc.T("lbl.fill");
            _btnOutline.Text = Loc.T("lbl.border");
            _lShadow.Text = Loc.T("lbl.shadow");
            _lShadowOp.Text = Loc.T("lbl.shadow_opacity");

            _lTilt.Text = Loc.T("lbl.tilt");
            _lMaxAng.Text = Loc.T("lbl.max_angle");
            _lStiff.Text = Loc.T("lbl.stiffness");
            _lDamp.Text = Loc.T("lbl.damping");
            _lSquish.Text = Loc.T("lbl.squish");
            _lFps.Text = Loc.T("lbl.fps");

            _lSlot.Text = Loc.T("lbl.custom_slot");
            _lFile.Text = Loc.T("lbl.custom_file");
            _btnChooseFile.Text = Loc.T("lbl.custom_choose");
            _btnClearFile.Text = Loc.T("lbl.custom_clear");
            _lHotX.Text = Loc.T("lbl.hotspot_x");
            _lHotY.Text = Loc.T("lbl.hotspot_y");
            _lCustomHint.Text = Loc.T("lbl.custom_hint");

            _lTheme.Text = Loc.T("lbl.theme");
            _lLang.Text = Loc.T("lbl.language");
            _lAutoHide.Text = Loc.T("lbl.autohide");
            _lAutoHideSec.Text = Loc.T("lbl.autohide_sec");
            _lHideCapture.Text = Loc.T("lbl.hide_capture");
            _lAutoPause.Text = Loc.T("lbl.autopause");
            _lStartup.Text = Loc.T("lbl.startup");

            _btnReset.Text = Loc.T("btn.reset");
            _btnHide.Text = Loc.T("btn.hide");

            bool prevLoad = _loading;
            _loading = true;
            _selStyle.Items = new string[] { Loc.T("style.minimal"), Loc.T("style.macos"), Loc.T("style.modern"), Loc.T("style.stealth") };
            _selStyle.SelectedIndex = (int)_settings.Style;
            _selSlot.Items = new string[] { Loc.T("preview.arrow"), Loc.T("preview.hand"), Loc.T("preview.ibeam") };
            _selTheme.Items = new string[] { Loc.T("theme.steampulse"), Loc.T("theme.dark"), Loc.T("theme.light"), Loc.T("theme.system") };
            _selTheme.SelectedIndex = (int)_settings.Theme;

            _languages = Loc.DiscoverLanguages();
            string[] langNames = new string[_languages.Count];
            int langIdx = 0;
            for (int i = 0; i < _languages.Count; i++)
            {
                langNames[i] = _languages[i].Name;
                if (string.Equals(_languages[i].Code, _settings.Language, StringComparison.OrdinalIgnoreCase))
                    langIdx = i;
            }
            _selLang.Items = langNames;
            _selLang.SelectedIndex = langIdx;
            _loading = prevLoad;

            LoadCustomSlotUi();
        }

        private void LoadFromSettings()
        {
            _loading = true;
            _tglEnabled.Checked = _settings.Enabled;
            _selStyle.SelectedIndex = (int)_settings.Style;
            _slSize.Value = _settings.Size;
            _slOutline.Value = _settings.OutlineWidth * 10f;
            _tglShadow.Checked = _settings.EnableShadow;
            _slShadowOp.Value = _settings.ShadowOpacity * 100f;

            _slTilt.Value = _settings.TiltStrength * 100f;
            _slMaxAng.Value = _settings.MaxAngle;
            _slStiff.Value = _settings.Stiffness;
            _slDamp.Value = _settings.Damping;
            _tglSquish.Checked = _settings.ClickSquish;
            _slFps.Value = _settings.EffectiveFps();

            _tglAutoHide.Checked = _settings.AutoHide;
            _slAutoHideSec.Value = _settings.AutoHideSeconds;
            _tglHideCapture.Checked = _settings.HideFromCapture;
            _tglAutoPause.Checked = _settings.AutoPauseGames;
            _tglStartup.Checked = _settings.StartWithWindows;

            UpdateSwatches();
            UpdateLabels();
            LoadCustomSlotUi();
            _loading = false;
        }

        private void ApplyUi()
        {
            if (_loading) return;
            if (_selStyle.SelectedIndex >= 0 && _selStyle.SelectedIndex <= 3)
                _settings.Style = (CursorStyle)_selStyle.SelectedIndex;
            _settings.Size = (float)Math.Round(_slSize.Value);
            _settings.OutlineWidth = (float)Math.Round(_slOutline.Value) / 10f;
            _settings.EnableShadow = _tglShadow.Checked;
            _settings.ShadowOpacity = (float)Math.Round(_slShadowOp.Value) / 100f;

            _settings.TiltStrength = (float)Math.Round(_slTilt.Value) / 100f;
            _settings.MaxAngle = (float)Math.Round(_slMaxAng.Value);
            _settings.Stiffness = (float)Math.Round(_slStiff.Value);
            _settings.Damping = (float)Math.Round(_slDamp.Value);
            _settings.ClickSquish = _tglSquish.Checked;
            _settings.TargetFps = (int)Math.Round(_slFps.Value);

            _settings.AutoHide = _tglAutoHide.Checked;
            _settings.AutoHideSeconds = (float)Math.Round(_slAutoHideSec.Value);
            _settings.HideFromCapture = _tglHideCapture.Checked;
            _settings.AutoPauseGames = _tglAutoPause.Checked;

            UpdateLabels();
            ApplyAndSave();
        }

        private void ApplyAndSave()
        {
            _settings.Save();
            _overlay.RefreshAppearance();
        }

        private void UpdateLabels()
        {
            _vSize.Text = ((int)Math.Round(_settings.Size)) + " " + Loc.T("unit.px");
            _vOutline.Text = _settings.OutlineWidth.ToString("0.0") + " " + Loc.T("unit.px");
            _vShadowOp.Text = ((int)Math.Round(_settings.ShadowOpacity * 100f)) + "%";
            _slShadowOp.Enabled = _settings.EnableShadow;

            _vTilt.Text = ((int)Math.Round(_settings.TiltStrength * 100f)) + "%";
            _vMaxAng.Text = ((int)Math.Round(_settings.MaxAngle)) + Loc.T("unit.deg");
            _vStiff.Text = ((int)Math.Round(_settings.Stiffness)).ToString();
            _vDamp.Text = ((int)Math.Round(_settings.Damping)).ToString();
            _vFps.Text = _settings.EffectiveFps() + " " + Loc.T("unit.hz");

            _vAutoHideSec.Text = ((int)Math.Round(_settings.AutoHideSeconds)) + " " + Loc.T("unit.sec");
            _slAutoHideSec.Enabled = _settings.AutoHide;
        }

        private void UpdateSwatches()
        {
            _btnFill.SwatchColor = Color.FromArgb(_settings.FillColorArgb);
            _btnOutline.SwatchColor = Color.FromArgb(_settings.OutlineColorArgb);
            _btnFill.Invalidate();
            _btnOutline.Invalidate();
        }

        private void OpenColorPopover(Control anchor, bool isFill)
        {
            Color current = Color.FromArgb(isFill ? _settings.FillColorArgb : _settings.OutlineColorArgb);
            ColorPickerPopup popup = new ColorPickerPopup(current, _p, _dpi);

            Point screenPt = anchor.PointToScreen(new Point(0, anchor.Height + S(6)));
            Screen scr = Screen.FromControl(this);
            if (screenPt.X + popup.Width > scr.WorkingArea.Right)
                screenPt.X = scr.WorkingArea.Right - popup.Width - S(8);
            if (screenPt.Y + popup.Height > scr.WorkingArea.Bottom)
                screenPt.Y = anchor.PointToScreen(Point.Empty).Y - popup.Height - S(6);

            popup.Location = screenPt;
            popup.ColorChanged += delegate(Color c)
            {
                if (isFill) _settings.FillColorArgb = c.ToArgb();
                else _settings.OutlineColorArgb = c.ToArgb();
                UpdateSwatches();
                ApplyAndSave();
            };
            popup.Show(this);
        }

        private CursorKind SelectedCustomSlot()
        {
            int idx = _selSlot.SelectedIndex;
            if (idx == 1) return CursorKind.Hand;
            if (idx == 2) return CursorKind.IBeam;
            return CursorKind.Arrow;
        }

        private void LoadCustomSlotUi()
        {
            bool prev = _loading;
            _loading = true;
            CursorKind k = SelectedCustomSlot();
            string path = _settings.GetCustomPath(k);
            _vFile.Text = string.IsNullOrEmpty(path) ? Loc.T("lbl.custom_none") : Path.GetFileName(path);
            Point hot = _settings.GetCustomHotspot(k);
            _slHotX.Value = Settings.Clamp(hot.X, 0, 64);
            _slHotY.Value = Settings.Clamp(hot.Y, 0, 64);
            _vHotX.Text = hot.X + " " + Loc.T("unit.px");
            _vHotY.Text = hot.Y + " " + Loc.T("unit.px");
            _loading = prev;
        }

        private void ChooseFromMouseXOrSystem()
        {
            string[] candidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\Mouse X"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steamapps\common\Crosshair X"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Mouse X"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors")
            };
            string initial = null;
            foreach (string dir in candidates)
            {
                if (Directory.Exists(dir)) { initial = dir; break; }
            }
            ChooseCustomFile(initial);
        }

        private void ChooseCustomFile(string initialDir)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "Cursor / Image / Animated (*.png;*.gif;*.ani;*.ico;*.cur)|*.png;*.gif;*.ani;*.ico;*.cur|Animated (*.gif;*.ani)|*.gif;*.ani|All files (*.*)|*.*";
                if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
                    ofd.InitialDirectory = initialDir;
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    int hx, hy;
                    bool isAnim;
                    if (!CursorRenderer.TryValidateCustomFile(ofd.FileName, out hx, out hy, out isAnim))
                    {
                        MessageBox.Show(this, "Не удалось загрузить файл курсора. Поддерживаются PNG, GIF, ANI, ICO и CUR.", "CursorFlow", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    CursorKind k = SelectedCustomSlot();
                    _settings.SetCustomPath(k, ofd.FileName);
                    if (hx >= 0 && hy >= 0)
                    {
                        _settings.SetCustomHotspot(k, (int)Settings.Clamp(hx, 0, 64), (int)Settings.Clamp(hy, 0, 64));
                    }
                    LoadCustomSlotUi();
                    ApplyAndSave();
                }
            }
        }

        private void ClearCustomFile()
        {
            CursorKind k = SelectedCustomSlot();
            _settings.SetCustomPath(k, "");
            CursorRenderer.ClearCustomCache();
            LoadCustomSlotUi();
            ApplyAndSave();
        }

        private void ApplyCustomHotspot()
        {
            if (_loading) return;
            CursorKind k = SelectedCustomSlot();
            int hx = (int)Math.Round(_slHotX.Value);
            int hy = (int)Math.Round(_slHotY.Value);
            _settings.SetCustomHotspot(k, hx, hy);
            _vHotX.Text = hx + " " + Loc.T("unit.px");
            _vHotY.Text = hy + " " + Loc.T("unit.px");
            ApplyAndSave();
        }

        private void ResetDefaults()
        {
            Settings def = new Settings();
            _settings.Style = def.Style;
            _settings.Size = def.Size;
            _settings.OutlineWidth = def.OutlineWidth;
            _settings.FillColorArgb = def.FillColorArgb;
            _settings.OutlineColorArgb = def.OutlineColorArgb;
            _settings.EnableShadow = def.EnableShadow;
            _settings.ShadowOpacity = def.ShadowOpacity;
            _settings.TiltStrength = def.TiltStrength;
            _settings.MaxAngle = def.MaxAngle;
            _settings.Stiffness = def.Stiffness;
            _settings.Damping = def.Damping;
            _settings.ClickSquish = def.ClickSquish;
            _settings.TargetFps = def.TargetFps;
            _settings.AutoHide = def.AutoHide;
            _settings.AutoHideSeconds = def.AutoHideSeconds;
            _settings.HideFromCapture = def.HideFromCapture;
            _settings.AutoPauseGames = def.AutoPauseGames;
            _settings.CustomArrowPath = "";
            _settings.CustomHandPath = "";
            _settings.CustomIBeamPath = "";
            CursorRenderer.ClearCustomCache();
            LoadFromSettings();
            ApplyAndSave();
        }

        public void SyncEnabled(bool enabled)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<bool>(SyncEnabled), enabled);
                return;
            }
            _loading = true;
            _tglEnabled.Checked = enabled;
            _loading = false;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        private RoundedCard MakeCard(int x, int y, int w, int h)
        {
            RoundedCard c = new RoundedCard();
            c.Radius = S(13);
            c.Location = new Point(S(x), S(y));
            c.Size = new Size(S(w), S(h));
            return c;
        }

        private Label MakeSec(Control parent, int x, int y)
        {
            Label l = new Label();
            l.Font = UiFonts.Make(7.6f, FontStyle.Bold);
            l.Location = new Point(S(x), S(y));
            l.AutoSize = true;
            l.UseMnemonic = false;
            parent.Controls.Add(l);
            return l;
        }

        private Label MakeLabel(int x, int y, float size, FontStyle style)
        {
            Label l = new Label();
            l.Font = UiFonts.Make(size, style);
            l.Location = new Point(S(x), S(y));
            l.AutoSize = true;
            return l;
        }

        private Label MakeRowLabel(Control parent, int x, int y)
        {
            Label l = new Label();
            l.Font = UiFonts.Make(8.8f, FontStyle.Regular);
            l.Location = new Point(S(x), S(y));
            l.AutoSize = true;
            l.UseMnemonic = false;
            parent.Controls.Add(l);
            return l;
        }

        private Label MakeValLabel(Control parent, int x, int y)
        {
            Label l = new Label();
            l.Font = UiFonts.Make(8.4f, FontStyle.Bold);
            l.Location = new Point(S(x), S(y));
            l.AutoSize = false;
            l.Size = new Size(S(58), S(20));
            l.TextAlign = ContentAlignment.MiddleRight;
            parent.Controls.Add(l);
            return l;
        }

        private PillSlider MakeSlider(Control parent, int x, int y, int w, float min, float max)
        {
            PillSlider sl = new PillSlider();
            sl.Location = new Point(S(x), S(y));
            sl.Size = new Size(S(w), S(24));
            sl.Minimum = min;
            sl.Maximum = max;
            parent.Controls.Add(sl);
            return sl;
        }

        private PillToggle MakeToggle(Control parent, int x, int y)
        {
            PillToggle t = new PillToggle();
            t.Location = new Point(S(x), S(y));
            t.Size = new Size(S(44), S(24));
            parent.Controls.Add(t);
            return t;
        }
    }
}
