#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Forms;
using DJGopMixer.Audio;
using DJGopMixer.Controls;
using DJGopMixer.Models;

namespace DJGopMixer.Forms
{
    public class MainForm : Form
    {
        private readonly AudioEngine _engine = new();
        private readonly Panel _surfacePanel;
        private readonly FlowLayoutPanel _toolbar;
        private readonly FlowLayoutPanel _busBar;
        private readonly FlowLayoutPanel _xfBar;
        private readonly Panel _statusBar;
        private readonly FlowLayoutPanel _studioMixBar;
        private readonly FlowLayoutPanel _compactRowPanel;
        private readonly TableLayoutPanel _inputsGrid;
        private readonly TableLayoutPanel _outputsGrid;
        private bool _isCompact;
        private bool _isInitialized;
        private int _compactFilterMode; // 0=Toate, 1=Iesiri, 2=Intrari
        private readonly Button _btnCompactFilter;
        private readonly Button _btnCompactRefresh;

        // Integrated Studio Auto-Mix controls (moved from Poza 2)
        private readonly Label _lblSmLeft;
        private readonly Label _lblSmRight;
        private readonly Button _btnSmXfToggle;
        private readonly Button _btnSmCenter;
        private readonly ComboBox _cmbSmAutoMix;
        private readonly ComboBox _cmbSmCurve;
        private readonly Button _btnSmMixBpm;
        private readonly Button _btnSmSyncBpm;
        private readonly ComboBox _cmbSmFadeIn;
        private readonly ComboBox _cmbSmFadeOut;
        private readonly Button _btnSmCancel;
        private readonly Label _lblSmInfo;
        private readonly StudioCrossfader _smSlider;
        private bool _updatingSmUi;

        public event Action? RequestDockBack;
        public event Action? ColorsChanged;
        public event Action<bool>? StudioCrossfaderEnabledChanged;
        public event Action? StudioCrossfaderCenterRequested;
        public event Action<int>? StudioAutoMixSecondsChanged;
        public event Action<string>? StudioCrossfaderCurveChanged;
        public event Action? StudioMixBpmToggled;
        public event Action? StudioSyncBpmRequested;
        public event Action<double>? StudioFadeInChanged;
        public event Action<double>? StudioFadeOutChanged;
        public event Action? StudioCancelMixRequested;
        private readonly Button _btnShowUnplugged;
        private readonly Button _btnGlowToggle;
        private readonly ComboBox _cmbTheme;
        private readonly ComboBox _cmbVuStyle;
        private readonly Button _btnResetOrder;
        private readonly ComboBox _cmbMainOut;
        private readonly ComboBox _cmbCueOut;
        private readonly Button _btnClearPfl;
        private bool _updatingBusCombos;

        // Crossfader Universal controls
        private readonly ComboBox _cmbXfA;
        private readonly ComboBox _cmbXfB;
        private readonly StudioCrossfader _xfSlider;
        private readonly Label _lblXfPctA;
        private readonly Label _lblXfPctB;
        private readonly ComboBox _cmbXfDur;
        private readonly Button _btnXfAuto;
        private readonly Button _btnXfMaster;
        private readonly Button _btnXfAutoPfl;
        private readonly Label _lblXfSameCardLed;
        private bool _updatingXfCombos;
        private bool _autoFadeRunning;
        private float _autoFadeStart;
        private float _autoFadeTarget;
        private DateTime _autoFadeStartUtc;
        private double _autoFadeDurationSec = 10.0;
        private int _blinkTickCounter;
        private bool _blinkPhase;
        private readonly Label _lblStatus;
        private readonly Label _lblOutHdr;
        private readonly Label _lblMicTalk;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly SplitContainer _split;

        private readonly List<InputChannelStrip> _inputStrips = new();
        private readonly List<OutputChannelStrip> _outputStrips = new();
        private bool _lastMicTalking;

        // System Tray & Windows Auto-Start
        private const string StartupRegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupAppName = "DJ_GOP_Ovidiu_Mixer_Digital_Profesional";
        private readonly bool _startMinimized;
        private readonly NotifyIcon _trayIcon;
        private readonly Button _btnStartWin;
        private readonly Button _btnTrayToggle;
        private readonly ToolStripMenuItem _miTrayStartup;
        private readonly ToolStripMenuItem _miTrayMinimize;
        private bool _forceExit;
        private bool _trayHintShown;

        // Embedded-in-Studio & Auto-Mix Sync
        private readonly bool _embeddedInStudio;
        private bool _syncWithStudio;
        private bool _updatingFromHost;
        private readonly Button _btnSyncStudio;
        public event Action<float>? ExternalCrossfaderChanged;

        // Win32 dragging & 8-edge resizing
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int WM_NCHITTEST = 0x84;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public MainForm(bool startMinimized = false, bool embeddedInStudio = false)
        {
            _startMinimized = startMinimized;
            _embeddedInStudio = embeddedInStudio;
            _syncWithStudio = embeddedInStudio;
            Text = "DJ GOP Ovidiu Mixer Digital Profesional";
            AutoScaleMode = AutoScaleMode.None;
            Size = new Size(1380, 820);
            MinimumSize = new Size(760, 500);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(7, 11, 20);
            ForeColor = Color.White;
            DoubleBuffered = true;
            Padding = new Padding(2); // subtle resize border

            // Title Bar
            var titleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.FromArgb(17, 22, 39),
                Padding = new Padding(10, 0, 4, 0)
            };
            titleBar.MouseDown += DragWindow;
            titleBar.DoubleClick += (s, e) => ToggleMaximize();

            var lblTitle = new Label
            {
                Text = "DJ GOP Ovidiu Mixer Digital Profesional",
                AutoSize = true,
                Location = new Point(12, 4),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248)
            };
            lblTitle.MouseDown += DragWindow;

            var lblCredit = new Label
            {
                Text = "Creat și dezvoltat de GOP Ovidiu • Decembrie 2026 • Nativ Windows v5.5 (Integrat în Studio)",
                AutoSize = true,
                Location = new Point(14, 24),
                Font = new Font("Segoe UI", 7.2f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            lblCredit.MouseDown += DragWindow;

            var winBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = _embeddedInStudio ? 245 : 120,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 7, 2, 0)
            };

            var btnClose = MakeWinBtn("X", Color.FromArgb(185, 28, 28));
            btnClose.Click += (s, e) =>
            {
                if (_embeddedInStudio) RequestDockBack?.Invoke();
                else Close();
            };
            var btnMax = MakeWinBtn("[]", Color.FromArgb(30, 41, 59));
            btnMax.Click += (s, e) => ToggleMaximize();
            var btnMin = MakeWinBtn("_", Color.FromArgb(30, 41, 59));
            btnMin.Click += (s, e) =>
            {
                if (_engine.Settings.MinimizeToTray) HideToTray();
                else WindowState = FormWindowState.Minimized;
            };

            if (_embeddedInStudio)
            {
                var btnDock = new Button
                {
                    Text = "↙ Înapoi în consolă",
                    Size = new Size(118, 24),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(14, 116, 144),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                    Margin = new Padding(2, 0, 6, 0)
                };
                btnDock.Click += (s, e) => RequestDockBack?.Invoke();
                winBtns.Controls.AddRange(new Control[] { btnClose, btnMax, btnMin, btnDock });
            }
            else
            {
                winBtns.Controls.AddRange(new Control[] { btnClose, btnMax, btnMin });
            }
            titleBar.Controls.AddRange(new Control[] { lblTitle, lblCredit, winBtns });

