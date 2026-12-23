using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace CursorFlowApp
{
    internal sealed class CustomCursorAsset : IDisposable
    {
        public Bitmap[] Frames;
        public int[] DelaysMs;
        public int TotalDurationMs;
        public bool IsAnimated { get { return Frames != null && Frames.Length > 1 && TotalDurationMs > 0; } }
        public int SuggestedHotX = -1;
        public int SuggestedHotY = -1;
        public int Width;
        public int Height;

        public int GetFrameIndex(double elapsedMs, out int msUntilNext)
        {
            if (!IsAnimated)
            {
                msUntilNext = 0;
                return 0;
            }
            long t = ((long)Math.Floor(elapsedMs)) % TotalDurationMs;
            if (t < 0) t += TotalDurationMs;
            long acc = 0;
            for (int i = 0; i < Frames.Length; i++)
            {
                int d = DelaysMs[i];
                if (t < acc + d)
                {
                    msUntilNext = (int)Math.Max(16, (acc + d) - t);
                    return i;
                }
                acc += d;
            }
            msUntilNext = DelaysMs[0];
            return 0;
        }

        public void Dispose()
        {
            if (Frames != null)
            {
                for (int i = 0; i < Frames.Length; i++)
                {
                    if (Frames[i] != null)
                    {
                        try { Frames[i].Dispose(); } catch { }
                        Frames[i] = null;
                    }
                }
                Frames = null;
            }
        }
    }

    internal static class CursorRenderer
    {
        private const int MAX_ANIM_FRAMES = 180;
        private const int MAX_FRAME_DIM = 256;
        private const int PROP_TAG_FRAME_DELAY = 0x5100;

        private static readonly object _cacheLock = new object();
        private static readonly Dictionary<string, CustomCursorAsset> _customCache = new Dictionary<string, CustomCursorAsset>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCustomCache()
        {
            lock (_cacheLock)
            {
                foreach (CustomCursorAsset asset in _customCache.Values)
                {
                    try { asset.Dispose(); } catch { }
                }
                _customCache.Clear();
            }
        }

        public static bool TryValidateCustomFile(string path, out int suggestedHotX, out int suggestedHotY, out bool isAnimated)
        {
            suggestedHotX = -1;
            suggestedHotY = -1;
            isAnimated = false;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

            lock (_cacheLock)
            {
                CustomCursorAsset asset = GetOrLoadAssetLocked(path);
                if (asset == null || asset.Frames == null || asset.Frames.Length == 0) return false;
                suggestedHotX = asset.SuggestedHotX;
                suggestedHotY = asset.SuggestedHotY;
                isAnimated = asset.IsAnimated;
                return true;
            }
        }

        public static bool IsCustomAnimated(CursorKind kind, Settings s)
        {
            string path = s.GetCustomPath(kind);
            if (string.IsNullOrEmpty(path)) return false;
            lock (_cacheLock)
            {
                CustomCursorAsset asset = GetOrLoadAssetLocked(path);
                return asset != null && asset.IsAnimated;
            }
        }

        public static int GetCustomFrameIndex(CursorKind kind, Settings s, double elapsedMs, out int msUntilNext)
        {
            msUntilNext = 0;
            string path = s.GetCustomPath(kind);
            if (string.IsNullOrEmpty(path)) return -1;
            lock (_cacheLock)
            {
                CustomCursorAsset asset = GetOrLoadAssetLocked(path);
                if (asset == null) return -1;
                return asset.GetFrameIndex(elapsedMs, out msUntilNext);
            }
        }

        private static CustomCursorAsset GetOrLoadAssetLocked(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

            CustomCursorAsset cached;
            if (_customCache.TryGetValue(path, out cached)) return cached;

            CustomCursorAsset loaded = null;
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".ani")
                {
                    loaded = LoadAniAsset(path);
                }
                else if (ext == ".ico" || ext == ".cur")
                {
                    loaded = LoadIconOrCursorAsset(path, ext == ".cur");
                }
                else if (ext == ".gif")
                {
                    loaded = LoadGifAsset(path);
                }
                else
                {
                    loaded = LoadStaticImageAsset(path);
                }
            }
            catch
            {
                if (loaded != null) { loaded.Dispose(); loaded = null; }
            }

            if (loaded != null && loaded.Frames != null && loaded.Frames.Length > 0)
            {
                _customCache[path] = loaded;
                return loaded;
            }
            return null;
        }

        private static Bitmap ScaleToPArgb(Image src)
        {
            int w = Math.Max(1, src.Width);
            int h = Math.Max(1, src.Height);
            if (w > MAX_FRAME_DIM || h > MAX_FRAME_DIM)
            {
                float ratio = Math.Min((float)MAX_FRAME_DIM / w, (float)MAX_FRAME_DIM / h);
                w = Math.Max(1, (int)Math.Round(w * ratio));
                h = Math.Max(1, (int)Math.Round(h * ratio));
            }
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawImage(src, 0, 0, w, h);
            }
            return bmp;
        }

        private static void TryReadCurHotspot(byte[] data, out int hotX, out int hotY)
        {
            hotX = -1;
            hotY = -1;
            if (data == null || data.Length < 14) return;
            // ICONDIR: reserved(2)=0, type(2)=2 for CUR, count(2)>=1
            ushort reserved = BitConverter.ToUInt16(data, 0);
            ushort type = BitConverter.ToUInt16(data, 2);
            ushort count = BitConverter.ToUInt16(data, 4);
            if (reserved == 0 && type == 2 && count >= 1)
            {
                hotX = BitConverter.ToUInt16(data, 10);
                hotY = BitConverter.ToUInt16(data, 12);
            }
        }

        private static CustomCursorAsset LoadStaticImageAsset(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (Image img = Image.FromStream(fs))
            {
                Bitmap frame = ScaleToPArgb(img);
                return new CustomCursorAsset
                {
                    Frames = new Bitmap[] { frame },
                    DelaysMs = new int[] { 100 },
                    TotalDurationMs = 100,
                    Width = frame.Width,
                    Height = frame.Height
                };
            }
        }

        private static byte[] PatchCurToIcoBytes(byte[] src, out int hotX, out int hotY)
        {
            hotX = -1;
            hotY = -1;
            if (src == null || src.Length < 22) return src;
            ushort reserved = BitConverter.ToUInt16(src, 0);
            ushort type = BitConverter.ToUInt16(src, 2);
            ushort count = BitConverter.ToUInt16(src, 4);
            if (reserved == 0 && type == 2 && count >= 1)
            {
                hotX = BitConverter.ToUInt16(src, 10);
                hotY = BitConverter.ToUInt16(src, 12);
                byte[] copy = (byte[])src.Clone();
                copy[2] = 1; // ICO type
                copy[3] = 0;
                // Convert hotspot fields in each ICONDIRENTRY to planes=1, bitCount=32 for strict Icon parser
                for (int i = 0; i < count; i++)
                {
                    int entry = 6 + i * 16;
                    if (entry + 16 > copy.Length) break;
                    copy[entry + 4] = 1;
                    copy[entry + 5] = 0;
                    copy[entry + 6] = 32;
                    copy[entry + 7] = 0;
                }
                return copy;
            }
            return src;
        }

        private static CustomCursorAsset LoadIconOrCursorAsset(string path, bool isCur)
        {
            byte[] rawData = File.ReadAllBytes(path);
            int hx = -1, hy = -1;
            byte[] icoBytes = isCur ? PatchCurToIcoBytes(rawData, out hx, out hy) : rawData;

            using (MemoryStream ms = new MemoryStream(icoBytes))
            using (Icon icon = new Icon(ms))
            using (Bitmap raw = icon.ToBitmap())
            {
                Bitmap frame = ScaleToPArgb(raw);
                return new CustomCursorAsset
                {
                    Frames = new Bitmap[] { frame },
                    DelaysMs = new int[] { 100 },
                    TotalDurationMs = 100,
                    SuggestedHotX = hx,
                    SuggestedHotY = hy,
                    Width = frame.Width,
                    Height = frame.Height
                };
            }
        }

        private static CustomCursorAsset LoadGifAsset(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(data))
            using (Image img = Image.FromStream(ms))
            {
                int frameCount = 1;
                FrameDimension fd = null;
                try
                {
                    foreach (Guid g in img.FrameDimensionsList)
                    {
                        if (g == FrameDimension.Time.Guid)
                        {
                            fd = FrameDimension.Time;
                            frameCount = Math.Max(1, img.GetFrameCount(fd));
                            break;
                        }
                    }
                }
                catch { frameCount = 1; }

                if (frameCount > MAX_ANIM_FRAMES) frameCount = MAX_ANIM_FRAMES;

                int[] delays = new int[frameCount];
                for (int i = 0; i < frameCount; i++) delays[i] = 100;

                if (frameCount > 1)
                {
                    try
                    {
                        PropertyItem pi = img.GetPropertyItem(PROP_TAG_FRAME_DELAY);
                        if (pi != null && pi.Value != null)
                        {
                            int n = Math.Min(frameCount, pi.Value.Length / 4);
                            for (int i = 0; i < n; i++)
                            {
                                int cs = BitConverter.ToInt32(pi.Value, i * 4);
                                int msDelay = cs * 10;
                                if (msDelay < 20) msDelay = 100;
                                if (msDelay > 5000) msDelay = 5000;
                                delays[i] = msDelay;
                            }
                        }
                    }
                    catch { }
                }

                Bitmap[] frames = new Bitmap[frameCount];
                int total = 0;
                for (int i = 0; i < frameCount; i++)
                {
                    if (fd != null && frameCount > 1)
                        img.SelectActiveFrame(fd, i);
                    frames[i] = ScaleToPArgb(img);
                    total += delays[i];
                }

                return new CustomCursorAsset
                {
                    Frames = frames,
                    DelaysMs = delays,
                    TotalDurationMs = Math.Max(1, total),
                    Width = frames[0].Width,
                    Height = frames[0].Height
                };
            }
        }

        private static CustomCursorAsset LoadAniAsset(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 12) return null;
            string riff = Encoding.ASCII.GetString(data, 0, 4);
            string form = Encoding.ASCII.GetString(data, 8, 4);
            if (riff != "RIFF" || form != "ACON") return null;

            int defaultRateJiffies = 6; // 6/60s = 100ms
            int[] rates = null;
            int[] seq = null;
            List<Bitmap> rawFrames = new List<Bitmap>();
            int hx = -1, hy = -1;

            try
            {
                int pos = 12;
                while (pos + 8 <= data.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(data, pos, 4);
                    int chunkSize = BitConverter.ToInt32(data, pos + 4);
                    pos += 8;
                    if (chunkSize < 0 || pos + chunkSize > data.Length) break;

                    if (chunkId == "anih" && chunkSize >= 36)
                    {
                        int dispRate = BitConverter.ToInt32(data, pos + 28);
                        if (dispRate > 0) defaultRateJiffies = dispRate;
                    }
                    else if (chunkId == "rate" && chunkSize >= 4)
                    {
                        int n = chunkSize / 4;
                        rates = new int[n];
                        for (int i = 0; i < n; i++) rates[i] = BitConverter.ToInt32(data, pos + i * 4);
                    }
                    else if (chunkId == "seq " && chunkSize >= 4)
                    {
                        int n = chunkSize / 4;
                        seq = new int[n];
                        for (int i = 0; i < n; i++) seq[i] = BitConverter.ToInt32(data, pos + i * 4);
                    }
                    else if (chunkId == "LIST" && chunkSize >= 4)
                    {
                        string listType = Encoding.ASCII.GetString(data, pos, 4);
                        if (listType == "fram")
                        {
                            int subPos = pos + 4;
                            int endPos = pos + chunkSize;
                            while (subPos + 8 <= endPos && rawFrames.Count < MAX_ANIM_FRAMES)
                            {
                                string subId = Encoding.ASCII.GetString(data, subPos, 4);
                                int subSize = BitConverter.ToInt32(data, subPos + 4);
                                subPos += 8;
                                if (subSize < 0 || subPos + subSize > endPos) break;
                                if (subId == "icon" && subSize > 22)
                                {
                                    byte[] iconBytes = new byte[subSize];
                                    Buffer.BlockCopy(data, subPos, iconBytes, 0, subSize);
                                    int fhx, fhy;
                                    byte[] patched = PatchCurToIcoBytes(iconBytes, out fhx, out fhy);
                                    if (hx < 0 && fhx >= 0) { hx = fhx; hy = fhy; }
                                    try
                                    {
                                        using (MemoryStream ims = new MemoryStream(patched))
                                        using (Icon ic = new Icon(ims))
                                        using (Bitmap b = ic.ToBitmap())
                                        {
                                            rawFrames.Add(ScaleToPArgb(b));
                                        }
                                    }
                                    catch { }
                                }
                                subPos += subSize + (subSize & 1);
                            }
                        }
                    }

                    pos += chunkSize + (chunkSize & 1);
                }
            }
            catch { }

            if (rawFrames.Count == 0) return null;

            int steps = (seq != null && seq.Length > 0) ? Math.Min(seq.Length, MAX_ANIM_FRAMES) : rawFrames.Count;
            Bitmap[] frames = new Bitmap[steps];
            int[] delays = new int[steps];
            int total = 0;

            bool[] used = new bool[rawFrames.Count];
            for (int i = 0; i < steps; i++)
            {
                int srcIdx = (seq != null && i < seq.Length) ? seq[i] : i;
                if (srcIdx < 0 || srcIdx >= rawFrames.Count) srcIdx = 0;
                if (!used[srcIdx])
                {
                    frames[i] = rawFrames[srcIdx];
                    used[srcIdx] = true;
                }
                else
                {
                    frames[i] = (Bitmap)rawFrames[srcIdx].Clone();
                }

                int jiffies = (rates != null && i < rates.Length && rates[i] > 0) ? rates[i] : defaultRateJiffies;
                int msDelay = (int)Math.Round(jiffies * 1000.0 / 60.0);
                if (msDelay < 16) msDelay = 16;
                if (msDelay > 5000) msDelay = 5000;
                delays[i] = msDelay;
                total += msDelay;
            }

            // Dispose unused raw frames if seq omitted them
            for (int i = 0; i < rawFrames.Count; i++)
            {
                if (!used[i])
                {
                    try { rawFrames[i].Dispose(); } catch { }
                }
            }

            return new CustomCursorAsset
            {
                Frames = frames,
                DelaysMs = delays,
                TotalDurationMs = Math.Max(1, total),
                SuggestedHotX = hx,
                SuggestedHotY = hy,
                Width = frames[0].Width,
                Height = frames[0].Height
            };
        }

        public static GraphicsPath CreateArrowPath(CursorStyle style, float size)
        {
            GraphicsPath p = new GraphicsPath();
            float s = size / 24f;

            if (style == CursorStyle.Minimal)
            {
                PointF[] pts = new PointF[]
                {
                    new PointF(0f, 0f),
                    new PointF(0f, 20.5f * s),
                    new PointF(5.2f * s, 15.6f * s),
                    new PointF(9.1f * s, 23.4f * s),
                    new PointF(11.7f * s, 22.1f * s),
                    new PointF(7.8f * s, 14.3f * s),
                    new PointF(14.8f * s, 13.7f * s)
                };
                p.AddPolygon(pts);
            }
            else if (style == CursorStyle.MacOS)
            {
                PointF[] pts = new PointF[]
                {
                    new PointF(0f, 0f),
                    new PointF(0f, 21.0f * s),
                    new PointF(5.4f * s, 16.2f * s),
                    new PointF(9.3f * s, 23.8f * s),
                    new PointF(12.2f * s, 22.4f * s),
                    new PointF(8.3f * s, 14.7f * s),
                    new PointF(15.6f * s, 14.6f * s)
                };
                p.AddPolygon(pts);
            }
            else if (style == CursorStyle.Stealth)
            {
                PointF[] pts = new PointF[]
                {
                    new PointF(0f, 0f),
                    new PointF(3.2f * s, 20.8f * s),
                    new PointF(7.8f * s, 14.6f * s),
                    new PointF(16.0f * s, 13.6f * s)
                };
                p.AddPolygon(pts);
            }
            else
            {
                PointF[] pts = new PointF[]
                {
                    new PointF(0.2f * s, 0.2f * s),
                    new PointF(0.2f * s, 20.2f * s),
                    new PointF(4.8f * s, 15.9f * s),
                    new PointF(8.4f * s, 22.8f * s),
                    new PointF(10.8f * s, 21.5f * s),
                    new PointF(7.3f * s, 14.6f * s),
                    new PointF(13.9f * s, 14.3f * s)
                };
                p.AddPolygon(pts);
            }
            return p;
        }

        public static GraphicsPath CreateHandPath(float size)
        {
            float s = size / 26f;
            GraphicsPath p = new GraphicsPath();
            p.StartFigure();
            p.AddLine(new PointF(-2.2f * s, 2.2f * s), new PointF(-2.2f * s, 12.2f * s));
            p.AddLine(new PointF(-2.2f * s, 12.2f * s), new PointF(-5.2f * s, 9.6f * s));
            p.AddBezier(
                new PointF(-5.2f * s, 9.6f * s),
                new PointF(-7.4f * s, 8.2f * s),
                new PointF(-9.0f * s, 10.6f * s),
                new PointF(-7.4f * s, 12.4f * s));
            p.AddLine(new PointF(-7.4f * s, 12.4f * s), new PointF(-2.2f * s, 19.2f * s));
            p.AddBezier(
                new PointF(-2.2f * s, 19.2f * s),
                new PointF(-1.0f * s, 21.0f * s),
                new PointF(1.2f * s, 21.8f * s),
                new PointF(3.8f * s, 21.8f * s));
            p.AddLine(new PointF(3.8f * s, 21.8f * s), new PointF(7.0f * s, 21.8f * s));
            p.AddBezier(
                new PointF(7.0f * s, 21.8f * s),
                new PointF(10.0f * s, 21.8f * s),
                new PointF(11.4f * s, 19.6f * s),
                new PointF(11.4f * s, 16.4f * s));
            p.AddLine(new PointF(11.4f * s, 16.4f * s), new PointF(11.4f * s, 10.5f * s));
            p.AddBezier(
                new PointF(11.4f * s, 10.5f * s),
                new PointF(11.4f * s, 8.6f * s),
                new PointF(8.6f * s, 8.6f * s),
                new PointF(8.2f * s, 10.0f * s));
            p.AddBezier(
                new PointF(8.2f * s, 10.0f * s),
                new PointF(8.2f * s, 7.6f * s),
                new PointF(5.2f * s, 7.6f * s),
                new PointF(4.9f * s, 9.2f * s));
            p.AddBezier(
                new PointF(4.9f * s, 9.2f * s),
                new PointF(4.9f * s, 6.8f * s),
                new PointF(1.8f * s, 6.8f * s),
                new PointF(1.7f * s, 8.6f * s));
            p.AddLine(new PointF(1.7f * s, 8.6f * s), new PointF(1.7f * s, 2.2f * s));
            p.AddBezier(
                new PointF(1.7f * s, 2.2f * s),
                new PointF(1.7f * s, -0.4f * s),
                new PointF(-2.2f * s, -0.4f * s),
                new PointF(-2.2f * s, 2.2f * s));
            p.CloseFigure();
            return p;
        }

        public static void DrawCursor(Graphics g, CursorKind kind, Settings s, float centerX, float centerY, float angleDeg, float scale)
        {
            DrawCursor(g, kind, s, centerX, centerY, angleDeg, scale, 0);
        }

        public static void DrawCursor(Graphics g, CursorKind kind, Settings s, float centerX, float centerY, float angleDeg, float scale, int frameIndex)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            GraphicsState state = g.Save();
            g.TranslateTransform(centerX, centerY);
            g.RotateTransform(angleDeg);
            g.ScaleTransform(scale, scale);

            // Thread-safe custom cursor draw (hold _cacheLock for entire Bitmap read so ClearCustomCache never races)
            string customPath = s.GetCustomPath(kind);
            if (!string.IsNullOrEmpty(customPath))
            {
                bool drewCustom = false;
                lock (_cacheLock)
                {
                    CustomCursorAsset asset = GetOrLoadAssetLocked(customPath);
                    if (asset != null && asset.Frames != null && asset.Frames.Length > 0)
                    {
                        int idx = (frameIndex >= 0 && frameIndex < asset.Frames.Length) ? frameIndex : 0;
                        Bitmap custom = asset.Frames[idx];
                        if (custom != null)
                        {
                            float aspect = (float)custom.Width / Math.Max(1, custom.Height);
                            float drawH = s.Size * 1.15f;
                            float drawW = drawH * aspect;
                            Point hot = s.GetCustomHotspot(kind);
                            float hotScaleX = drawW / Math.Max(1, custom.Width);
                            float hotScaleY = drawH / Math.Max(1, custom.Height);
                            float offsetX = -hot.X * hotScaleX;
                            float offsetY = -hot.Y * hotScaleY;

                            if (s.EnableShadow && s.ShadowOpacity > 0.01f)
                            {
                                using (ImageAttributes ia = new ImageAttributes())
                                {
                                    ColorMatrix cm = new ColorMatrix(new float[][]
                                    {
                                        new float[] {0, 0, 0, 0, 0},
                                        new float[] {0, 0, 0, 0, 0},
                                        new float[] {0, 0, 0, 0, 0},
                                        new float[] {0, 0, 0, s.ShadowOpacity, 0},
                                        new float[] {0, 0, 0, 0, 1}
                                    });
                                    ia.SetColorMatrix(cm);
                                    Rectangle dstShadow = new Rectangle((int)Math.Round(offsetX + 1.5f), (int)Math.Round(offsetY + 2.5f), (int)Math.Round(drawW), (int)Math.Round(drawH));
                                    g.DrawImage(custom, dstShadow, 0, 0, custom.Width, custom.Height, GraphicsUnit.Pixel, ia);
                                }
                            }

                            g.DrawImage(custom, offsetX, offsetY, drawW, drawH);
                            drewCustom = true;
                        }
                    }
                }
                if (drewCustom)
                {
                    g.Restore(state);
                    return;
                }
            }

            Color fillColor = Color.FromArgb(s.FillColorArgb);
            Color outlineColor = Color.FromArgb(s.OutlineColorArgb);

            if (kind == CursorKind.Arrow)
            {
                using (GraphicsPath path = CreateArrowPath(s.Style, s.Size))
                {
                    if (s.EnableShadow && s.ShadowOpacity > 0.01f)
                    {
                        DrawSoftShadow(g, path, s.ShadowOpacity, s.OutlineWidth);
                    }
                    using (Brush fill = new SolidBrush(fillColor))
                    using (Pen pen = new Pen(outlineColor, s.OutlineWidth))
                    {
                        pen.LineJoin = LineJoin.Round;
                        pen.MiterLimit = 2.0f;
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                }
            }
            else if (kind == CursorKind.Hand)
            {
                using (GraphicsPath path = CreateHandPath(s.Size * 1.04f))
                {
                    Color handFill = fillColor.GetBrightness() < 0.5f ? outlineColor : fillColor;
                    Color handLine = fillColor.GetBrightness() < 0.5f ? fillColor : outlineColor;
                    float lineW = Math.Max(0.8f, s.OutlineWidth * 0.95f);

                    if (s.EnableShadow && s.ShadowOpacity > 0.01f)
                    {
                        DrawSoftShadow(g, path, s.ShadowOpacity, lineW);
                    }
                    using (Brush fill = new SolidBrush(handFill))
                    using (Pen pen = new Pen(handLine, lineW))
                    {
                        pen.LineJoin = LineJoin.Round;
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);

                        float fs = (s.Size * 1.04f) / 26f;
                        using (Pen inner = new Pen(Color.FromArgb(140, handLine), Math.Max(0.65f, lineW * 0.72f)))
                        {
                            inner.StartCap = LineCap.Round;
                            inner.EndCap = LineCap.Round;
                            g.DrawLine(inner, 1.7f * fs, 13.0f * fs, 1.7f * fs, 17.8f * fs);
                            g.DrawLine(inner, 4.9f * fs, 13.2f * fs, 4.9f * fs, 17.8f * fs);
                            g.DrawLine(inner, 8.2f * fs, 13.6f * fs, 8.2f * fs, 17.8f * fs);
                        }
                    }
                }
            }
            else if (kind == CursorKind.IBeam)
            {
                float h = s.Size * 0.86f;
                float halfH = h * 0.5f;
                float serif = Math.Max(2.6f, s.Size * 0.14f);
                float stemW = Math.Max(1.2f, s.OutlineWidth * 1.1f);
                float glowW = stemW + Math.Max(1.4f, s.OutlineWidth * 1.2f);

                using (Pen bg = new Pen(outlineColor, glowW))
                using (Pen fg = new Pen(fillColor, stemW))
                {
                    bg.StartCap = LineCap.Round;
                    bg.EndCap = LineCap.Round;
                    fg.StartCap = LineCap.Round;
                    fg.EndCap = LineCap.Round;

                    g.DrawLine(bg, 0, -halfH, 0, halfH);
                    g.DrawLine(bg, -serif, -halfH, serif, -halfH);
                    g.DrawLine(bg, -serif, halfH, serif, halfH);

                    g.DrawLine(fg, 0, -halfH, 0, halfH);
                    g.DrawLine(fg, -serif, -halfH, serif, -halfH);
                    g.DrawLine(fg, -serif, halfH, serif, halfH);
                }
            }

            g.Restore(state);
        }

        private static void DrawSoftShadow(Graphics g, GraphicsPath path, float opacity, float outlineW)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(1.2f, 2.2f);
            int a1 = (int)(opacity * 255f * 0.35f);
            int a2 = (int)(opacity * 255f * 0.65f);
            using (Pen wide = new Pen(Color.FromArgb(a1, 0, 0, 0), outlineW + 3.2f))
            using (Pen mid = new Pen(Color.FromArgb(a2, 0, 0, 0), outlineW + 1.0f))
            using (Brush fill = new SolidBrush(Color.FromArgb(a2, 0, 0, 0)))
            {
                wide.LineJoin = LineJoin.Round;
                mid.LineJoin = LineJoin.Round;
                g.DrawPath(wide, path);
                g.DrawPath(mid, path);
                g.FillPath(fill, path);
            }
            g.Restore(st);
        }
    }
}
