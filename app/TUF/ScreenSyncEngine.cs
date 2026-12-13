using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GHelper.TUF
{
    /// <summary>
    /// High-performance real-time screen ambient color extraction engine for ASUS TUF RGB keyboards
    /// and LAN Browser/Phone sync. Ported directly from SyncRGB-Ambient-Light with zero-allocation
    /// DIB capture, Material-You 18-bucket Vibrant hue extraction, Average mode, BoostColor curve,
    /// exponential smoothing, multi-monitor selection, and delta filtering.
    /// </summary>
    public static class ScreenSyncEngine
    {
        private const int SampleW = 80;
        private const int SampleH = 45;
        private const int SRCCOPY = 0x00CC0020;
        private const int STRETCH_DELETESCANS = 3;

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hDC, int iStretchMode);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(
            IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
            IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, int rop);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(
            IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        private static readonly object _syncLock = new();

        // Reusable GDI capture buffers (only used from capture thread/lock)
        private static IntPtr _hdcMem = IntPtr.Zero;
        private static IntPtr _hBitmap = IntPtr.Zero;
        private static IntPtr _hOld = IntPtr.Zero;
        private static IntPtr _bitsPtr = IntPtr.Zero;

        // Temporal smoothing & delta state
        private static bool _hasSmooth = false;
        private static double _smoothR, _smoothG, _smoothB;
        private static Color _lastSent = Color.Empty;
        private static Color _lastCaptured = Color.Black;

        // Live telemetry counters
        private static long _statWindowStartMs = 0;
        private static int _framesInWindow = 0;
        private static int _writesInWindow = 0;
        private static readonly Stopwatch _sw = Stopwatch.StartNew();

        public static double MeasuredFps { get; private set; }
        public static double MeasuredWritesPerSec { get; private set; }
        public static long TotalWrites { get; private set; }
        public static Color LastCapturedColor => _lastCaptured;

        // Live settings backed by AppConfig with SyncRGB defaults
        public static string ExtractionMode => AppConfig.GetString("ambient_mode", "auto");
        public static int MonitorIndex => Math.Max(0, AppConfig.Get("ambient_monitor", 0));
        public static int TargetFps => Math.Clamp(AppConfig.Get("ambient_fps", 40), 10, 60);
        public static double Smoothing => Math.Clamp(AppConfig.Get("ambient_smoothing", 15) / 100.0, 0.05, 1.0);
        public static double Saturation => Math.Clamp(AppConfig.Get("ambient_saturation", 160) / 100.0, 0.5, 2.5);
        public static double BrightnessGain => Math.Clamp(AppConfig.Get("ambient_gain", 220) / 100.0, 0.5, 3.5);
        public static double Gamma => Math.Clamp(AppConfig.Get("ambient_gamma", 85) / 100.0, 0.5, 1.5);
        public static double DarkThreshold => Math.Clamp(AppConfig.Get("ambient_dark_threshold", 12), 0, 40);
        public static int DeltaThreshold => Math.Clamp(AppConfig.Get("ambient_delta", 1), 1, 10);
        public static double CropRatio => Math.Clamp(AppConfig.Get("ambient_crop", 15) / 100.0, 0.0, 0.30);
        public static bool NormalizeBrightness => AppConfig.Get("ambient_normalize", 0) == 1;

        public static void ResetState()
        {
            lock (_syncLock)
            {
                _hasSmooth = false;
                _lastSent = Color.Empty;
                _framesInWindow = 0;
                _writesInWindow = 0;
                _statWindowStartMs = _sw.ElapsedMilliseconds;
            }
        }

        public static void ReleaseCaptureBuffers()
        {
            lock (_syncLock)
            {
                if (_hdcMem != IntPtr.Zero)
                {
                    if (_hOld != IntPtr.Zero) SelectObject(_hdcMem, _hOld);
                    if (_hBitmap != IntPtr.Zero) DeleteObject(_hBitmap);
                    DeleteDC(_hdcMem);
                }
                _hdcMem = IntPtr.Zero;
                _hBitmap = IntPtr.Zero;
                _hOld = IntPtr.Zero;
                _bitsPtr = IntPtr.Zero;
            }
        }

        public static Rectangle GetTargetMonitorBounds()
        {
            var screens = Screen.AllScreens;
            if (screens.Length == 0) return new Rectangle(0, 0, 1920, 1080);

            int idx = MonitorIndex;
            if (idx >= 0 && idx < screens.Length)
                return screens[idx].Bounds;

            return Screen.PrimaryScreen?.Bounds ?? screens[0].Bounds;
        }

        /// <summary>
        /// Captures the configured display, extracts Vibrant or Average RGB, applies BoostColor,
        /// temporal exponential smoothing, and returns the resulting frame color.
        /// Also outputs whether the color exceeded DeltaThreshold relative to the last write.
        /// </summary>
        public static Color CaptureFrame(bool preferAverageMode, out bool shouldWriteHardware)
        {
            shouldWriteHardware = true;

            lock (_syncLock)
            {
                string modePref = ExtractionMode;
                bool useAverage = modePref.Equals("average", StringComparison.OrdinalIgnoreCase)
                    || (modePref.Equals("auto", StringComparison.OrdinalIgnoreCase) && preferAverageMode);

                if (!TryCaptureDownsampledFrame(out double rawR, out double rawG, out double rawB, useAverage))
                {
                    return _lastCaptured;
                }

                var (targetR, targetG, targetB) = BoostColor(
                    rawR, rawG, rawB,
                    Saturation,
                    DarkThreshold,
                    BrightnessGain,
                    Gamma,
                    NormalizeBrightness);

                double alpha = Smoothing;
                if (!_hasSmooth)
                {
                    _smoothR = targetR;
                    _smoothG = targetG;
                    _smoothB = targetB;
                    _hasSmooth = true;
                }
                else
                {
                    _smoothR += alpha * (targetR - _smoothR);
                    _smoothG += alpha * (targetG - _smoothG);
                    _smoothB += alpha * (targetB - _smoothB);
                }

                int outR = Math.Clamp((int)Math.Round(_smoothR), 0, 255);
                int outG = Math.Clamp((int)Math.Round(_smoothG), 0, 255);
                int outB = Math.Clamp((int)Math.Round(_smoothB), 0, 255);
                Color outColor = Color.FromArgb(outR, outG, outB);
                _lastCaptured = outColor;

                if (_lastSent.IsEmpty)
                {
                    shouldWriteHardware = true;
                }
                else
                {
                    int diff = Math.Max(
                        Math.Abs(outR - _lastSent.R),
                        Math.Max(Math.Abs(outG - _lastSent.G), Math.Abs(outB - _lastSent.B)));
                    bool hitZero = outR == 0 && outG == 0 && outB == 0 && (_lastSent.R != 0 || _lastSent.G != 0 || _lastSent.B != 0);
                    shouldWriteHardware = diff >= DeltaThreshold || hitZero;
                }

                if (shouldWriteHardware)
                {
                    _lastSent = outColor;
                    _writesInWindow++;
                    TotalWrites++;
                }

                _framesInWindow++;
                long nowMs = _sw.ElapsedMilliseconds;
                if (_statWindowStartMs == 0) _statWindowStartMs = nowMs;
                double elapsedSec = (nowMs - _statWindowStartMs) / 1000.0;
                if (elapsedSec >= 0.5)
                {
                    MeasuredFps = _framesInWindow / elapsedSec;
                    MeasuredWritesPerSec = _writesInWindow / elapsedSec;
                    _statWindowStartMs = nowMs;
                    _framesInWindow = 0;
                    _writesInWindow = 0;
                }

                return outColor;
            }
        }

        private static bool EnsureCaptureBuffers(IntPtr hdcScreen)
        {
            if (_hdcMem != IntPtr.Zero && _bitsPtr != IntPtr.Zero)
                return true;

            _hdcMem = CreateCompatibleDC(hdcScreen);
            if (_hdcMem == IntPtr.Zero) return false;

            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = SampleW,
                    biHeight = -SampleH, // Top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };

            _hBitmap = CreateDIBSection(hdcScreen, ref bmi, 0, out _bitsPtr, IntPtr.Zero, 0);
            if (_hBitmap == IntPtr.Zero || _bitsPtr == IntPtr.Zero)
            {
                ReleaseCaptureBuffers();
                return false;
            }

            _hOld = SelectObject(_hdcMem, _hBitmap);
            SetStretchBltMode(_hdcMem, STRETCH_DELETESCANS);
            return true;
        }

        private static unsafe bool TryCaptureDownsampledFrame(out double rOut, out double gOut, out double bOut, bool useAverage)
        {
            rOut = gOut = bOut = 0.0;
            IntPtr hdcScreen = GetDC(IntPtr.Zero);
            if (hdcScreen == IntPtr.Zero) return false;

            try
            {
                if (!EnsureCaptureBuffers(hdcScreen))
                    return false;

                Rectangle bounds = GetTargetMonitorBounds();
                if (!StretchBlt(_hdcMem, 0, 0, SampleW, SampleH, hdcScreen, bounds.X, bounds.Y, bounds.Width, bounds.Height, SRCCOPY))
                    return false;

                byte* ptr = (byte*)_bitsPtr;

                double crop = CropRatio;
                int cropY = (int)(SampleH * crop);
                int cropX = (int)(SampleW * 0.05);
                int y0 = (cropY * 2 < SampleH) ? cropY : 0;
                int y1 = (cropY * 2 < SampleH) ? (SampleH - cropY) : SampleH;
                int x0 = (cropX * 2 < SampleW) ? cropX : 0;
                int x1 = (cropX * 2 < SampleW) ? (SampleW - cropX) : SampleW;

                if (useAverage)
                {
                    ExtractAverage(ptr, x0, x1, y0, y1, out rOut, out gOut, out bOut);
                }
                else
                {
                    ExtractVibrant(ptr, x0, x1, y0, y1, out rOut, out gOut, out bOut);
                }

                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdcScreen);
            }
        }

        private static unsafe void ExtractAverage(byte* ptr, int x0, int x1, int y0, int y1, out double rOut, out double gOut, out double bOut)
        {
            long sumR = 0, sumG = 0, sumB = 0;
            int count = 0;

            for (int y = y0; y < y1; y++)
            {
                byte* row = ptr + (y * SampleW * 4);
                for (int x = x0; x < x1; x++)
                {
                    int off = x * 4;
                    sumB += row[off];
                    sumG += row[off + 1];
                    sumR += row[off + 2];
                    count++;
                }
            }

            if (count == 0)
            {
                rOut = gOut = bOut = 0;
                return;
            }

            rOut = (double)sumR / count;
            gOut = (double)sumG / count;
            bOut = (double)sumB / count;
        }

        private static unsafe void ExtractVibrant(byte* ptr, int x0, int x1, int y0, int y1, out double rOut, out double gOut, out double bOut)
        {
            const int bins = 18; // 20-degree hue buckets
            Span<double> hist = stackalloc double[bins];
            Span<double> sumRPerBin = stackalloc double[bins];
            Span<double> sumGPerBin = stackalloc double[bins];
            Span<double> sumBPerBin = stackalloc double[bins];

            double totalR = 0, totalG = 0, totalB = 0, totalMx = 0;
            double sumWhiteR = 0, sumWhiteG = 0, sumWhiteB = 0;
            int totalCount = 0;
            int vibrantCount = 0;
            int strongVibrantCount = 0;
            int whiteCount = 0;

            for (int y = y0; y < y1; y++)
            {
                byte* row = ptr + (y * SampleW * 4);
                for (int x = x0; x < x1; x++)
                {
                    int off = x * 4;
                    double b = row[off];
                    double g = row[off + 1];
                    double r = row[off + 2];

                    double mx = Math.Max(r, Math.Max(g, b));
                    double mn = Math.Min(r, Math.Min(g, b));
                    double chroma = mx - mn;

                    totalR += r;
                    totalG += g;
                    totalB += b;
                    totalMx += mx;
                    totalCount++;

                    // Track bright neutral/white pixels so white scenes don't get hijacked by small UI accents
                    if (mx >= 170.0 && chroma <= 36.0)
                    {
                        sumWhiteR += r;
                        sumWhiteG += g;
                        sumWhiteB += b;
                        whiteCount++;
                    }

                    if (chroma >= 12.0 && mx >= 16.0)
                    {
                        double hue;
                        if (mx == r)
                            hue = ((g - b) / chroma) % 6.0;
                        else if (mx == g)
                            hue = ((b - r) / chroma) + 2.0;
                        else
                            hue = ((r - g) / chroma) + 4.0;

                        if (hue < 0.0) hue += 6.0;

                        int binIdx = Math.Clamp((int)(hue * (bins / 6.0)), 0, bins - 1);
                        double weight = chroma * (0.4 + 0.6 * (mx / 255.0));

                        hist[binIdx] += weight;
                        sumRPerBin[binIdx] += r * weight;
                        sumGPerBin[binIdx] += g * weight;
                        sumBPerBin[binIdx] += b * weight;
                        vibrantCount++;
                        if (chroma > 36.0 && mx >= 24.0)
                            strongVibrantCount++;
                    }
                }
            }

            if (totalCount == 0)
            {
                rOut = gOut = bOut = 0;
                return;
            }

            double whiteFraction = (double)whiteCount / totalCount;
            double strongVibrantFraction = (double)strongVibrantCount / totalCount;

            if (vibrantCount < Math.Max(3, totalCount / 60))
            {
                rOut = totalR / totalCount;
                gOut = totalG / totalCount;
                bOut = totalB / totalCount;
                return;
            }

            // If bright neutral white dominates the frame, output clean White instead of locking onto minor colored icons
            if (whiteFraction >= 0.60 && strongVibrantFraction < 0.25)
            {
                rOut = sumWhiteR / whiteCount;
                gOut = sumWhiteG / whiteCount;
                bOut = sumWhiteB / whiteCount;
                return;
            }

            int win = 0;
            double bestWeight = hist[0];
            for (int i = 1; i < bins; i++)
            {
                if (hist[i] > bestWeight)
                {
                    bestWeight = hist[i];
                    win = i;
                }
            }

            int prev = (win - 1 + bins) % bins;
            int next = (win + 1) % bins;
            double wNear = hist[prev] + hist[win] + hist[next];
            if (wNear <= 0.0)
            {
                rOut = totalR / totalCount;
                gOut = totalG / totalCount;
                bOut = totalB / totalCount;
                return;
            }

            double vr = (sumRPerBin[prev] + sumRPerBin[win] + sumRPerBin[next]) / wNear;
            double vg = (sumGPerBin[prev] + sumGPerBin[win] + sumGPerBin[next]) / wNear;
            double vb = (sumBPerBin[prev] + sumBPerBin[win] + sumBPerBin[next]) / wNear;

            double sceneV = totalMx / totalCount;
            double vibV = Math.Max(vr, Math.Max(vg, vb));
            if (vibV < 1.0) vibV = 1.0;
            double targetV = 0.25 * sceneV + 0.75 * vibV;
            double scale = targetV / vibV;

            rOut = vr * scale;
            gOut = vg * scale;
            bOut = vb * scale;

            // Smooth transition into white when bright white occupies 35%+ and outweighs strong colors
            if (whiteCount > 0 && whiteFraction >= 0.35 && whiteFraction >= strongVibrantFraction * 1.25)
            {
                double t = Math.Clamp((whiteFraction - 0.30) / 0.30, 0.35, 1.0);
                double wr = sumWhiteR / whiteCount;
                double wg = sumWhiteG / whiteCount;
                double wb = sumWhiteB / whiteCount;
                rOut = rOut + (wr - rOut) * t;
                gOut = gOut + (wg - gOut) * t;
                bOut = bOut + (wb - bOut) * t;
            }
        }

        private static (int R, int G, int B) BoostColor(
            double r, double g, double b,
            double saturation, double darkThreshold, double brightnessGain, double gamma, bool normalize)
        {
            double maxVal = Math.Max(r, Math.Max(g, b));
            if (maxVal < darkThreshold)
                return (0, 0, 0);

            double inv = 255.0 / maxVal;
            double nr = r * inv;
            double ng = g * inv;
            double nb = b * inv;

            double minVal = Math.Min(nr, Math.Min(ng, nb));
            double sr = Math.Max(0.0, (nr - minVal) * saturation + minVal);
            double sg = Math.Max(0.0, (ng - minVal) * saturation + minVal);
            double sb = Math.Max(0.0, (nb - minVal) * saturation + minVal);

            double satMax = Math.Max(sr, Math.Max(sg, sb));
            if (satMax < 1e-6) satMax = 1e-6;
            sr *= 255.0 / satMax;
            sg *= 255.0 / satMax;
            sb *= 255.0 / satMax;

            double scale = normalize
                ? 1.0
                : Math.Min(1.0, Math.Pow(maxVal / 255.0, gamma) * brightnessGain);

            return (
                Math.Clamp((int)Math.Round(sr * scale), 0, 255),
                Math.Clamp((int)Math.Round(sg * scale), 0, 255),
                Math.Clamp((int)Math.Round(sb * scale), 0, 255)
            );
        }
    }
}
