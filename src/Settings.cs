using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CursorFlowApp
{
    public enum CursorStyle
    {
        Minimal = 0,
        MacOS = 1,
        Modern = 2,
        Stealth = 3
    }

    public enum CursorKind
    {
        Arrow = 0,
        Hand = 1,
        IBeam = 2,
        NativeFallback = 3
    }

    public enum ThemeMode
    {
        SteamPulse = 0,
        Dark = 1,
        Light = 2,
        System = 3
    }

    public class ThemePalette
    {
        public bool IsDark;
        public Color WindowBg;
        public Color CardBg;
        public Color CardBorder;
        public Color ControlBg;
        public Color ControlHover;
        public Color Accent;
        public Color AccentHover;
        public Color AccentSoft;
        public Color AccentText;
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TrackBg;
        public Color PreviewBg;

        public static ThemePalette ForMode(ThemeMode mode)
        {
            if (mode == ThemeMode.System)
            {
                mode = IsSystemLightTheme() ? ThemeMode.Light : ThemeMode.Dark;
            }

            if (mode == ThemeMode.SteamPulse)
            {
                // Refined warm dark charcoal + muted terracotta/amber accent (classier, softer than neon orange)
                return new ThemePalette
                {
                    IsDark = true,
                    WindowBg = Color.FromArgb(16, 16, 19),
                    CardBg = Color.FromArgb(24, 24, 29),
                    CardBorder = Color.FromArgb(40, 40, 48),
                    ControlBg = Color.FromArgb(34, 34, 41),
                    ControlHover = Color.FromArgb(46, 46, 55),
                    Accent = Color.FromArgb(228, 108, 48),
                    AccentHover = Color.FromArgb(242, 126, 66),
                    AccentSoft = Color.FromArgb(46, 228, 108, 48),
                    AccentText = Color.White,
                    TextPrimary = Color.FromArgb(242, 240, 238),
                    TextSecondary = Color.FromArgb(154, 152, 160),
                    TrackBg = Color.FromArgb(48, 47, 55),
                    PreviewBg = Color.FromArgb(20, 20, 24)
                };
            }

            if (mode == ThemeMode.Light)
            {
                return new ThemePalette
                {
                    IsDark = false,
                    WindowBg = Color.FromArgb(243, 244, 248),
                    CardBg = Color.FromArgb(255, 255, 255),
                    CardBorder = Color.FromArgb(224, 227, 234),
                    ControlBg = Color.FromArgb(236, 238, 244),
                    ControlHover = Color.FromArgb(226, 229, 238),
                    Accent = Color.FromArgb(37, 99, 235),
                    AccentHover = Color.FromArgb(59, 130, 246),
                    AccentSoft = Color.FromArgb(36, 37, 99, 235),
                    AccentText = Color.White,
                    TextPrimary = Color.FromArgb(22, 24, 30),
                    TextSecondary = Color.FromArgb(106, 112, 128),
                    TrackBg = Color.FromArgb(216, 220, 230),
                    PreviewBg = Color.FromArgb(235, 237, 244)
                };
            }

            // Neutral Onyx Dark theme with clean white accent
            return new ThemePalette
            {
                IsDark = true,
                WindowBg = Color.FromArgb(18, 18, 20),       // #121214
                CardBg = Color.FromArgb(26, 26, 30),         // #1A1A1E
                CardBorder = Color.FromArgb(43, 43, 49),     // #2B2B31
                ControlBg = Color.FromArgb(36, 36, 41),      // #242429
                ControlHover = Color.FromArgb(46, 46, 53),   // #2E2E35
                Accent = Color.FromArgb(242, 243, 245),      // #F2F3F5 clean white
                AccentHover = Color.FromArgb(255, 255, 255), // #FFFFFF
                AccentSoft = Color.FromArgb(40, 255, 255, 255),
                AccentText = Color.FromArgb(18, 18, 20),     // #121214 readable dark text on white accent
                TextPrimary = Color.FromArgb(242, 243, 245), // #F2F3F5
                TextSecondary = Color.FromArgb(148, 155, 164), // #949BA4
                TrackBg = Color.FromArgb(49, 51, 56),        // #313338
                PreviewBg = Color.FromArgb(22, 22, 26)
            };
        }

        private static bool IsSystemLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v is int) return ((int)v) != 0;
                    }
                }
            }
            catch { }
            return false;
        }
    }

    public static class UiFonts
    {
        private static PrivateFontCollection _pfcMed;
        private static PrivateFontCollection _pfcBold;
        private static FontFamily _medFamily;
        private static FontFamily _boldFamily;
        private static bool _init = false;

        private static void EnsureLoaded()
        {
            if (_init) return;
            _init = true;
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "fonts");
                string medPath = Path.Combine(dir, "Ubuntu-Medium.ttf");
                string boldPath = Path.Combine(dir, "Ubuntu-Bold.ttf");
                if (File.Exists(medPath))
                {
                    _pfcMed = new PrivateFontCollection();
                    _pfcMed.AddFontFile(medPath);
                    if (_pfcMed.Families.Length > 0) _medFamily = _pfcMed.Families[0];
                }
                if (File.Exists(boldPath))
                {
                    _pfcBold = new PrivateFontCollection();
                    _pfcBold.AddFontFile(boldPath);
                    if (_pfcBold.Families.Length > 0) _boldFamily = _pfcBold.Families[0];
                }
            }
            catch { }
        }

        public static Font Make(float size, FontStyle style)
        {
            EnsureLoaded();
            if ((style & FontStyle.Bold) != 0 && _boldFamily != null)
            {
                try { return new Font(_boldFamily, size, FontStyle.Bold); } catch { }
                try { return new Font(_boldFamily, size, FontStyle.Regular); } catch { }
            }
            if (_medFamily != null)
            {
                try { return new Font(_medFamily, size, FontStyle.Regular); } catch { }
            }
            return new Font("Segoe UI", size, style);
        }
    }

    public class LanguageInfo
    {
        public string Code;
        public string Name;
        public override string ToString() { return Name; }
    }

    public static class Loc
    {
        private static Dictionary<string, string> _strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _fallback = BuildFallbackRu();

        public static string LocalesDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "locales"); }
        }

        public static List<LanguageInfo> DiscoverLanguages()
        {
            List<LanguageInfo> list = new List<LanguageInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (Directory.Exists(LocalesDir))
                {
                    string[] files = Directory.GetFiles(LocalesDir, "*.lang");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (string file in files)
                    {
                        string code = Path.GetFileNameWithoutExtension(file);
                        string name = code.ToUpperInvariant();
                        try
                        {
                            foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                            {
                                if (line.StartsWith("lang.name=", StringComparison.OrdinalIgnoreCase))
                                {
                                    name = line.Substring("lang.name=".Length).Trim();
                                    break;
                                }
                            }
                        }
                        catch { }
                        if (seen.Add(code))
                        {
                            list.Add(new LanguageInfo { Code = code, Name = name });
                        }
                    }
                }
            }
            catch { }

            if (seen.Add("ru")) list.Add(new LanguageInfo { Code = "ru", Name = "Русский" });
            return list;
        }

        public static void Load(string langCode)
        {
            _strings = new Dictionary<string, string>(_fallback, StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(langCode)) langCode = "ru";
            string path = Path.Combine(LocalesDir, langCode + ".lang");
            if (!File.Exists(path)) return;
            try
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    _strings[k] = v;
                }
            }
            catch { }
        }

        public static string T(string key)
        {
            string val;
            if (_strings.TryGetValue(key, out val)) return val;
            if (_fallback.TryGetValue(key, out val)) return val;
            return key;
        }

        private static Dictionary<string, string> BuildFallbackRu()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            d["app.title"] = "CursorFlow";
            d["app.subtitle"] = "Плавный курсор с физикой маятника · Пауза: Ctrl+Alt+M";
            d["app.status"] = "v1.0 · Open Source";
            d["app.enabled"] = "Активно";
            d["app.tray.tooltip"] = "CursorFlow — плавный курсор";
            d["app.tray.settings"] = "Настройки...";
            d["app.tray.pause"] = "Пауза (Ctrl+Alt+M)";
            d["app.tray.resume"] = "Включить (Ctrl+Alt+M)";
            d["app.tray.restore"] = "Восстановить системный курсор";
            d["app.tray.exit"] = "Выход";
            d["app.already_running"] = "CursorFlow уже запущен. Иконка находится в трее около часов.";
            d["tab.appearance"] = "Внешний вид";
            d["tab.physics"] = "Физика";
            d["tab.custom"] = "Свой курсор";
            d["tab.system"] = "Система";
            d["preview.arrow"] = "Стрелка";
            d["preview.hand"] = "Рука";
            d["preview.ibeam"] = "Текст";
            d["sec.style"] = "СТИЛЬ И ФОРМА";
            d["sec.colors"] = "ЦВЕТА И ТЕНЬ";
            d["sec.motion"] = "ФИЗИКА МАЯТНИКА";
            d["sec.effects"] = "ЭФФЕКТЫ";
            d["sec.custom_cursor"] = "ПОЛЬЗОВАТЕЛЬСКИЙ КУРСОР";
            d["sec.hotspot"] = "ТОЧКА КЛИКА (HOTSPOT)";
            d["sec.theme"] = "ТЕМА И ЯЗЫК";
            d["sec.behavior"] = "ПОВЕДЕНИЕ И БЕЗОПАСНОСТЬ";
            d["lbl.style"] = "Форма курсора";
            d["lbl.size"] = "Размер";
            d["lbl.outline"] = "Толщина обводки";
            d["lbl.fill"] = "Заливка";
            d["lbl.border"] = "Обводка";
            d["lbl.swap"] = "Поменять";
            d["lbl.shadow"] = "Мягкая тень";
            d["lbl.shadow_opacity"] = "Яркость тени";
            d["lbl.tilt"] = "Сила качания";
            d["lbl.max_angle"] = "Макс. угол";
            d["lbl.stiffness"] = "Жёсткость пружины";
            d["lbl.damping"] = "Плавность затухания";
            d["lbl.squish"] = "Микро-сжатие при клике";
            d["lbl.fps"] = "Частота отрисовки";
            d["lbl.custom_slot"] = "Слот курсора";
            d["lbl.custom_file"] = "Файл (.png, .gif, .ani, .ico, .cur)";
            d["lbl.custom_none"] = "Не выбран (используется векторный)";
            d["lbl.custom_choose"] = "Выбрать файл...";
            d["lbl.custom_clear"] = "Сбросить";
            d["lbl.hotspot_x"] = "Смещение X";
            d["lbl.hotspot_y"] = "Смещение Y";
            d["lbl.custom_hint"] = "Загрузите PNG/GIF/ANI/ICO/CUR — живая анимация, физика маятника, тень и автоскрытие применятся автоматически.";
            d["lbl.theme"] = "Тема интерфейса";
            d["lbl.language"] = "Язык (папка locales/)";
            d["lbl.autohide"] = "Скрывать при бездействии";
            d["lbl.autohide_sec"] = "Таймаут скрытия";
            d["lbl.hide_capture"] = "Скрывать на скриншотах (Win+Shift+S)";
            d["lbl.autopause"] = "Автопауза в полноэкранных играх";
            d["lbl.startup"] = "Запускать вместе с Windows";
            d["style.minimal"] = "Minimal (тонкий)";
            d["style.macos"] = "macOS (классический)";
            d["style.modern"] = "Modern (Windows 11)";
            d["style.stealth"] = "Stealth (острый)";
            d["theme.steampulse"] = "SteamPulse (тёплая оранжевая)";
            d["theme.dark"] = "Тёмная";
            d["theme.light"] = "Светлая";
            d["theme.system"] = "Как в системе";
            d["btn.reset"] = "Сбросить";
            d["btn.hide"] = "Свернуть в трей";
            d["unit.px"] = "px";
            d["unit.deg"] = "°";
            d["unit.sec"] = "с";
            d["unit.hz"] = "Гц";
            return d;
        }
    }

    public class Settings
    {
        public CursorStyle Style = CursorStyle.Minimal;
        public float Size = 24f;
        public float OutlineWidth = 1.15f;
        public int FillColorArgb = unchecked((int)0xFF141518);
        public int OutlineColorArgb = unchecked((int)0xFFFFFFFF);
        public bool EnableShadow = true;
        public float ShadowOpacity = 0.28f;

        public float TiltStrength = 0.58f;
        public float MaxAngle = 22f;
        public float Stiffness = 240f;
        public float Damping = 20f;
        public bool ClickSquish = true;
        public int TargetFps = 0; // 0 = auto (monitor refresh rate, min 144)

        public string CustomArrowPath = "";
        public int CustomArrowHotX = 0;
        public int CustomArrowHotY = 0;
        public string CustomHandPath = "";
        public int CustomHandHotX = 6;
        public int CustomHandHotY = 0;
        public string CustomIBeamPath = "";
        public int CustomIBeamHotX = 12;
        public int CustomIBeamHotY = 12;

        public ThemeMode Theme = ThemeMode.SteamPulse;
        public string Language = "ru";

        public bool AutoHide = true;
        public float AutoHideSeconds = 5.0f;
        public bool HideFromCapture = true;
        public bool AutoPauseGames = true;

        public bool Enabled = true;
        public bool StartWithWindows = false;

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public string GetCustomPath(CursorKind kind)
        {
            if (kind == CursorKind.Arrow) return CustomArrowPath;
            if (kind == CursorKind.Hand) return CustomHandPath;
            if (kind == CursorKind.IBeam) return CustomIBeamPath;
            return "";
        }

        public void SetCustomPath(CursorKind kind, string path)
        {
            if (kind == CursorKind.Arrow) CustomArrowPath = path ?? "";
            else if (kind == CursorKind.Hand) CustomHandPath = path ?? "";
            else if (kind == CursorKind.IBeam) CustomIBeamPath = path ?? "";
        }

        public Point GetCustomHotspot(CursorKind kind)
        {
            if (kind == CursorKind.Arrow) return new Point(CustomArrowHotX, CustomArrowHotY);
            if (kind == CursorKind.Hand) return new Point(CustomHandHotX, CustomHandHotY);
            if (kind == CursorKind.IBeam) return new Point(CustomIBeamHotX, CustomIBeamHotY);
            return Point.Empty;
        }

        public void SetCustomHotspot(CursorKind kind, int x, int y)
        {
            if (kind == CursorKind.Arrow) { CustomArrowHotX = x; CustomArrowHotY = y; }
            else if (kind == CursorKind.Hand) { CustomHandHotX = x; CustomHandHotY = y; }
            else if (kind == CursorKind.IBeam) { CustomIBeamHotX = x; CustomIBeamHotY = y; }
        }

        public int EffectiveFps()
        {
            if (TargetFps >= 60) return TargetFps;
            int hz = Native.GetMonitorRefreshRate();
            if (hz < 120) hz = 144;
            if (hz > 240) hz = 240;
            return hz;
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = line.Substring(eq + 1).Trim();

                        int iv;
                        float fv;
                        bool bv;
                        switch (k)
                        {
                            case "style": if (int.TryParse(v, out iv)) s.Style = (CursorStyle)Math.Max(0, Math.Min(3, iv)); break;
                            case "size": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Size = Clamp(fv, 14f, 52f); break;
                            case "outline_width": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.OutlineWidth = Clamp(fv, 0.4f, 3.5f); break;
                            case "fill_color": if (int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) s.FillColorArgb = iv; break;
                            case "outline_color": if (int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out iv)) s.OutlineColorArgb = iv; break;
                            case "shadow": if (bool.TryParse(v, out bv)) s.EnableShadow = bv; break;
                            case "shadow_opacity": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.ShadowOpacity = Clamp(fv, 0f, 0.7f); break;
                            case "tilt_strength": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.TiltStrength = Clamp(fv, 0f, 1.5f); break;
                            case "max_angle": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.MaxAngle = Clamp(fv, 0f, 45f); break;
                            case "stiffness": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Stiffness = Clamp(fv, 60f, 500f); break;
                            case "damping": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.Damping = Clamp(fv, 6f, 45f); break;
                            case "click_squish": if (bool.TryParse(v, out bv)) s.ClickSquish = bv; break;
                            case "target_fps": if (int.TryParse(v, out iv)) s.TargetFps = Math.Max(0, Math.Min(240, iv)); break;
                            case "custom_arrow_path": s.CustomArrowPath = v; break;
                            case "custom_arrow_hot_x": if (int.TryParse(v, out iv)) s.CustomArrowHotX = (int)Clamp(iv, 0, 256); break;
                            case "custom_arrow_hot_y": if (int.TryParse(v, out iv)) s.CustomArrowHotY = (int)Clamp(iv, 0, 256); break;
                            case "custom_hand_path": s.CustomHandPath = v; break;
                            case "custom_hand_hot_x": if (int.TryParse(v, out iv)) s.CustomHandHotX = (int)Clamp(iv, 0, 256); break;
                            case "custom_hand_hot_y": if (int.TryParse(v, out iv)) s.CustomHandHotY = (int)Clamp(iv, 0, 256); break;
                            case "custom_ibeam_path": s.CustomIBeamPath = v; break;
                            case "custom_ibeam_hot_x": if (int.TryParse(v, out iv)) s.CustomIBeamHotX = (int)Clamp(iv, 0, 256); break;
                            case "custom_ibeam_hot_y": if (int.TryParse(v, out iv)) s.CustomIBeamHotY = (int)Clamp(iv, 0, 256); break;
                            case "theme": if (int.TryParse(v, out iv)) s.Theme = (ThemeMode)Math.Max(0, Math.Min(3, iv)); break;
                            case "language": if (!string.IsNullOrEmpty(v)) s.Language = v; break;
                            case "auto_hide": if (bool.TryParse(v, out bv)) s.AutoHide = bv; break;
                            case "auto_hide_seconds": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fv)) s.AutoHideSeconds = Clamp(fv, 0.5f, 60f); break;
                            case "hide_from_capture": if (bool.TryParse(v, out bv)) s.HideFromCapture = bv; break;
                            case "auto_pause_games": if (bool.TryParse(v, out bv)) s.AutoPauseGames = bv; break;
                            case "enabled": if (bool.TryParse(v, out bv)) s.Enabled = bv; break;
                        }
                    }
                }
            }
            catch { }
            s.StartWithWindows = IsStartupEnabled();
            return s;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("# CursorFlow v1.0 configuration");
                sb.AppendLine("style=" + (int)Style);
                sb.AppendLine("size=" + Size.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("outline_width=" + OutlineWidth.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("fill_color=" + FillColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("outline_color=" + OutlineColorArgb.ToString("X8", CultureInfo.InvariantCulture));
                sb.AppendLine("shadow=" + EnableShadow.ToString().ToLowerInvariant());
                sb.AppendLine("shadow_opacity=" + ShadowOpacity.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("tilt_strength=" + TiltStrength.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("max_angle=" + MaxAngle.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("stiffness=" + Stiffness.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("damping=" + Damping.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("click_squish=" + ClickSquish.ToString().ToLowerInvariant());
                sb.AppendLine("target_fps=" + TargetFps);
                sb.AppendLine("custom_arrow_path=" + CustomArrowPath);
                sb.AppendLine("custom_arrow_hot_x=" + CustomArrowHotX);
                sb.AppendLine("custom_arrow_hot_y=" + CustomArrowHotY);
                sb.AppendLine("custom_hand_path=" + CustomHandPath);
                sb.AppendLine("custom_hand_hot_x=" + CustomHandHotX);
                sb.AppendLine("custom_hand_hot_y=" + CustomHandHotY);
                sb.AppendLine("custom_ibeam_path=" + CustomIBeamPath);
                sb.AppendLine("custom_ibeam_hot_x=" + CustomIBeamHotX);
                sb.AppendLine("custom_ibeam_hot_y=" + CustomIBeamHotY);
                sb.AppendLine("theme=" + (int)Theme);
                sb.AppendLine("language=" + Language);
                sb.AppendLine("auto_hide=" + AutoHide.ToString().ToLowerInvariant());
                sb.AppendLine("auto_hide_seconds=" + AutoHideSeconds.ToString("0.##", CultureInfo.InvariantCulture));
                sb.AppendLine("hide_from_capture=" + HideFromCapture.ToString().ToLowerInvariant());
                sb.AppendLine("auto_pause_games=" + AutoPauseGames.ToString().ToLowerInvariant());
                sb.AppendLine("enabled=" + Enabled.ToString().ToLowerInvariant());
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("CursorFlow");
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable) key.SetValue("CursorFlow", "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue("CursorFlow", false);
                }
            }
            catch { }
        }

        public static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