            // Toolbar
            _toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(17, 22, 39),
                Padding = new Padding(8, 4, 8, 3),
                WrapContents = true
            };

            _btnShowUnplugged = MakeToolBtn("", 155);
            StyleUnpluggedBtn();
            _btnShowUnplugged.Click += (s, e) =>
            {
                _engine.Settings.ShowUnplugged = !_engine.Settings.ShowUnplugged;
                _engine.SaveSettings();
                StyleUnpluggedBtn();
                ReloadMixer();
            };

            var btnRefresh = MakeToolBtn("Reincarca", 82);
            btnRefresh.Click += (s, e) => ReloadMixer();

            var btnEqMenu = MakeToolBtn("EQ 10 Benzi", 90);
            btnEqMenu.BackColor = Color.FromArgb(15, 118, 110);
            btnEqMenu.Click += (s, e) => ShowEqSelectorMenu(btnEqMenu);

            var btnWinRec = MakeToolBtn("Sunet Windows", 105);
            btnWinRec.Click += (s, e) => { try { System.Diagnostics.Process.Start("control", "mmsys.cpl,,0"); } catch { } };

            _btnGlowToggle = MakeToolBtn("", 92);
            StyleGlowBtn();
            _btnGlowToggle.Click += (s, e) =>
            {
                _engine.Settings.ReactiveBorderGlow = !_engine.Settings.ReactiveBorderGlow;
                _engine.SaveSettings();
                StyleGlowBtn();
                ApplyCurrentTheme();
            };

            _cmbTheme = new ComboBox
            {
                Width = 148,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                Margin = new Padding(0, 3, 8, 0)
            };
            foreach (var t in MixerThemes.All) _cmbTheme.Items.Add(t.Name);
            _cmbTheme.SelectedIndex = Math.Clamp(_engine.Settings.ColorThemeIndex, 0, MixerThemes.All.Length - 1);
            _cmbTheme.SelectedIndexChanged += (s, e) =>
            {
                _engine.Settings.ColorThemeIndex = _cmbTheme.SelectedIndex;
                _engine.SaveSettings();
                ApplyCurrentTheme();
                ColorsChanged?.Invoke();
            };

            _cmbVuStyle = new ComboBox
            {
                Width = 155,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(103, 232, 249),
                Font = new Font("Segoe UI", 7.4f, FontStyle.Bold),
                Margin = new Padding(0, 3, 6, 0)
            };
            foreach (var vName in VuMeterStyles.Names) _cmbVuStyle.Items.Add(vName);
            _cmbVuStyle.SelectedIndex = Math.Clamp(_engine.Settings.VuMeterStyleIndex, 0, VuMeterStyles.Names.Length - 1);
            _cmbVuStyle.SelectedIndexChanged += (s, e) =>
            {
                _engine.Settings.VuMeterStyleIndex = _cmbVuStyle.SelectedIndex;
                _engine.SaveSettings();
                foreach (var st in _outputStrips) st.SetVuStyle(_cmbVuStyle.SelectedIndex);
                foreach (var st in _inputStrips) st.SetVuStyle(_cmbVuStyle.SelectedIndex);
            };

            _btnResetOrder = MakeToolBtn("Ordine: Initiala", 104);
            _btnResetOrder.Click += (s, e) =>
            {
                _engine.Settings.OutputOrder.Clear();
                _engine.Settings.InputOrder.Clear();
                _engine.SaveSettings();
                UpdateResetOrderBtn();
                ReloadMixer();
            };

            var cmbThresh = new ComboBox
            {
                Width = 72,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(253, 224, 71),
                Font = new Font("Segoe UI", 7.6f),
                Margin = new Padding(0, 3, 6, 0)
            };
            cmbThresh.Items.AddRange(new object[] { "Sensibil", "Normal", "Mediu", "Tare" });
            cmbThresh.SelectedIndex = 1;
            cmbThresh.SelectedIndexChanged += (s, e) =>
            {
                float[] vals = { 0.04f, 0.08f, 0.15f, 0.25f };
                _engine.Settings.DuckingMicThreshold = vals[cmbThresh.SelectedIndex];
                _engine.SaveSettings();
            };

            _lblMicTalk = new Label
            {
                Text = "MIC: LINISTE",
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0),
                Font = new Font("Consolas", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            _toolbar.Controls.AddRange(new Control[]
            {
                _btnShowUnplugged, btnRefresh, btnEqMenu, btnWinRec, _btnGlowToggle, _cmbTheme, _cmbVuStyle, _btnResetOrder, cmbThresh, _lblMicTalk
            });

            // Second toolbar: MASTER (Main Output) & CASTI (PFL/CUE) selectors
            _busBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(12, 16, 28),
                Padding = new Padding(8, 3, 8, 3),
                WrapContents = true
            };

            var lblMain = new Label
            {
                Text = "MASTER (Principala):",
                AutoSize = true,
                Padding = new Padding(0, 5, 4, 0),
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                ForeColor = Color.FromArgb(250, 204, 21)
            };
            _cmbMainOut = new ComboBox
            {
                Width = 230,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Margin = new Padding(0, 2, 14, 0)
            };
            _cmbMainOut.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingBusCombos) return;
                var item = _cmbMainOut.SelectedItem as DeviceComboItem;
                string? id = item?.Id;
                if (id != null && id == _engine.Settings.CueDeviceId)
                {
                    MessageBox.Show(this, "Această placă este selectată pentru CĂȘTI. Alege plăci diferite pentru MASTER și CĂȘTI.", "Conflict plăci", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    PopulateBusCombos();
                    return;
                }
                _engine.SetMainOutputDevice(id);
                RefreshAllBusRoleBadges();
            };

            var lblCue = new Label
            {
                Text = "CASTI (PFL / CUE):",
                AutoSize = true,
                Padding = new Padding(0, 5, 4, 0),
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                ForeColor = Color.FromArgb(244, 114, 182)
            };
            _cmbCueOut = new ComboBox
            {
                Width = 230,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Margin = new Padding(0, 2, 10, 0)
            };
            _cmbCueOut.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingBusCombos) return;
                var item = _cmbCueOut.SelectedItem as DeviceComboItem;
                string? id = item?.Id;
                if (id != null && id == _engine.Settings.MainOutputDeviceId)
                {
                    MessageBox.Show(this, "Această placă este selectată ca IEȘIRE PRINCIPALĂ (MASTER). Alege o placă diferită pentru CĂȘTI.", "Conflict plăci", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    PopulateBusCombos();
                    return;
                }
                _engine.SetCueDevice(id);
                RefreshAllBusRoleBadges();
            };

            _btnClearPfl = MakeToolBtn("PFL: OPRIT", 105);
            _btnClearPfl.Click += (s, e) =>
            {
                _engine.ClearAllPfl();
                RefreshAllBusRoleBadges();
            };

            _btnStartWin = MakeToolBtn("", 118);
            _btnStartWin.Margin = new Padding(12, 1, 5, 0);
            _btnStartWin.Click += (s, e) => ToggleStartWithWindows();
            new ToolTip().SetToolTip(_btnStartWin, "Pornește automat mixerul odată cu Windows-ul");

            _btnTrayToggle = MakeToolBtn("", 96);
            _btnTrayToggle.Click += (s, e) => ToggleMinimizeToTray();
            new ToolTip().SetToolTip(_btnTrayToggle, "Când apeși _ sau X, ascunde mixerul în System Tray lângă ceas");

            _btnSyncStudio = MakeToolBtn("Sync Studio: ON", 112);
            _btnSyncStudio.BackColor = Color.FromArgb(22, 101, 52);
            _btnSyncStudio.Visible = _embeddedInStudio;
            _btnSyncStudio.Click += (s, e) =>
            {
                _syncWithStudio = !_syncWithStudio;
                _btnSyncStudio.Text = _syncWithStudio ? "Sync Studio: ON" : "Sync Studio: OFF";
                _btnSyncStudio.BackColor = _syncWithStudio ? Color.FromArgb(22, 101, 52) : Color.FromArgb(30, 41, 59);
            };
            new ToolTip().SetToolTip(_btnSyncStudio, "Sincronizează crossfader-ul mixerului cu Auto-Mix / Crossfader din Studio");

            if (_embeddedInStudio)
            {
                _btnStartWin.Visible = false;
                _btnTrayToggle.Visible = false;
            }

            _busBar.Controls.AddRange(new Control[] { lblMain, _cmbMainOut, lblCue, _cmbCueOut, _btnClearPfl, _btnStartWin, _btnTrayToggle, _btnSyncStudio });

            // Initialize System Tray Icon & Context Menu
            var trayMenu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Deschide Mixerul") { Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            miOpen.Click += (s, e) => RestoreFromTray();
            _miTrayStartup = new ToolStripMenuItem("Pornire automată cu Windows");
            _miTrayStartup.Click += (s, e) => ToggleStartWithWindows();
            _miTrayMinimize = new ToolStripMenuItem("Minimizare în Tray (lângă ceas)");
            _miTrayMinimize.Click += (s, e) => ToggleMinimizeToTray();
            var miExit = new ToolStripMenuItem("Ieșire completă");
            miExit.Click += (s, e) => { _forceExit = true; Close(); };
            trayMenu.Items.AddRange(new ToolStripItem[]
            {
                miOpen,
                new ToolStripSeparator(),
                _miTrayStartup,
                _miTrayMinimize,
                new ToolStripSeparator(),
                miExit
            });

            _trayIcon = new NotifyIcon
            {
                Text = "DJ GOP Ovidiu Mixer Digital Profesional",
                Icon = CreateTrayIcon(),
                ContextMenuStrip = trayMenu,
                Visible = !_embeddedInStudio
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();

            // Sync saved startup state with actual Windows Registry
            _engine.Settings.StartWithWindows = IsStartupEnabledInRegistry();
            StyleStartupAndTrayButtons();

            // Third toolbar: Universal Crossfader (Manual + Auto-Fade 5-30s)
            _xfBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(15, 21, 34),
                Padding = new Padding(8, 4, 8, 3),
                WrapContents = true
            };

            var lblA = new Label
            {
                Text = "A:",
                AutoSize = true,
                Padding = new Padding(0, 5, 2, 0),
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248)
            };
            _cmbXfA = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.3f, FontStyle.Bold),
                Margin = new Padding(0, 2, 4, 0)
            };
            _cmbXfA.SelectedIndexChanged += (s, e) => { if (!_updatingXfCombos) OnCrossfaderSourceChanged(); };

            _lblXfPctA = new Label
            {
                Text = "100%",
                Width = 34,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Consolas", 7.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                Margin = new Padding(0, 1, 2, 0)
            };

            _xfSlider = new StudioCrossfader { Width = 150, Height = 24, Value = 0f, Margin = new Padding(0, 1, 0, 0) };
            _xfSlider.UserInteractionStarted += (s, e) => CancelAutoFade();
            _xfSlider.ValueChanged += (s, v) => ApplyCrossfaderUiAndAudio();

            _lblXfPctB = new Label
            {
                Text = "0%",
                Width = 32,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Consolas", 7.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 146, 60),
                Margin = new Padding(2, 1, 4, 0)
            };

            var lblB = new Label
            {
                Text = "B:",
                AutoSize = true,
                Padding = new Padding(0, 5, 2, 0),
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 146, 60)
            };
            _cmbXfB = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.3f, FontStyle.Bold),
                Margin = new Padding(0, 2, 4, 0)
            };
            _cmbXfB.SelectedIndexChanged += (s, e) => { if (!_updatingXfCombos) OnCrossfaderSourceChanged(); };

            var btnXfRefresh = MakeToolBtn("R", 24);
            btnXfRefresh.Click += (s, e) => PopulateCrossfaderSources();
            new ToolTip().SetToolTip(btnXfRefresh, "Actualizează lista de aplicații/playere deschise");

            _cmbXfDur = new ComboBox
            {
                Width = 50,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(253, 224, 71),
                Font = new Font("Consolas", 7.4f, FontStyle.Bold),
                Margin = new Padding(2, 2, 4, 0)
            };
            int[] durs = { 5, 10, 15, 20, 25, 30 };
            foreach (int d in durs) _cmbXfDur.Items.Add($"{d}s");
            int dIdx = Array.IndexOf(durs, _engine.Settings.CrossfaderDurationSec);
            _cmbXfDur.SelectedIndex = dIdx >= 0 ? dIdx : 1;
            _cmbXfDur.SelectedIndexChanged += (s, e) =>
            {
                if (_cmbXfDur.SelectedIndex >= 0)
                {
                    _engine.Settings.CrossfaderDurationSec = durs[_cmbXfDur.SelectedIndex];
                    _engine.SaveSettings();
                }
            };

            _btnXfAuto = MakeToolBtn("AUTO A->B", 78);
            _btnXfAuto.BackColor = Color.FromArgb(14, 116, 144);
            _btnXfAuto.Click += (s, e) => ToggleAutoFade();

            _btnXfMaster = MakeToolBtn("", 98);
            StyleXfMasterBtn();
            _btnXfMaster.Click += (s, e) =>
            {
                _engine.Settings.CrossfaderSendToMaster = !_engine.Settings.CrossfaderSendToMaster;
                _engine.SaveSettings();
                StyleXfMasterBtn();
                ApplyCrossfaderUiAndAudio();
            };

            _lblXfSameCardLed = new Label
            {
                Text = "●",
                AutoSize = true,
                Padding = new Padding(2, 3, 2, 0),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Visible = false
            };

            _btnXfAutoPfl = MakeToolBtn("", 130);
            StyleXfAutoPflBtn(false);
            _btnXfAutoPfl.Click += (s, e) =>
            {
                _engine.Settings.CrossfaderAutoStopPfl = !_engine.Settings.CrossfaderAutoStopPfl;
                _engine.SaveSettings();
                StyleXfAutoPflBtn(false);
            };
            new ToolTip().SetToolTip(_btnXfAutoPfl, "Oprește PFL la finalul Auto-Fade: AUTO sau MANUAL.\nLicăre când A și B sunt pe aceeași placă de sunet!");

            _xfBar.Controls.AddRange(new Control[]
            {
                lblA, _cmbXfA, _lblXfPctA, _xfSlider, _lblXfPctB, lblB, _cmbXfB,
                btnXfRefresh, _cmbXfDur, _btnXfAuto, _btnXfMaster, _lblXfSameCardLed, _btnXfAutoPfl
            });

            EnableAutoDropDownWidth(_cmbMainOut, 380);
            EnableAutoDropDownWidth(_cmbCueOut, 380);
            EnableAutoDropDownWidth(_cmbXfA, 420);
            EnableAutoDropDownWidth(_cmbXfB, 420);
            EnableAutoDropDownWidth(_cmbTheme, 220);
            EnableAutoDropDownWidth(_cmbVuStyle, 280);

            // Studio Auto-Mix & Crossfader bar (replaces Poza 2; visible in BOTH compact & full mode)
            _studioMixBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.FromArgb(17, 22, 39),
                Padding = new Padding(4, 3, 4, 2),
                WrapContents = true,
                Visible = _embeddedInStudio
            };

            _lblSmLeft = new Label
            {
                Text = "P1 100%",
                AutoSize = true,
                Padding = new Padding(0, 4, 2, 0),
                Font = new Font("Consolas", 7.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(103, 232, 249)
            };
            _smSlider = new StudioCrossfader { Width = 120, Height = 20, Value = 0.5f, Margin = new Padding(1, 1, 1, 0) };
            _smSlider.SetColors(Color.FromArgb(34, 211, 238), Color.FromArgb(251, 146, 60));
            _smSlider.UserInteractionStarted += (s, e) => CancelAutoFade();
            _smSlider.ValueChanged += (s, v) =>
            {
                if (_updatingSmUi) return;
                _xfSlider.Value = v;
                ApplyCrossfaderUiAndAudio();
            };
            _lblSmRight = new Label
            {
                Text = "100% P2",
                AutoSize = true,
                Padding = new Padding(2, 4, 4, 0),
                Font = new Font("Consolas", 7.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(253, 186, 116)
            };

            _btnSmXfToggle = MakeMiniBtn("XF: ON", 46, Color.FromArgb(22, 101, 52));
            _btnSmXfToggle.Click += (s, e) => StudioCrossfaderEnabledChanged?.Invoke(_btnSmXfToggle.Text != "XF: ON");

            _btnSmCenter = MakeMiniBtn("50%", 32, Color.FromArgb(30, 41, 59));
            _btnSmCenter.Click += (s, e) => StudioCrossfaderCenterRequested?.Invoke();

            _cmbSmAutoMix = MakeMiniCombo(68, Color.FromArgb(253, 224, 71));
            _cmbSmAutoMix.Items.AddRange(new object[] { "Oprit", "5s", "10s", "15s", "20s", "25s", "30s" });
            _cmbSmAutoMix.SelectedIndex = 2;
            int[] smAmVals = { 0, 5, 10, 15, 20, 25, 30 };
            _cmbSmAutoMix.SelectedIndexChanged += (s, e) =>
            {
                if (!_updatingSmUi && _cmbSmAutoMix.SelectedIndex >= 0)
                    StudioAutoMixSecondsChanged?.Invoke(smAmVals[_cmbSmAutoMix.SelectedIndex]);
            };

            _cmbSmCurve = MakeMiniCombo(72, Color.FromArgb(103, 232, 249));
            _cmbSmCurve.Items.AddRange(new object[] { "Eq-Power", "Liniară" });
            _cmbSmCurve.SelectedIndex = 0;
            _cmbSmCurve.SelectedIndexChanged += (s, e) =>
            {
                if (!_updatingSmUi)
                    StudioCrossfaderCurveChanged?.Invoke(_cmbSmCurve.SelectedIndex == 1 ? "linear" : "equal_power");
            };

            _btnSmMixBpm = MakeMiniBtn("BPM: ON", 52, Color.FromArgb(22, 101, 52));
            _btnSmMixBpm.Click += (s, e) => StudioMixBpmToggled?.Invoke();

            _btnSmSyncBpm = MakeMiniBtn("⚡Sync", 42, Color.FromArgb(120, 53, 15));
            _btnSmSyncBpm.ForeColor = Color.FromArgb(253, 230, 138);
            _btnSmSyncBpm.Click += (s, e) => StudioSyncBpmRequested?.Invoke();

            _cmbSmFadeIn = MakeMiniCombo(48, Color.FromArgb(110, 231, 183));
            _cmbSmFadeIn.Items.AddRange(new object[] { "In:0s", "In:1s", "In:2s", "In:4s" });
            _cmbSmFadeIn.SelectedIndex = 0;
            double[] fiVals = { 0, 1, 2, 4 };
            _cmbSmFadeIn.SelectedIndexChanged += (s, e) =>
            {
                if (!_updatingSmUi && _cmbSmFadeIn.SelectedIndex >= 0)
                    StudioFadeInChanged?.Invoke(fiVals[_cmbSmFadeIn.SelectedIndex]);
            };

            _cmbSmFadeOut = MakeMiniCombo(54, Color.FromArgb(253, 164, 175));
            _cmbSmFadeOut.Items.AddRange(new object[] { "Out:1.5s", "Out:3s", "Out:5s", "Out:8s" });
            _cmbSmFadeOut.SelectedIndex = 0;
            double[] foVals = { 1.5, 3, 5, 8 };
            _cmbSmFadeOut.SelectedIndexChanged += (s, e) =>
            {
                if (!_updatingSmUi && _cmbSmFadeOut.SelectedIndex >= 0)
                    StudioFadeOutChanged?.Invoke(foVals[_cmbSmFadeOut.SelectedIndex]);
            };

            _btnSmCancel = MakeMiniBtn("✕ Mix", 40, Color.FromArgb(153, 27, 27));
            _btnSmCancel.Visible = false;
            _btnSmCancel.Click += (s, e) => StudioCancelMixRequested?.Invoke();

            _lblSmInfo = new Label
            {
                Text = "Auto-Mix (10s)",
                AutoSize = true,
                Padding = new Padding(2, 4, 2, 0),
                Font = new Font("Segoe UI", 6.8f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };

            _btnCompactFilter = MakeMiniBtn("Toate", 44, Color.FromArgb(14, 116, 144));
            _btnCompactFilter.Visible = false;
            _btnCompactFilter.Click += (s, e) =>
            {
                _compactFilterMode = (_compactFilterMode + 1) % 3;
                _btnCompactFilter.Text = _compactFilterMode == 0 ? "Toate" : (_compactFilterMode == 1 ? "Ieșiri" : "Intrări");
                if (_isCompact) RebuildCompactRow();
            };

            _btnCompactRefresh = MakeMiniBtn("🔄", 24, Color.FromArgb(30, 41, 59));
            _btnCompactRefresh.Visible = false;
            _btnCompactRefresh.Click += (s, e) => ReloadMixer();

            _studioMixBar.Controls.AddRange(new Control[]
            {
                _lblSmLeft, _smSlider, _lblSmRight,
                _btnSmXfToggle, _btnSmCenter, _cmbSmAutoMix, _cmbSmCurve,
                _btnSmMixBpm, _btnSmSyncBpm, _cmbSmFadeIn, _cmbSmFadeOut,
                _btnSmCancel, _btnCompactFilter, _btnCompactRefresh, _lblSmInfo
            });

            // Status bar
            _statusBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                BackColor = Color.FromArgb(8, 11, 18),
                Padding = new Padding(10, 0, 10, 0)
            };
            _lblStatus = new Label
            {
                Text = "Pregătit.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.6f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            _statusBar.Controls.Add(_lblStatus);

            // SplitContainer: Top = Inputs, Bottom = Outputs (NO vertical scrollbars, strips scale cleanly!)
            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = 4,
                BackColor = Color.FromArgb(30, 41, 59),
                Panel1MinSize = 25,
                Panel2MinSize = 25
            };

            var lblInHdr = new Label
            {
                Text = "  INTRARI / RECORDING (Microfoane, Line-In / AUX, Stereo Mix)",
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 191, 36),
                BackColor = Color.FromArgb(16, 20, 34)
            };
            _inputsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 1,
                BackColor = Color.FromArgb(12, 16, 26),
                Padding = new Padding(2)
            };
            _inputsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _split.Panel1.Controls.Add(_inputsGrid);
            _split.Panel1.Controls.Add(lblInHdr);

            _lblOutHdr = new Label
            {
                Text = "  IESIRI / PLACI DE SUNET (0/10 reale)",
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                BackColor = Color.FromArgb(14, 22, 36)
            };
            _outputsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 1,
                BackColor = Color.FromArgb(10, 14, 24),
                Padding = new Padding(2)
            };
            _outputsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _split.Panel2.Controls.Add(_outputsGrid);
            _split.Panel2.Controls.Add(_lblOutHdr);

            _compactRowPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.FromArgb(7, 11, 20),
                Padding = new Padding(2),
                Visible = false
            };
            _compactRowPanel.Resize += (s, e) => ResizeCompactStrips();

            _surfacePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(7, 11, 20)
            };
            _surfacePanel.Controls.Add(_compactRowPanel);
            _surfacePanel.Controls.Add(_split);
            _surfacePanel.Controls.Add(_statusBar);
            _surfacePanel.Controls.Add(_studioMixBar);
            _surfacePanel.Controls.Add(_xfBar);
            _surfacePanel.Controls.Add(_busBar);
            _surfacePanel.Controls.Add(_toolbar);

            Controls.Add(_surfacePanel);
            Controls.Add(titleBar);

            // 60 FPS lightweight UI timer (only reads cached snapshots, zero COM calls!)
            _uiTimer = new System.Windows.Forms.Timer { Interval = 30 };
            _uiTimer.Tick += (s, e) =>
            {
                bool talking = _engine.IsMicTalking;
                if (talking != _lastMicTalking)
                {
                    _lastMicTalking = talking;
                    _lblMicTalk.Text = talking ? "MIC: DUCKING!" : "MIC: LINISTE";
                    _lblMicTalk.ForeColor = talking ? Color.FromArgb(250, 204, 21) : Color.FromArgb(100, 116, 139);
                }

                if (_surfacePanel.Visible && (!Visible || WindowState != FormWindowState.Minimized))
                {
                    foreach (var strip in _inputStrips)
                        strip.UpdateFromSnapshot(_engine.GetInputSnapshot(strip.Device.Id));
                    foreach (var strip in _outputStrips)
                        strip.UpdateFromSnapshot(_engine.GetOutputSnapshot(strip.Device.Id));
                }

                if (_autoFadeRunning)
                {
                    double elapsed = (DateTime.UtcNow - _autoFadeStartUtc).TotalSeconds;
                    double t = Math.Clamp(elapsed / Math.Max(0.1, _autoFadeDurationSec), 0.0, 1.0);
                    _xfSlider.Value = (float)(_autoFadeStart + (_autoFadeTarget - _autoFadeStart) * t);
                    ApplyCrossfaderUiAndAudio();
                    if (t >= 1.0)
                    {
                        _autoFadeRunning = false;
                        UpdateAutoFadeButtonText();
                        OnAutoFadeCompleted(_autoFadeTarget >= 0.5f);
                    }
                }

                _blinkTickCounter++;
                if (_blinkTickCounter >= 12) // ~360ms blink
                {
                    _blinkTickCounter = 0;
                    _blinkPhase = !_blinkPhase;
                    bool sameCard = AreCrossfaderSourcesOnSameCard();
                    _lblXfSameCardLed.Visible = sameCard;
                    if (sameCard)
                    {
                        _lblXfSameCardLed.ForeColor = _blinkPhase ? Color.FromArgb(239, 68, 68) : Color.FromArgb(250, 204, 21);
                        StyleXfAutoPflBtn(_blinkPhase);
                    }
                    else
                    {
                        StyleXfAutoPflBtn(false);
                    }
                }
            };

            Load += (s, e) => EnsureInitialized();

            Shown += (s, e) =>
            {
                if (_startMinimized && _engine.Settings.MinimizeToTray)
                    HideToTray(showBalloon: false);
                else if (!_isCompact)
                    ResetSplitDistance();
            };

            FormClosing += (s, e) =>
            {
                if (!_forceExit && _embeddedInStudio && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    RequestDockBack?.Invoke();
                    return;
                }
                if (!_forceExit && _engine.Settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    HideToTray(showBalloon: true);
                    return;
                }
                _uiTimer.Stop();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _engine.SaveSettings();
                _engine.Dispose();
            };
        }

        private void ShowEqSelectorMenu(Control anchor)
        {
            var menu = new ContextMenuStrip { BackColor = Color.FromArgb(18, 24, 38), ForeColor = Color.White };
            var activeStrips = _outputStrips.Where(s => s.Device.IsActive).ToList();
            if (activeStrips.Count == 0)
            {
                menu.Items.Add("Nicio placă activă").Enabled = false;
            }
            else
            {
                foreach (var st in activeStrips)
                {
                    var cfg = _engine.Settings.GetOrCreateOutput(st.Device.Id);
                    string name = string.IsNullOrWhiteSpace(cfg.CustomName) ? st.Device.Name : cfg.CustomName;
                    var item = new ToolStripMenuItem($"{(cfg.EqEnabled ? "[ON] " : "[OFF] ")}{name}");
                    item.Click += (s, e) => st.OpenEqDialog();
                    menu.Items.Add(item);
                }
            }
            menu.Show(anchor, new Point(0, anchor.Height));
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                long lp = m.LParam.ToInt64();
                int sx = unchecked((short)(lp & 0xFFFF));
                int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                Point pos = PointToClient(new Point(sx, sy));
                const int grip = 8;
                bool left = pos.X <= grip;
                bool right = pos.X >= ClientSize.Width - grip;
                bool top = pos.Y <= grip;
                bool bottom = pos.Y >= ClientSize.Height - grip;

                if (top && left) m.Result = (IntPtr)HTTOPLEFT;
                else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
                else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
                else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
                else if (left) m.Result = (IntPtr)HTLEFT;
                else if (right) m.Result = (IntPtr)HTRIGHT;
                else if (top) m.Result = (IntPtr)HTTOP;
                else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                return;
            }
            base.WndProc(ref m);
        }

        private void DragWindow(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
        }

        private void StyleUnpluggedBtn()
        {
            bool on = _engine.Settings.ShowUnplugged;
            _btnShowUnplugged.Text = on ? "Neconectate: ON" : "Neconectate: OFF";
            _btnShowUnplugged.BackColor = on ? Color.FromArgb(14, 116, 144) : Color.FromArgb(30, 41, 59);
        }

        private void StyleGlowBtn()
        {
            bool on = _engine.Settings.ReactiveBorderGlow;
            _btnGlowToggle.Text = on ? "Lumini: ON" : "Lumini: OFF";
            _btnGlowToggle.BackColor = on ? Color.FromArgb(126, 34, 206) : Color.FromArgb(30, 41, 59);
        }

        private void ApplyCurrentTheme()
        {
            var theme = MixerThemes.Get(_engine.Settings.ColorThemeIndex);
            bool glow = _engine.Settings.ReactiveBorderGlow;
            foreach (var s in _outputStrips) s.ApplyTheme(theme, glow);
            foreach (var s in _inputStrips) s.ApplyTheme(theme, glow);
            UpdateCrossfaderColors();
        }

        private static List<AudioDeviceInfo> ApplySavedOrder(List<AudioDeviceInfo> list, List<string>? savedOrder)
        {
            if (savedOrder == null || savedOrder.Count == 0) return list;
            return list.OrderBy(d =>
            {
                int idx = savedOrder.IndexOf(d.Id);
                return idx >= 0 ? idx : int.MaxValue;
            }).ToList();
        }

        private void OnInputStripDropped(string srcId, string dstId)
        {
            var ids = _inputStrips.Select(s => s.Device.Id).ToList();
            int si = ids.IndexOf(srcId);
            int di = ids.IndexOf(dstId);
            if (si < 0 || di < 0 || si == di) return;
            ids.RemoveAt(si);
            ids.Insert(di, srcId);
            _engine.Settings.InputOrder = ids;
            _engine.SaveSettings();
            ReloadMixer();
        }

        private void OnOutputStripDropped(string srcId, string dstId)
        {
            var ids = _outputStrips.Select(s => s.Device.Id).ToList();
            int si = ids.IndexOf(srcId);
            int di = ids.IndexOf(dstId);
            if (si < 0 || di < 0 || si == di) return;
            ids.RemoveAt(si);
            ids.Insert(di, srcId);
            _engine.Settings.OutputOrder = ids;
            _engine.SaveSettings();
            ReloadMixer();
        }

        private void UpdateResetOrderBtn()
        {
            bool isDefault = (_engine.Settings.InputOrder.Count == 0 && _engine.Settings.OutputOrder.Count == 0);
            _btnResetOrder.Text = isDefault ? "Ordine: Initiala" : "Reseteaza Ordinea";
            _btnResetOrder.BackColor = isDefault ? Color.FromArgb(22, 101, 52) : Color.FromArgb(180, 83, 9);
        }

        private void ReloadMixer()
        {
            _inputsGrid.SuspendLayout();
            _outputsGrid.SuspendLayout();
            _inputsGrid.Controls.Clear();
            _outputsGrid.Controls.Clear();
            _inputsGrid.ColumnStyles.Clear();
            _outputsGrid.ColumnStyles.Clear();
            _inputStrips.Clear();
            _outputStrips.Clear();

            var (realOutputs, hdmiOutputs, inputs) = _engine.RefreshDevices(_engine.Settings.ShowUnplugged);
            var allOutputs = realOutputs.Concat(hdmiOutputs).ToList();

            inputs = ApplySavedOrder(inputs, _engine.Settings.InputOrder);
            allOutputs = ApplySavedOrder(allOutputs, _engine.Settings.OutputOrder);

            var theme = MixerThemes.Get(_engine.Settings.ColorThemeIndex);
            int vuStyle = _engine.Settings.VuMeterStyleIndex;
            bool glow = _engine.Settings.ReactiveBorderGlow;

            _inputsGrid.ColumnCount = Math.Max(1, inputs.Count);
            float inPct = 100f / _inputsGrid.ColumnCount;
            for (int i = 0; i < inputs.Count; i++)
            {
                _inputsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, inPct));
                var strip = new InputChannelStrip(_engine, inputs[i], allOutputs, theme, vuStyle, glow);
                strip.StripDropped += OnInputStripDropped;
                strip.PflStateChanged += RefreshAllBusRoleBadges;
                _inputStrips.Add(strip);
                _inputsGrid.Controls.Add(strip, i, 0);
            }

            _outputsGrid.ColumnCount = Math.Max(1, allOutputs.Count);
            float outPct = 100f / _outputsGrid.ColumnCount;
            for (int i = 0; i < allOutputs.Count; i++)
            {
                _outputsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, outPct));
                var strip = new OutputChannelStrip(_engine, allOutputs[i], theme, vuStyle, glow);
                strip.StripDropped += OnOutputStripDropped;
                strip.PflStateChanged += RefreshAllBusRoleBadges;
                strip.ColorChanged += () => { UpdateCrossfaderColors(); ColorsChanged?.Invoke(); };
                _outputStrips.Add(strip);
                _outputsGrid.Controls.Add(strip, i, 0);
            }
            UpdateResetOrderBtn();
            PopulateBusCombos();
            PopulateCrossfaderSources();
            RefreshAllBusRoleBadges();

            _inputsGrid.ResumeLayout();
            _outputsGrid.ResumeLayout();
            if (_isCompact) RebuildCompactRow();

            _lblOutHdr.Text = $"  IESIRI / PLACI DE SUNET — {realOutputs.Count}/10 placi reale  |  {hdmiOutputs.Count} iesiri GPU/HDMI";
            _lblStatus.Text = $"Plăci de sunet reale: {realOutputs.Count}/10 • Ieșiri GPU/HDMI: {hdmiOutputs.Count} • Intrări/Recording: {inputs.Count} • Dublu-click pe orice nume pentru redenumire.";
        }

        private static Icon CreateTrayIcon()
        {
            try
            {
                using var bmp = new Bitmap(32, 32);
                using var g = Graphics.FromImage(bmp);
                g.Clear(Color.FromArgb(7, 11, 20));
                using var border = new Pen(Color.FromArgb(34, 211, 238), 2);
                g.DrawRectangle(border, 1, 1, 29, 29);
                using var b1 = new SolidBrush(Color.FromArgb(34, 197, 94));
                using var b2 = new SolidBrush(Color.FromArgb(56, 189, 248));
                using var b3 = new SolidBrush(Color.FromArgb(249, 115, 22));
                g.FillRectangle(b1, 6, 14, 4, 12);
                g.FillRectangle(b2, 14, 7, 4, 19);
                g.FillRectangle(b3, 22, 11, 4, 15);
                return Icon.FromHandle(bmp.GetHicon());
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        private void HideToTray(bool showBalloon = true)
        {
            Hide();
            ShowInTaskbar = false;
            if (showBalloon && !_trayHintShown)
            {
                _trayHintShown = true;
                try
                {
                    _trayIcon.ShowBalloonTip(
                        2000,
                        "DJ GOP Ovidiu Mixer",
                        "Aplicația rulează în fundal lângă ceas. Dublu-click pe iconiță pentru a o deschide.",
                        ToolTipIcon.Info);
                }
                catch { }
            }
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        private static bool IsStartupEnabledInRegistry()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false);
                return key?.GetValue(StartupAppName) != null;
            }
            catch { return false; }
        }

        private void ApplyStartupRegistry(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true);
                if (key == null) return;
                if (enable)
                {
                    string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
                    string args = _engine.Settings.MinimizeToTray ? " --minimized" : "";
                    key.SetValue(StartupAppName, "\"" + exePath + "\"" + args);
                }
                else
                {
                    key.DeleteValue(StartupAppName, false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Nu s-a putut actualiza pornirea cu Windows: {ex.Message}", "Eroare", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ToggleStartWithWindows()
        {
            bool next = !_engine.Settings.StartWithWindows;
            ApplyStartupRegistry(next);
            _engine.Settings.StartWithWindows = IsStartupEnabledInRegistry();
            _engine.SaveSettings();
            StyleStartupAndTrayButtons();
        }

        private void ToggleMinimizeToTray()
        {
            _engine.Settings.MinimizeToTray = !_engine.Settings.MinimizeToTray;
            if (_engine.Settings.StartWithWindows)
                ApplyStartupRegistry(true); // refresh --minimized flag
            _engine.SaveSettings();
            StyleStartupAndTrayButtons();
        }

        private void StyleStartupAndTrayButtons()
        {
            bool sw = _engine.Settings.StartWithWindows;
            _btnStartWin.Text = sw ? "Start Win: ON" : "Start Win: OFF";
            _btnStartWin.BackColor = sw ? Color.FromArgb(22, 101, 52) : Color.FromArgb(30, 41, 59);
            _miTrayStartup.Checked = sw;

            bool tr = _engine.Settings.MinimizeToTray;
            _btnTrayToggle.Text = tr ? "Tray: ON" : "Tray: OFF";
            _btnTrayToggle.BackColor = tr ? Color.FromArgb(14, 116, 144) : Color.FromArgb(30, 41, 59);
            _miTrayMinimize.Checked = tr;
        }

        private void StyleXfMasterBtn()
        {
            bool on = _engine.Settings.CrossfaderSendToMaster;
            _btnXfMaster.Text = on ? "-> MASTER: ON" : "-> MASTER: OFF";
            _btnXfMaster.BackColor = on ? Color.FromArgb(217, 119, 6) : Color.FromArgb(30, 41, 59);
        }

        private void StyleXfAutoPflBtn(bool blinkHighlight)
        {
            bool auto = _engine.Settings.CrossfaderAutoStopPfl;
            bool same = AreCrossfaderSourcesOnSameCard();
            _btnXfAutoPfl.Text = auto ? "[✓] PFL: AUTO" : "[ ] PFL: MANUAL";
            if (same && blinkHighlight)
            {
                _btnXfAutoPfl.BackColor = Color.FromArgb(220, 38, 38);
                _btnXfAutoPfl.ForeColor = Color.White;
            }
            else if (same)
            {
                _btnXfAutoPfl.BackColor = Color.FromArgb(202, 138, 4);
                _btnXfAutoPfl.ForeColor = Color.Black;
            }
            else
            {
                _btnXfAutoPfl.BackColor = auto ? Color.FromArgb(22, 101, 52) : Color.FromArgb(30, 41, 59);
                _btnXfAutoPfl.ForeColor = Color.White;
            }
        }

        private bool AreCrossfaderSourcesOnSameCard()
        {
            var a = _cmbXfA?.SelectedItem as CrossfaderSource;
            var b = _cmbXfB?.SelectedItem as CrossfaderSource;
            if (a == null || b == null) return false;
            if (a.Type == CrossfaderSourceType.None || b.Type == CrossfaderSourceType.None) return false;
            return !string.IsNullOrEmpty(a.DeviceId) && a.DeviceId == b.DeviceId;
        }

        private void PopulateCrossfaderSources()
        {
            _updatingXfCombos = true;
            try
            {
                string prevA = (_cmbXfA.SelectedItem as CrossfaderSource)?.Key ?? "NONE";
                string prevB = (_cmbXfB.SelectedItem as CrossfaderSource)?.Key ?? "NONE";
                var sources = _engine.GetAllCrossfaderSources();

                _cmbXfA.Items.Clear();
                _cmbXfB.Items.Clear();
                int idxA = 0, idxB = 0;
                for (int i = 0; i < sources.Count; i++)
                {
                    _cmbXfA.Items.Add(sources[i]);
                    _cmbXfB.Items.Add(sources[i]);
                    if (sources[i].Key == prevA) idxA = i;
                    if (sources[i].Key == prevB) idxB = i;
                }
                _cmbXfA.SelectedIndex = idxA;
                _cmbXfB.SelectedIndex = idxB;
            }
            finally { _updatingXfCombos = false; }
            UpdateCrossfaderColors();
            StyleXfAutoPflBtn(false);
        }

        private void OnCrossfaderSourceChanged()
        {
            UpdateCrossfaderColors();
            StyleXfAutoPflBtn(false);
            ApplyCrossfaderUiAndAudio();
        }

        private void UpdateCrossfaderColors()
        {
            var a = _cmbXfA?.SelectedItem as CrossfaderSource;
            var b = _cmbXfB?.SelectedItem as CrossfaderSource;
            bool hasA = a != null && a.Type != CrossfaderSourceType.None && !string.IsNullOrEmpty(a.DeviceId);
            bool hasB = b != null && b.Type != CrossfaderSourceType.None && !string.IsNullOrEmpty(b.DeviceId);

            Color colA = hasA ? _engine.Settings.GetEffectiveOutputTheme(a!.DeviceId).Primary : Color.FromArgb(14, 165, 233);
            Color colB = hasB ? _engine.Settings.GetEffectiveOutputTheme(b!.DeviceId).Primary : Color.FromArgb(249, 115, 22);

            _xfSlider.SetColors(colA, colB);
            _lblXfPctA.ForeColor = colA;
            _lblXfPctB.ForeColor = colB;
            UpdateAutoFadeButtonText();
        }

        private void ApplyCrossfaderUiAndAudio()
        {
            float pos = _xfSlider.Value;
            int pA = (int)Math.Round((1f - pos) * 100f);
            int pB = (int)Math.Round(pos * 100f);
            _lblXfPctA.Text = $"{pA}%";
            _lblXfPctB.Text = $"{pB}%";
            if (!_autoFadeRunning) UpdateAutoFadeButtonText();

            var a = _cmbXfA.SelectedItem as CrossfaderSource;
            var b = _cmbXfB.SelectedItem as CrossfaderSource;
            _engine.ApplyCrossfader(a, b, pos, _engine.Settings.CrossfaderSendToMaster, skipCurrentProcess: _embeddedInStudio && _syncWithStudio);

            _updatingSmUi = true;
            try { _smSlider.Value = pos; } finally { _updatingSmUi = false; }

            if (_embeddedInStudio && _syncWithStudio && !_updatingFromHost)
                ExternalCrossfaderChanged?.Invoke(pos);
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;
            _isInitialized = true;
            try
            {
                int h = _split.Height;
                if (h > 420)
                {
                    _split.Panel1MinSize = 160;
                    _split.Panel2MinSize = 190;
                }
                int desired = (int)(h * 0.45f);
                int minD = _split.Panel1MinSize;
                int maxD = Math.Max(minD, h - _split.Panel2MinSize - _split.SplitterWidth);
                _split.SplitterDistance = Math.Clamp(desired, minD, maxD);
            }
            catch { }
            ReloadMixer();
            _uiTimer.Start();
        }

        public Control DetachSurfaceForHost()
        {
            EnsureInitialized();
            if (_surfacePanel.Parent != null)
                _surfacePanel.Parent.Controls.Remove(_surfacePanel);
            SetCompactMode(true);
            _surfacePanel.Dock = DockStyle.Fill;
            Hide();
            return _surfacePanel;
        }

        public void AttachSurfaceFromHost()
        {
            EnsureInitialized();
            SuspendLayout();
            if (_surfacePanel.Parent != null)
                _surfacePanel.Parent.Controls.Remove(_surfacePanel);
            _surfacePanel.Dock = DockStyle.Fill;
            _surfacePanel.Visible = true;
            Controls.Add(_surfacePanel);
            _surfacePanel.BringToFront();
            SetCompactMode(false);
            ResumeLayout(true);
            PerformLayout();
            ResetSplitDistance();
        }

        private void ResetSplitDistance()
        {
            void Apply()
            {
                if (IsDisposed || _isCompact) return;
                try
                {
                    _surfacePanel.Dock = DockStyle.Fill;
                    PerformLayout();
                    _surfacePanel.PerformLayout();
                    int h = _split.ClientSize.Height;
                    if (h <= 60) return;
                    _split.Panel1MinSize = Math.Min(160, h / 3);
                    _split.Panel2MinSize = Math.Min(200, h / 3);
                    int desired = (int)(h * 0.44f);
                    int minD = _split.Panel1MinSize;
                    int maxD = Math.Max(minD, h - _split.Panel2MinSize - _split.SplitterWidth);
                    _split.SplitterDistance = Math.Clamp(desired, minD, maxD);
                }
                catch { }
            }
            Apply();
            if (IsHandleCreated)
                try { BeginInvoke(new Action(Apply)); } catch { }
        }

        public void SetOutputColorFromHost(string? deviceId, int? colorIndex)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => SetOutputColorFromHost(deviceId, colorIndex))); } catch { } return; }
            string? targetId = string.IsNullOrWhiteSpace(deviceId) ? _engine.Settings.MainOutputDeviceId : deviceId;
            if (string.IsNullOrWhiteSpace(targetId))
                targetId = _outputStrips.FirstOrDefault(s => s.Device.IsActive)?.Device.Id;
            if (string.IsNullOrWhiteSpace(targetId)) return;

            var cfg = _engine.Settings.GetOrCreateOutput(targetId);
            cfg.ColorThemeIndex = colorIndex;
            _engine.SaveSettings();
            ApplyCurrentTheme();
            ColorsChanged?.Invoke();
        }

        public Color GetEffectiveOutputColor(string? deviceId)
        {
            string? targetId = string.IsNullOrWhiteSpace(deviceId) ? _engine.Settings.MainOutputDeviceId : deviceId;
            if (string.IsNullOrWhiteSpace(targetId))
                targetId = _outputStrips.FirstOrDefault(s => s.Device.IsActive)?.Device.Id;
            return _engine.Settings.GetEffectiveOutputTheme(targetId).Primary;
        }

        public int? GetOutputColorIndex(string? deviceId)
        {
            string? targetId = string.IsNullOrWhiteSpace(deviceId) ? _engine.Settings.MainOutputDeviceId : deviceId;
            if (string.IsNullOrWhiteSpace(targetId)) return null;
            return _engine.Settings.Outputs.TryGetValue(targetId, out var cfg) ? cfg.ColorThemeIndex : null;
        }

        public void SetStudioDeckColors(Color colP1, Color colP2)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => SetStudioDeckColors(colP1, colP2))); } catch { } return; }
            _smSlider.SetColors(colP1, colP2);
            _lblSmLeft.ForeColor = colP1;
            _lblSmRight.ForeColor = colP2;
        }

        private static void EnableAutoDropDownWidth(ComboBox cmb, int minWidth)
        {
            cmb.DropDownWidth = Math.Max(cmb.Width, minWidth);
            cmb.DropDown += (s, e) =>
            {
                int maxW = Math.Max(cmb.Width, minWidth);
                foreach (var item in cmb.Items)
                {
                    string txt = cmb.GetItemText(item);
                    int w = TextRenderer.MeasureText(txt, cmb.Font).Width + SystemInformation.VerticalScrollBarWidth + 16;
                    if (w > maxW) maxW = w;
                }
                cmb.DropDownWidth = Math.Min(maxW, 680);
            };
        }

        public void SetCompactMode(bool compact)
        {
            _isCompact = compact;
            _surfacePanel.SuspendLayout();
            _toolbar.Visible = !compact;
            _busBar.Visible = !compact;
            _xfBar.Visible = !compact;
            _statusBar.Visible = !compact;
            _studioMixBar.Visible = _embeddedInStudio;
            _btnCompactFilter.Visible = compact;
            _btnCompactRefresh.Visible = compact;

            if (compact)
            {
                _split.Visible = false;
                _compactRowPanel.Visible = true;
                RebuildCompactRow();
            }
            else
            {
                _compactRowPanel.Visible = false;
                _split.Visible = true;
                RestoreNormalGrids();
            }
            _surfacePanel.ResumeLayout(true);
            _surfacePanel.PerformLayout();
        }

        private void RebuildCompactRow()
        {
            _compactRowPanel.SuspendLayout();
            _compactRowPanel.Controls.Clear();
            int h = Math.Max(120, _compactRowPanel.ClientSize.Height - 22);

            if (_compactFilterMode == 0 || _compactFilterMode == 2)
            {
                foreach (var st in _inputStrips)
                {
                    st.Dock = DockStyle.None;
                    st.Margin = new Padding(1);
                    st.SetCompactMode(true);
                    st.Size = new Size(70, h);
                    _compactRowPanel.Controls.Add(st);
                }
            }
            if (_compactFilterMode == 0 || _compactFilterMode == 1)
            {
                foreach (var st in _outputStrips)
                {
                    st.Dock = DockStyle.None;
                    st.Margin = new Padding(1);
                    st.SetCompactMode(true);
                    st.Size = new Size(70, h);
                    _compactRowPanel.Controls.Add(st);
                }
            }
            _compactRowPanel.ResumeLayout(true);
        }

        private void ResizeCompactStrips()
        {
            if (!_isCompact) return;
            int h = Math.Max(110, _compactRowPanel.ClientSize.Height - (_compactRowPanel.HorizontalScroll.Visible ? 20 : 6));
            foreach (Control c in _compactRowPanel.Controls)
                c.Height = h;
        }

        private void RestoreNormalGrids()
        {
            _inputsGrid.SuspendLayout();
            _outputsGrid.SuspendLayout();
            _compactRowPanel.Controls.Clear();
            _inputsGrid.Controls.Clear();
            _outputsGrid.Controls.Clear();
            for (int i = 0; i < _inputStrips.Count; i++)
            {
                var st = _inputStrips[i];
                st.SetCompactMode(false);
                st.Margin = new Padding(2);
                st.Dock = DockStyle.Fill;
                _inputsGrid.Controls.Add(st, i, 0);
            }
            for (int i = 0; i < _outputStrips.Count; i++)
            {
                var st = _outputStrips[i];
                st.SetCompactMode(false);
                st.Margin = new Padding(2);
                st.Dock = DockStyle.Fill;
                _outputsGrid.Controls.Add(st, i, 0);
            }
            _inputsGrid.ResumeLayout(true);
            _outputsGrid.ResumeLayout(true);
            _split.PerformLayout();
        }

        public void UpdateStudioMixStateFromHost(
            bool xfEnabled, int autoMixSec, string curve, bool bpmMix,
            double fadeInSec, double fadeOutSec, bool autoMixActive,
            string infoText, int p1Pct, int p2Pct)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(() => UpdateStudioMixStateFromHost(xfEnabled, autoMixSec, curve, bpmMix, fadeInSec, fadeOutSec, autoMixActive, infoText, p1Pct, p2Pct))); } catch { }
                return;
            }
            _updatingSmUi = true;
            try
            {
                _btnSmXfToggle.Text = xfEnabled ? "XF: ON" : "XF: OFF";
                _btnSmXfToggle.BackColor = xfEnabled ? Color.FromArgb(22, 101, 52) : Color.FromArgb(30, 41, 59);
                _smSlider.Enabled = xfEnabled;

                int[] amVals = { 0, 5, 10, 15, 20, 25, 30 };
                int amIdx = Array.IndexOf(amVals, autoMixSec);
                if (amIdx >= 0) _cmbSmAutoMix.SelectedIndex = amIdx;

                _cmbSmCurve.SelectedIndex = (curve == "linear") ? 1 : 0;

                _btnSmMixBpm.Text = bpmMix ? "BPM: ON" : "BPM: OFF";
                _btnSmMixBpm.BackColor = bpmMix ? Color.FromArgb(22, 101, 52) : Color.FromArgb(30, 41, 59);

                double[] fiVals = { 0, 1, 2, 4 };
                int fiIdx = Array.FindIndex(fiVals, x => Math.Abs(x - fadeInSec) < 0.05);
                if (fiIdx >= 0) _cmbSmFadeIn.SelectedIndex = fiIdx;

                double[] foVals = { 1.5, 3, 5, 8 };
                int foIdx = Array.FindIndex(foVals, x => Math.Abs(x - fadeOutSec) < 0.05);
                if (foIdx >= 0) _cmbSmFadeOut.SelectedIndex = foIdx;

                _btnSmCancel.Visible = autoMixActive;
                _lblSmInfo.Text = infoText ?? "";
                _lblSmLeft.Text = $"P1 {p1Pct}%";
                _lblSmRight.Text = $"{p2Pct}% P2";
            }
            finally { _updatingSmUi = false; }
        }

        public void SetCrossfaderFromHost(float pos01)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => SetCrossfaderFromHost(pos01))); } catch { } return; }
            if (!_syncWithStudio) return;
            _updatingFromHost = true;
            try
            {
                float c = Math.Clamp(pos01, 0f, 1f);
                _xfSlider.Value = c;
                _updatingSmUi = true;
                try { _smSlider.Value = c; } finally { _updatingSmUi = false; }
                int pA = (int)Math.Round((1f - c) * 100f);
                int pB = (int)Math.Round(c * 100f);
                _lblXfPctA.Text = $"{pA}%";
                _lblXfPctB.Text = $"{pB}%";
                if (!_autoFadeRunning) UpdateAutoFadeButtonText();
                var a = _cmbXfA.SelectedItem as CrossfaderSource;
                var b = _cmbXfB.SelectedItem as CrossfaderSource;
                _engine.ApplyCrossfader(a, b, c, _engine.Settings.CrossfaderSendToMaster, skipCurrentProcess: true);
            }
            finally { _updatingFromHost = false; }
        }

        public void CancelAutoFadeFromHost()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(CancelAutoFadeFromHost)); } catch { } return; }
            CancelAutoFade();
        }

        public void SetAutoFadeDurationFromHost(int seconds)
        {
            if (IsDisposed || seconds < 5) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => SetAutoFadeDurationFromHost(seconds))); } catch { } return; }
            int[] durs = { 5, 10, 15, 20, 25, 30 };
            int idx = Array.IndexOf(durs, seconds);
            if (idx >= 0 && _cmbXfDur.SelectedIndex != idx)
                _cmbXfDur.SelectedIndex = idx;
        }

        public void CloseFromHost()
        {
            if (IsDisposed) return;
            _forceExit = true;
            try { Close(); } catch { }
            try { Dispose(); } catch { }
        }

        private void UpdateAutoFadeButtonText()
        {
            if (_autoFadeRunning)
            {
                _btnXfAuto.Text = "STOP FADE";
                _btnXfAuto.BackColor = Color.FromArgb(185, 28, 28);
                _btnXfAuto.ForeColor = Color.White;
            }
            else
            {
                _btnXfAuto.Text = _xfSlider.Value <= 0.5f ? "AUTO A->B" : "AUTO B->A";
                var a = _cmbXfA?.SelectedItem as CrossfaderSource;
                var b = _cmbXfB?.SelectedItem as CrossfaderSource;
                bool diffCards = a != null && b != null
                    && a.Type != CrossfaderSourceType.None && b.Type != CrossfaderSourceType.None
                    && !string.IsNullOrEmpty(a.DeviceId) && !string.IsNullOrEmpty(b.DeviceId)
                    && a.DeviceId != b.DeviceId;
                if (diffCards)
                {
                    Color blended = MixerThemes.Blend(_xfSlider.ColorA, _xfSlider.ColorB, _xfSlider.Value);
                    _btnXfAuto.BackColor = blended;
                    _btnXfAuto.ForeColor = MixerThemes.ContrastText(blended);
                }
                else
                {
                    _btnXfAuto.BackColor = Color.FromArgb(14, 116, 144);
                    _btnXfAuto.ForeColor = Color.White;
                }
            }
        }

        private void ToggleAutoFade()
        {
            if (_autoFadeRunning)
            {
                CancelAutoFade();
                return;
            }
            _autoFadeStart = _xfSlider.Value;
            _autoFadeTarget = _autoFadeStart <= 0.5f ? 1f : 0f;
            _autoFadeDurationSec = Math.Clamp(_engine.Settings.CrossfaderDurationSec, 5, 30);
            _autoFadeStartUtc = DateTime.UtcNow;
            _autoFadeRunning = true;
            UpdateAutoFadeButtonText();
        }

        private void CancelAutoFade()
        {
            if (!_autoFadeRunning) return;
            _autoFadeRunning = false;
            UpdateAutoFadeButtonText();
        }

        private void OnAutoFadeCompleted(bool endedOnB)
        {
            if (!_engine.Settings.CrossfaderAutoStopPfl) return;
            var entered = (endedOnB ? _cmbXfB.SelectedItem : _cmbXfA.SelectedItem) as CrossfaderSource;
            if (entered != null && !string.IsNullOrEmpty(entered.DeviceId))
            {
                if (_engine.StopPflForOutputDevice(entered.DeviceId))
                    RefreshAllBusRoleBadges();
            }
        }

        private record DeviceComboItem(string? Id, string Label)
        {
            public override string ToString() => Label;
        }

        private void PopulateBusCombos()
        {
            _updatingBusCombos = true;
            try
            {
                _cmbMainOut.Items.Clear();
                _cmbCueOut.Items.Clear();
                _cmbMainOut.Items.Add(new DeviceComboItem(null, "-- Neselectata --"));
                _cmbCueOut.Items.Add(new DeviceComboItem(null, "-- Oprit / Neselectata --"));

                int mainIdx = 0, cueIdx = 0;
                int i = 1;
                foreach (var st in _outputStrips.Where(s => s.Device.IsActive))
                {
                    var cfg = _engine.Settings.GetOrCreateOutput(st.Device.Id);
                    string name = string.IsNullOrWhiteSpace(cfg.CustomName) ? st.Device.Name : cfg.CustomName;
                    var item = new DeviceComboItem(st.Device.Id, name);
                    _cmbMainOut.Items.Add(item);
                    _cmbCueOut.Items.Add(item);
                    if (st.Device.Id == _engine.Settings.MainOutputDeviceId) mainIdx = i;
                    if (st.Device.Id == _engine.Settings.CueDeviceId) cueIdx = i;
                    i++;
                }

                _cmbMainOut.SelectedIndex = mainIdx;
                _cmbCueOut.SelectedIndex = cueIdx;
            }
            finally { _updatingBusCombos = false; }
        }

        private void RefreshAllBusRoleBadges()
        {
            foreach (var st in _outputStrips) st.RefreshBusRoles();
            foreach (var st in _inputStrips) st.RefreshPflStyle();
            int cnt = _engine.ActivePflCount;
            _btnClearPfl.Text = cnt > 0 ? $"Stop PFL ({cnt})" : "PFL: OPRIT";
            _btnClearPfl.BackColor = cnt > 0 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(30, 41, 59);
            _btnClearPfl.ForeColor = cnt > 0 ? Color.Black : Color.White;
        }

        private static Button MakeWinBtn(string text, Color bg)
        {
            return new Button
            {
                Text = text,
                Size = new Size(34, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = new Padding(2, 0, 2, 0)
            };
        }

        private static Button MakeMiniBtn(string text, int w, Color bg)
        {
            return new Button
            {
                Text = text,
                Size = new Size(w, 20),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 6.6f, FontStyle.Bold),
                Margin = new Padding(1, 1, 2, 1),
                Padding = new Padding(0)
            };
        }

        private static ComboBox MakeMiniCombo(int w, Color fg)
        {
            return new ComboBox
            {
                Width = w,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(2, 6, 23),
                ForeColor = fg,
                Font = new Font("Segoe UI", 6.6f, FontStyle.Bold),
                Margin = new Padding(1, 1, 2, 1)
            };
        }

        private static Button MakeToolBtn(string text, int w)
        {
            return new Button
            {
                Text = text,
                Size = new Size(w, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Margin = new Padding(0, 1, 5, 0)
            };
        }
    }
}
