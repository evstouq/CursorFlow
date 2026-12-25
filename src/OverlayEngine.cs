using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CursorFlowApp
{
    public class OverlayForm : Form
    {
        private const int HOTKEY_ID = 0x1F01;
        private readonly Settings _settings;
        private readonly object _renderLock = new object();

        private Thread _renderThread;
        private volatile bool _running = false;
        private volatile bool _forceRedraw = true;
        private volatile bool _refreshRequested = false;
        private IntPtr _hwnd = IntPtr.Zero;

        private Bitmap _canvas;
        private IntPtr _memDc = IntPtr.Zero;
        private IntPtr _hBitmap = IntPtr.Zero;
        private IntPtr _oldBitmap = IntPtr.Zero;
        private IntPtr _dibBits = IntPtr.Zero;
        private int _canvasSize = 160;

        private bool _cursorsHidden = false;
        private bool _gameAutoPaused = false;
        private bool _shellOverlayPaused = false;
        private int _cachedFps = 144;
        private double _lastFpsRefresh = -10.0;
        private IntPtr _hArrow;
        private IntPtr _hHand;
        private IntPtr _hIBeam;
        private IntPtr _hAppStarting;

        private static readonly HashSet<string> DesktopAppExclusions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "opera", "brave", "browser", "vivaldi", "yandex", "arc",
            "discord", "discordptb", "discordcanary", "antigravity", "electron", "code", "cursor", "windsurf",
            "telegram", "whatsapp", "slack", "spotify", "notion", "figma", "obsidian", "steamwebhelper", "steam",
            "explorer", "arke", "glint", "rustyfiles", "files", "windowsterminal", "wt", "powershell", "cmd",
            "vlc", "mpv", "potplayermini64", "obs64", "sharex", "snippingtool", "screenclippinghost",
            "cursorflow", "taskmgr", "argus", "applicationframehost", "searchhost", "shellexperiencehost"
        };

        public event Action<bool> ActiveStateChanged;

        public OverlayForm(Settings settings)
        {
            _settings = settings;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(0, 0, _canvasSize, _canvasSize);
            TopMost = true;

            CaptureSystemCursorHandles();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style = Native.WS_POPUP;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _hwnd = Handle;
            Native.RegisterHotKey(_hwnd, HOTKEY_ID, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, Native.VK_M);
            ApplyCaptureAffinity();

            if (_settings.Enabled)
            {
                HideSystemCursors();
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            }
            else
            {
                Native.ShowWindow(_hwnd, Native.SW_HIDE);
            }

            _running = true;
            _renderThread = new Thread(RenderLoop);
            _renderThread.IsBackground = true;
            _renderThread.Priority = ThreadPriority.AboveNormal;
            _renderThread.Name = "CursorFlowRenderThread";
            _renderThread.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                SetEnabled(!_settings.Enabled);
                return;
            }
            if (m.Msg == Native.WM_QUERYENDSESSION || m.Msg == Native.WM_ENDSESSION)
            {
                RestoreSystemCursors();
            }
            base.WndProc(ref m);
        }

        public void ApplyCaptureAffinity()
        {
            if (_hwnd == IntPtr.Zero) return;
            try
            {
                uint affinity = _settings.HideFromCapture ? Native.WDA_EXCLUDEFROMCAPTURE : Native.WDA_NONE;
                Native.SetWindowDisplayAffinity(_hwnd, affinity);
            }
            catch { }
        }

        public void RefreshAppearance()
        {
            ApplyCaptureAffinity();
            _refreshRequested = true;
            _forceRedraw = true;
        }

        public void SetEnabled(bool enabled)
        {
            if (_settings.Enabled == enabled) return;
            _settings.Enabled = enabled;
            _settings.Save();
            if (enabled)
            {
                if (!_gameAutoPaused && !_shellOverlayPaused)
                {
                    Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
                    HideSystemCursors();
                }
                _forceRedraw = true;
            }
            else
            {
                RestoreSystemCursors();
                Native.ShowWindow(_hwnd, Native.SW_HIDE);
            }
            if (ActiveStateChanged != null) ActiveStateChanged(enabled);
        }

        private int ComputeCanvasSize()
        {
            int needed = (int)Math.Ceiling(_settings.Size * 3.6f + 48f);
            if (needed < 128) needed = 128;
            if (needed > 340) needed = 340;
            if (needed % 2 != 0) needed++;
            return needed;
        }

        private void AllocateCanvas(int size)
        {
            ReleaseCanvas();
            _canvasSize = size;
            _canvas = new Bitmap(size, size, PixelFormat.Format32bppPArgb);

            Native.BITMAPINFO bmi = new Native.BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = size;
            bmi.bmiHeader.biHeight = -size;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0;

            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            _memDc = Native.CreateCompatibleDC(screenDc);
            _hBitmap = Native.CreateDIBSection(screenDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
            _oldBitmap = Native.SelectObject(_memDc, _hBitmap);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
            _forceRedraw = true;
        }

        private void ReleaseCanvas()
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero)
                {
                    Native.SelectObject(_memDc, _oldBitmap);
                    _oldBitmap = IntPtr.Zero;
                }
                Native.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            if (_hBitmap != IntPtr.Zero)
            {
                Native.DeleteObject(_hBitmap);
                _hBitmap = IntPtr.Zero;
            }
            _dibBits = IntPtr.Zero;
            if (_canvas != null)
            {
                _canvas.Dispose();
                _canvas = null;
            }
        }

        private void CaptureSystemCursorHandles()
        {
            _hArrow = Native.LoadCursor(IntPtr.Zero, Native.IDC_ARROW);
            _hHand = Native.LoadCursor(IntPtr.Zero, Native.IDC_HAND);
            _hIBeam = Native.LoadCursor(IntPtr.Zero, Native.IDC_IBEAM);
            _hAppStarting = Native.LoadCursor(IntPtr.Zero, Native.IDC_APPSTARTING);
        }

        private static IntPtr CreateBlankCursor()
        {
            byte[] bits = new byte[256];
            for (int i = 0; i < 128; i++) bits[i] = 0xFF;
            IntPtr hMask = Native.CreateBitmap(32, 64, 1, 1, bits);
            if (hMask == IntPtr.Zero) return IntPtr.Zero;

            Native.ICONINFO ii = new Native.ICONINFO();
            ii.fIcon = false;
            ii.xHotspot = 0;
            ii.yHotspot = 0;
            ii.hbmMask = hMask;
            ii.hbmColor = IntPtr.Zero;

            IntPtr hCur = Native.CreateIconIndirect(ref ii);
            Native.DeleteObject(hMask);
            return hCur;
        }

        public void HideSystemCursors()
        {
            lock (_renderLock)
            {
                if (_cursorsHidden) return;
                try
                {
                    CaptureSystemCursorHandles();
                    IntPtr blank = CreateBlankCursor();
                    if (blank != IntPtr.Zero)
                    {
                        IntPtr c1 = Native.CopyIcon(blank);
                        bool ok1 = (c1 != IntPtr.Zero) && Native.SetSystemCursor(c1, Native.OCR_NORMAL);
                        IntPtr c2 = Native.CopyIcon(blank);
                        if (c2 != IntPtr.Zero) Native.SetSystemCursor(c2, Native.OCR_HAND);
                        IntPtr c3 = Native.CopyIcon(blank);
                        if (c3 != IntPtr.Zero) Native.SetSystemCursor(c3, Native.OCR_IBEAM);
                        IntPtr c4 = Native.CopyIcon(blank);
                        if (c4 != IntPtr.Zero) Native.SetSystemCursor(c4, Native.OCR_APPSTARTING);
                        Native.DestroyCursor(blank);
                        _cursorsHidden = ok1;
                    }
                }
                catch { }
            }
        }

        public void RestoreSystemCursors()
        {
            lock (_renderLock)
            {
                try
                {
                    Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                    _cursorsHidden = false;
                }
                catch { }
            }
        }

        private bool IsFullscreenGameActive()
        {
            try
            {
                int quns;
                if (Native.SHQueryUserNotificationState(out quns) == 0)
                {
                    if (quns == Native.QUNS_RUNNING_D3D_FULL_SCREEN)
                        return true;
                }

                IntPtr fg = Native.GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == _hwnd) return false;

                // Maximized desktop apps (Discord, Antigravity, VS Code, etc.) are ZOOMED — never treat them as fullscreen games!
                if (Native.IsZoomed(fg)) return false;

                StringBuilder cls = new StringBuilder(64);
                Native.GetClassName(fg, cls, cls.Capacity);
                string className = cls.ToString();
                if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" ||
                    className == "Shell_SecondaryTrayWnd" || className == "Chrome_WidgetWin_1")
                    return false;

                Native.RECT rc;
                if (!Native.GetWindowRect(fg, out rc)) return false;
                IntPtr hMon = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST);
                Native.MONITORINFO mi = new Native.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                if (!Native.GetMonitorInfo(hMon, ref mi)) return false;

                bool coversMonitor = (rc.Left <= mi.rcMonitor.Left &&
                                      rc.Top <= mi.rcMonitor.Top &&
                                      rc.Right >= mi.rcMonitor.Right &&
                                      rc.Bottom >= mi.rcMonitor.Bottom);
                if (!coversMonitor) return false;

                uint pid;
                Native.GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return false;
                try
                {
                    using (Process proc = Process.GetProcessById((int)pid))
                    {
                        string name = proc.ProcessName;
                        if (DesktopAppExclusions.Contains(name)) return false;
                        return true;
                    }
                }
                catch
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static readonly HashSet<string> ShellProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "openwith", "pickerhost", "shellexperiencehost", "startmenuexperiencehost",
            "searchhost", "textinputhost", "lockapp", "shellhost", "crossdeviceresume"
        };

        private static bool IsShellClassName(string c)
        {
            if (string.IsNullOrEmpty(c)) return false;
            if (c == "#32768" ||
                c == "XamlExplorerHostIslandWindow" ||
                c == "MultitaskingViewFrame" ||
                c == "TaskSwitcherWnd" ||
                c == "TaskSwitcherOverlayWnd" ||
                c == "ForegroundStaging" ||
                c == "Windows.UI.Core.CoreWindow" ||
                c == "Windows.UI.Popup" ||
                c == "PopupHost" ||
                c == "Shell_TrayWnd" ||
                c == "Shell_SecondaryTrayWnd" ||
                c == "TaskListThumbnailWnd" ||
                c == "NotifyIconOverflowWindow" ||
                c == "TopLevelWindowForOverflowXamlIsland" ||
                c == "TaskListOverlayWnd" ||
                c == "Shell_InputSwitchTopLevelWindow" ||
                c == "ControlCenterWindow" ||
                c == "Chrome_WidgetWin_2" ||
                c == "MozillaDropShadowWindowClass")
                return true;

            // Qt popup menus / context menus (Telegram Desktop, etc.)
            if (c.IndexOf("Qt", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (c.IndexOf("Popup", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 c.IndexOf("ToolSaveBits", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;

            return false;
        }

        private static bool IsShellProcess(IntPtr hwnd)
        {
            try
            {
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return false;
                using (Process proc = Process.GetProcessById((int)pid))
                {
                    return ShellProcessNames.Contains(proc.ProcessName);
                }
            }
            catch
            {
                return false;
            }
        }

        private bool IsWindowShellOrTaskbar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || hwnd == _hwnd) return false;
            StringBuilder cls = new StringBuilder(96);
            Native.GetClassName(hwnd, cls, cls.Capacity);
            if (IsShellClassName(cls.ToString())) return true;

            IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOT);
            IntPtr checkRoot = (root != IntPtr.Zero && root != _hwnd) ? root : hwnd;
            if (checkRoot != hwnd)
            {
                cls.Length = 0;
                Native.GetClassName(checkRoot, cls, cls.Capacity);
                if (IsShellClassName(cls.ToString())) return true;
            }

            if (IsShellProcess(checkRoot)) return true;
            return false;
        }

        private bool IsWindowAboveOverlay(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || hwnd == _hwnd || _hwnd == IntPtr.Zero) return false;
            IntPtr root = Native.GetAncestor(hwnd, Native.GA_ROOT);
            IntPtr target = (root != IntPtr.Zero && root != _hwnd) ? root : hwnd;
            if (target == _hwnd) return false;

            long exStyle = Native.GetWindowLongPtr(target, Native.GWL_EXSTYLE).ToInt64();
            if ((exStyle & Native.WS_EX_TOPMOST) == 0) return false;

            // Walk upward in Z-order from our overlay (bounded for 0% CPU overhead)
            IntPtr cur = _hwnd;
            for (int i = 0; i < 24; i++)
            {
                cur = Native.GetWindow(cur, Native.GW_HWNDPREV);
                if (cur == IntPtr.Zero) break;
                if (cur == target || cur == hwnd) return true;
            }
            return false;
        }

        private bool IsSystemShellOverlayActive()
        {
            try
            {
                // Immediate check if Alt+Tab is being held
                bool altDown = (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                bool tabDown = (Native.GetAsyncKeyState(Native.VK_TAB) & 0x8000) != 0;
                if (altDown && tabDown) return true;

                // Foreground shell overlays (Alt+Tab, Start Menu, Search, Open With, Quick Settings)
                IntPtr fg = Native.GetForegroundWindow();
                if (IsWindowShellOrTaskbar(fg)) return true;

                // Window directly under cursor (taskbar, Windhawk, thumbnail previews, Telegram/Win32/Qt context menus, Open With)
                Native.POINT pt;
                if (Native.GetCursorPos(out pt))
                {
                    IntPtr under = Native.WindowFromPoint(pt);
                    if (IsWindowShellOrTaskbar(under)) return true;

                    // Any topmost popup/overlay currently rendered above our overlay window
                    if (!_shellOverlayPaused && IsWindowAboveOverlay(under)) return true;
                }
            }
            catch { }
            return false;
        }

        private CursorKind DetectCursorKind()
        {
            Native.CURSORINFO ci = new Native.CURSORINFO();
            ci.cbSize = Marshal.SizeOf(typeof(Native.CURSORINFO));
            if (!Native.GetCursorInfo(ref ci)) return CursorKind.Arrow;
            if ((ci.flags & Native.CURSOR_SHOWING) == 0) return CursorKind.NativeFallback;

            if (ci.hCursor == _hArrow || ci.hCursor == _hAppStarting) return CursorKind.Arrow;
            if (ci.hCursor == _hHand) return CursorKind.Hand;
            if (ci.hCursor == _hIBeam) return CursorKind.IBeam;
            return CursorKind.NativeFallback;
        }

        private void RenderLoop()
        {
            Stopwatch sw = Stopwatch.StartNew();
            AllocateCanvas(ComputeCanvasSize());

            bool highResTimer = false;
            double lastTime = sw.Elapsed.TotalSeconds;
            double lastActiveTime = lastTime;
            double lastGameCheck = 0;
            double lastShellCheck = 0;

            int lastMouseX = 0, lastMouseY = 0;
            bool initialized = false;

            float smoothVx = 0f, smoothVy = 0f;
            float angle = 0f, angleVel = 0f;
            float scale = 1f, scaleVel = 0f;
            float opacity = 1f;

            CursorKind lastKind = CursorKind.Arrow;
            int lastFrameIdx = -1;
            int lastDrawnX = int.MinValue, lastDrawnY = int.MinValue;
            float lastDrawnAngle = 999f, lastDrawnScale = 999f;
            byte lastDrawnAlpha = 0;
            int frameCounter = 0;
            _cachedFps = _settings.EffectiveFps();
            _lastFpsRefresh = lastTime;

            try
            {
                while (_running)
                {
                    try
                    {
                        double frameStart = sw.Elapsed.TotalSeconds;

                    if (!_settings.Enabled)
                    {
                        if (highResTimer) { Native.timeEndPeriod(1); highResTimer = false; }
                        Thread.Sleep(35);
                        lastTime = sw.Elapsed.TotalSeconds;
                        continue;
                    }

                    // Check fullscreen game state ~2.5 times per second
                    if (frameStart - lastGameCheck >= 0.4)
                    {
                        lastGameCheck = frameStart;
                        bool inGame = _settings.AutoPauseGames && IsFullscreenGameActive();
                        if (inGame && !_gameAutoPaused)
                        {
                            _gameAutoPaused = true;
                            RestoreSystemCursors();
                            Native.ShowWindow(_hwnd, Native.SW_HIDE);
                            if (highResTimer) { Native.timeEndPeriod(1); highResTimer = false; }
                        }
                        else if (!inGame && _gameAutoPaused)
                        {
                            _gameAutoPaused = false;
                            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
                            HideSystemCursors();
                            _forceRedraw = true;
                            lastActiveTime = frameStart;
                            opacity = 1f;
                        }
                    }

                    if (_gameAutoPaused)
                    {
                        Thread.Sleep(50);
                        lastTime = sw.Elapsed.TotalSeconds;
                        continue;
                    }

                    // Check Alt+Tab / Start Menu / Taskbar / Thumbnail previews (~20 times/sec, ~0% CPU)
                    if (frameStart - lastShellCheck >= 0.05)
                    {
                        lastShellCheck = frameStart;
                        bool shellActive = IsSystemShellOverlayActive();
                        if (shellActive && !_shellOverlayPaused)
                        {
                            _shellOverlayPaused = true;
                            RestoreSystemCursors();
                            Native.ShowWindow(_hwnd, Native.SW_HIDE);
                            if (highResTimer) { Native.timeEndPeriod(1); highResTimer = false; }
                        }
                        else if (!shellActive && _shellOverlayPaused)
                        {
                            _shellOverlayPaused = false;
                            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
                            HideSystemCursors();
                            _forceRedraw = true;
                            lastActiveTime = frameStart;
                            opacity = 1f;
                        }
                    }

                    if (_shellOverlayPaused)
                    {
                        Thread.Sleep(35);
                        lastTime = sw.Elapsed.TotalSeconds;
                        continue;
                    }

                    if (_refreshRequested)
                    {
                        _refreshRequested = false;
                        int needed = ComputeCanvasSize();
                        if (needed != _canvasSize) AllocateCanvas(needed);
                        _cachedFps = _settings.EffectiveFps();
                        _lastFpsRefresh = frameStart;
                        lastActiveTime = frameStart;
                        lastFrameIdx = -1;
                        opacity = 1f;
                        _forceRedraw = true;
                    }
                    else if (frameStart - _lastFpsRefresh >= 5.0)
                    {
                        _cachedFps = _settings.EffectiveFps();
                        _lastFpsRefresh = frameStart;
                    }

                    float dt = (float)(frameStart - lastTime);
                    lastTime = frameStart;
                    if (dt < 0.0005f) dt = 0.004f;
                    if (dt > 0.04f) dt = 0.04f;

                    Native.POINT pt;
                    if (!Native.GetCursorPos(out pt))
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    if (!initialized)
                    {
                        lastMouseX = pt.x;
                        lastMouseY = pt.y;
                        initialized = true;
                    }

                    int dx = pt.x - lastMouseX;
                    int dy = pt.y - lastMouseY;
                    lastMouseX = pt.x;
                    lastMouseY = pt.y;

                    bool lmb = (Native.GetAsyncKeyState(Native.VK_LBUTTON) & 0x8000) != 0;
                    bool rmb = (Native.GetAsyncKeyState(Native.VK_RBUTTON) & 0x8000) != 0;
                    bool moved = (dx != 0 || dy != 0);
                    bool clicked = (lmb || rmb);

                    if (moved || clicked) lastActiveTime = frameStart;

                    CursorKind kind = DetectCursorKind();

                    double idleTime = frameStart - lastActiveTime;
                    float targetOpacity = 1f;
                    if (kind == CursorKind.NativeFallback) targetOpacity = 0f;
                    else if (_settings.AutoHide && idleTime >= _settings.AutoHideSeconds) targetOpacity = 0f;

                    if (targetOpacity > opacity)
                        opacity = Math.Min(1f, opacity + dt / 0.10f);
                    else if (targetOpacity < opacity)
                        opacity = Math.Max(0f, opacity - dt / (kind == CursorKind.NativeFallback ? 0.04f : 0.30f));

                    // Smooth velocity for silky 144Hz+ tilt
                    float instVx = dx / dt;
                    float instVy = dy / dt;
                    float velBlend = 1f - (float)Math.Exp(-dt * 26.0);
                    smoothVx += (instVx - smoothVx) * velBlend;
                    smoothVy += (instVy - smoothVy) * velBlend;
                    if (Math.Abs(smoothVx) < 3f) smoothVx = 0f;
                    if (Math.Abs(smoothVy) < 3f) smoothVy = 0f;

                    float tiltScale = _settings.TiltStrength * 0.0155f;
                    float targetAngle = 0f;
                    if (kind != CursorKind.IBeam)
                        targetAngle = Settings.Clamp((smoothVx + smoothVy * 0.16f) * tiltScale, -_settings.MaxAngle, _settings.MaxAngle);
                    else
                        targetAngle = Settings.Clamp(smoothVx * tiltScale * 0.35f, -7f, 7f);

                    float angAccel = _settings.Stiffness * (targetAngle - angle) - _settings.Damping * angleVel;
                    angleVel += angAccel * dt;
                    angle += angleVel * dt;
                    if (Math.Abs(angle) < 0.02f && Math.Abs(angleVel) < 0.1f && Math.Abs(targetAngle) < 0.02f)
                    {
                        angle = 0f;
                        angleVel = 0f;
                    }

                    float targetScale = (_settings.ClickSquish && clicked) ? 0.89f : 1.0f;
                    float scaleAccel = 380f * (targetScale - scale) - 25f * scaleVel;
                    scaleVel += scaleAccel * dt;
                    scale += scaleVel * dt;
                    if (Math.Abs(scale - targetScale) < 0.001f && Math.Abs(scaleVel) < 0.008f)
                    {
                        scale = targetScale;
                        scaleVel = 0f;
                    }

                    bool animating = moved ||
                                     Math.Abs(angle) > 0.02f || Math.Abs(angleVel) > 0.1f ||
                                     Math.Abs(scale - 1.0f) > 0.0015f || Math.Abs(scaleVel) > 0.008f ||
                                     Math.Abs(opacity - targetOpacity) > 0.004f;

                    byte alphaByte = (byte)Settings.Clamp(opacity * 255f, 0f, 255f);

                    int msUntilNextGifFrame = 0;
                    int customFrameIdx = 0;
                    bool customAnimated = (kind != CursorKind.NativeFallback && alphaByte > 0) && CursorRenderer.IsCustomAnimated(kind, _settings);
                    if (customAnimated)
                    {
                        customFrameIdx = CursorRenderer.GetCustomFrameIndex(kind, _settings, frameStart * 1000.0, out msUntilNextGifFrame);
                    }

                    bool redrawShape = _forceRedraw ||
                                       kind != lastKind ||
                                       (customAnimated && customFrameIdx != lastFrameIdx) ||
                                       Math.Abs(angle - lastDrawnAngle) > 0.14f ||
                                       Math.Abs(scale - lastDrawnScale) > 0.005f;

                    bool alphaChanged = (alphaByte != lastDrawnAlpha);
                    bool posChanged = (pt.x != lastDrawnX || pt.y != lastDrawnY);

                    if (!(alphaByte == 0 && lastDrawnAlpha == 0 && !_forceRedraw) && (redrawShape || alphaChanged || posChanged) && _dibBits != IntPtr.Zero && _memDc != IntPtr.Zero && _canvas != null)
                    {
                        if (redrawShape)
                        {
                            using (Graphics g = Graphics.FromImage(_canvas))
                            {
                                g.CompositingMode = CompositingMode.SourceCopy;
                                g.Clear(Color.Transparent);
                                g.CompositingMode = CompositingMode.SourceOver;

                                if (kind != CursorKind.NativeFallback)
                                {
                                    float half = _canvasSize * 0.5f;
                                    CursorRenderer.DrawCursor(g, kind, _settings, half, half, angle, scale, customFrameIdx);
                                }
                            }

                            Rectangle rect = new Rectangle(0, 0, _canvasSize, _canvasSize);
                            BitmapData bd = _canvas.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                            try
                            {
                                int bytes = bd.Stride * _canvasSize;
                                Native.CopyMemory(_dibBits, bd.Scan0, (UIntPtr)bytes);
                            }
                            finally
                            {
                                _canvas.UnlockBits(bd);
                            }

                            _forceRedraw = false;
                            lastKind = kind;
                            lastFrameIdx = customFrameIdx;
                            lastDrawnAngle = angle;
                            lastDrawnScale = scale;
                        }

                        int halfInt = _canvasSize / 2;
                        Native.POINT dst = new Native.POINT { x = pt.x - halfInt, y = pt.y - halfInt };
                        Native.SIZE sz = new Native.SIZE { cx = _canvasSize, cy = _canvasSize };
                        Native.POINT src = new Native.POINT { x = 0, y = 0 };
                        Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION
                        {
                            BlendOp = Native.AC_SRC_OVER,
                            BlendFlags = 0,
                            SourceConstantAlpha = alphaByte,
                            AlphaFormat = Native.AC_SRC_ALPHA
                        };

                        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
                        if (screenDc != IntPtr.Zero)
                        {
                            Native.UpdateLayeredWindow(_hwnd, screenDc, ref dst, ref sz, _memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
                            Native.ReleaseDC(IntPtr.Zero, screenDc);
                        }

                        lastDrawnX = pt.x;
                        lastDrawnY = pt.y;
                        lastDrawnAlpha = alphaByte;
                    }

                    frameCounter++;
                    if (animating && (frameCounter % 90 == 0))
                    {
                        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                    }

                    if (animating)
                    {
                        if (!highResTimer) { Native.timeBeginPeriod(1); highResTimer = true; }
                        double targetFrame = 1.0 / Math.Max(60, _cachedFps);
                        double elapsed = sw.Elapsed.TotalSeconds - frameStart;
                        double remaining = targetFrame - elapsed;
                        int sleepMs = (int)Math.Floor(remaining * 1000.0);
                        if (sleepMs < 1) sleepMs = 1;
                        Thread.Sleep(sleepMs);
                    }
                    else if (customAnimated && msUntilNextGifFrame > 0)
                    {
                        if (highResTimer) { Native.timeEndPeriod(1); highResTimer = false; }
                        int sleepMs = Math.Max(16, Math.Min(32, msUntilNextGifFrame));
                        Thread.Sleep(sleepMs);
                    }
                    else
                    {
                        if (highResTimer) { Native.timeEndPeriod(1); highResTimer = false; }
                        Thread.Sleep(24);
                    }
                    }
                    catch
                    {
                        Thread.Sleep(16);
                    }
                }
            }
            finally
            {
                if (highResTimer) Native.timeEndPeriod(1);
                ReleaseCanvas();
                RestoreSystemCursors();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _running = false;
            if (_renderThread != null && _renderThread.IsAlive)
            {
                _renderThread.Join(800);
            }
            if (_hwnd != IntPtr.Zero)
            {
                Native.UnregisterHotKey(_hwnd, HOTKEY_ID);
            }
            RestoreSystemCursors();
            base.OnFormClosing(e);
        }
    }
}
