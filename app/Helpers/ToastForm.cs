using GHelper.TUF;
using GHelper.USB;
using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace GHelper.Helpers
{

    static class Drawing
    {

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            Size size = new Size(diameter, diameter);
            Rectangle arc = new Rectangle(bounds.Location, size);
            GraphicsPath path = new GraphicsPath();

            if (radius == 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundedRectangle(this Graphics graphics, Brush brush, Rectangle bounds, int cornerRadius)
        {
            using (GraphicsPath path = RoundedRect(bounds, cornerRadius))
            {
                graphics.FillPath(brush, path);
            }
        }
    }

    public enum ToastIcon
    {
        BrightnessUp,
        BrightnessDown,
        BacklightUp,
        BacklightDown,
        Touchpad,
        Microphone,
        MicrophoneMute,
        FnLock,
        Battery,
        Charger,
        Controller
    }

    public class ToastForm : OSDNativeForm
    {

        protected static string toastText = "Balanced";
        protected static ToastIcon? toastIcon = null;
        protected static AuraMode? toastAuraMode = null;
        protected static (Color c1, Color c2, string? subtitle)? toastAccent = null;

        protected static System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private static readonly Dictionary<string, AuraMode> _modeNameCache = new(StringComparer.OrdinalIgnoreCase);

        static ToastForm()
        {
            try
            {
                foreach (var effect in LightingCatalog.Effects)
                {
                    _modeNameCache[effect.DisplayName] = effect.Mode;
                }
            }
            catch { }
        }

        public ToastForm()
        {
            timer.Tick += timer_Tick;
            timer.Enabled = false;
            timer.Interval = 2000;
        }

        private static readonly Font _toastFont = new Font("Segoe UI", 34f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly SolidBrush _toastBrush = new SolidBrush(Color.FromArgb(160, Color.Black));
        private static readonly SolidBrush _toastTextBrush = new SolidBrush(Color.White);
        private static readonly StringFormat _toastFormat = new StringFormat
        {
            LineAlignment = StringAlignment.Center,
            Alignment = StringAlignment.Center
        };

        public static (Color c1, Color c2, string? subtitle) GetAuraModeAccents(AuraMode mode)
        {
            return mode switch
            {
                // ASUS Native
                AuraMode.AuraStatic => (
                    Aura.Color1.IsEmpty || Aura.Color1 == Color.Black ? Color.FromArgb(0, 200, 255) : Aura.Color1,
                    Aura.Color1.IsEmpty || Aura.Color1 == Color.Black ? Color.FromArgb(0, 200, 255) : Aura.Color1,
                    "STATIC"
                ),
                AuraMode.AuraBreathe => (
                    Aura.Color1.IsEmpty || Aura.Color1 == Color.Black ? Color.FromArgb(0, 200, 255) : Aura.Color1,
                    Aura.Color2.IsEmpty || Aura.Color2 == Color.Black ? Color.FromArgb(255, 0, 128) : Aura.Color2,
                    "BREATHING"
                ),
                AuraMode.AuraColorCycle => (Color.FromArgb(255, 0, 128), Color.FromArgb(0, 255, 230), "COLOR CYCLE"),
                AuraMode.AuraRainbow => (Color.FromArgb(255, 30, 80), Color.FromArgb(0, 220, 255), "RAINBOW"),
                AuraMode.Star or AuraMode.Starlight or AuraMode.StarryNight => (Color.FromArgb(255, 215, 0), Color.FromArgb(120, 80, 255), "STARLIGHT"),
                AuraMode.Rain or AuraMode.Raindrop => (Color.FromArgb(70, 200, 255), Color.FromArgb(0, 80, 200), "RAINDROP"),
                AuraMode.Highlight => (Color.FromArgb(255, 30, 80), Color.FromArgb(255, 200, 0), "HIGHLIGHT"),
                AuraMode.Laser => (Color.FromArgb(255, 0, 150), Color.FromArgb(0, 255, 255), "LASER"),
                AuraMode.Ripple or AuraMode.WaterRipple => (Color.FromArgb(0, 240, 255), Color.FromArgb(0, 80, 255), "WATER RIPPLE"),
                AuraMode.AuraStrobe or AuraMode.Flash => (Color.FromArgb(255, 255, 255), Color.FromArgb(255, 230, 100), "STROBE"),
                AuraMode.Comet => (Color.FromArgb(255, 120, 0), Color.FromArgb(255, 230, 80), "COMET"),
                AuraMode.Wave or AuraMode.SmoothWave or AuraMode.Flow => (Color.FromArgb(0, 220, 200), Color.FromArgb(0, 128, 255), "WAVE"),
                AuraMode.Marquee => (Color.FromArgb(255, 200, 0), Color.FromArgb(255, 30, 60), "MARQUEE"),
                AuraMode.GRADIENT => (
                    Aura.Color1.IsEmpty ? Color.FromArgb(0, 150, 255) : Aura.Color1,
                    Aura.Color2.IsEmpty ? Color.FromArgb(255, 50, 150) : Aura.Color2,
                    "GRADIENT"
                ),
                AuraMode.GlowingYoYo => (Color.FromArgb(170, 60, 255), Color.FromArgb(0, 240, 130), "GLOWING YO-YO"),
                AuraMode.SpectrumCycling => (Color.FromArgb(0, 255, 200), Color.FromArgb(255, 50, 180), "SPECTRUM CYCLE"),

                // 1. Basic RGB
                AuraMode.Pulse => (Color.FromArgb(255, 20, 60), Color.FromArgb(255, 120, 160), "PULSE"),
                AuraMode.RainbowWave or AuraMode.SpiralRainbow => (Color.FromArgb(255, 0, 100), Color.FromArgb(0, 230, 255), "RAINBOW WAVE"),
                AuraMode.Smooth => (Color.FromArgb(0, 180, 255), Color.FromArgb(180, 0, 255), "SMOOTH"),
                AuraMode.Off => (Color.FromArgb(100, 100, 110), Color.FromArgb(50, 50, 55), "LIGHTING OFF"),

                // 2. Moving Effects
                AuraMode.Swipe or AuraMode.Scan or AuraMode.ScannerCylon => (Color.FromArgb(255, 0, 30), Color.FromArgb(140, 0, 20), "SCANNER"),
                AuraMode.Snake => (Color.FromArgb(0, 255, 100), Color.FromArgb(0, 180, 255), "SNAKE"),
                AuraMode.Ribbon => (Color.FromArgb(255, 0, 200), Color.FromArgb(120, 0, 255), "RIBBON"),
                AuraMode.Crosshair => (Color.FromArgb(255, 20, 50), Color.FromArgb(255, 255, 255), "CROSSHAIR"),

                // 3. Reactive Effects
                AuraMode.Reactive => (Color.FromArgb(255, 170, 0), Color.FromArgb(255, 240, 100), "REACTIVE · TYPE KEYS"),
                AuraMode.ReactiveFade => (Color.FromArgb(255, 255, 255), Color.FromArgb(30, 100, 255), "FADE · TYPE KEYS"),
                AuraMode.ReactivePunch => (Color.FromArgb(255, 30, 80), Color.FromArgb(255, 160, 0), "PUNCH · TYPE KEYS"),
                AuraMode.ReactiveTornado => (Color.FromArgb(255, 80, 0), Color.FromArgb(255, 200, 0), "TORNADO · TYPE KEYS"),
                AuraMode.TypingRainbowRipple => (Color.FromArgb(255, 0, 128), Color.FromArgb(0, 255, 200), "RIPPLE · TYPE KEYS"),
                AuraMode.MouseReactiveAura => (Color.FromArgb(255, 255, 255), Color.FromArgb(60, 180, 255), "MOUSE · CLICK"),
                AuraMode.OmniReactive => (Color.FromArgb(208, 160, 255), Color.FromArgb(0, 200, 140), "OMNI · KEYS & MOUSE"), // Lilac & Jade

                // 4. Special Effects
                AuraMode.Sparkle => (Color.FromArgb(230, 255, 255), Color.FromArgb(128, 210, 255), "SPARKLE"),
                AuraMode.Lightning => (Color.FromArgb(150, 0, 255), Color.FromArgb(255, 255, 255), "LIGHTNING"),
                AuraMode.Fire or AuraMode.RealisticFire or AuraMode.Fireball => (Color.FromArgb(255, 70, 0), Color.FromArgb(255, 215, 0), "FIRE"),
                AuraMode.MeteorShower => (Color.FromArgb(255, 100, 0), Color.FromArgb(255, 230, 100), "METEOR SHOWER"),
                AuraMode.Snowing => (Color.FromArgb(210, 245, 255), Color.FromArgb(120, 200, 255), "SNOWING"),
                AuraMode.AuroraBorealis => (Color.FromArgb(0, 255, 140), Color.FromArgb(145, 40, 255), "AURORA BOREALIS"),
                AuraMode.OceanWave => (Color.FromArgb(0, 40, 160), Color.FromArgb(0, 230, 200), "OCEAN WAVE"),
                AuraMode.Nebula => (Color.FromArgb(123, 31, 162), Color.FromArgb(0, 229, 255), "NEBULA"),
                AuraMode.Heartbeat => (Color.FromArgb(255, 0, 50), Color.FromArgb(255, 100, 140), "HEARTBEAT"),
                AuraMode.Random => (Color.FromArgb(255, 0, 210), Color.FromArgb(0, 255, 130), "RANDOM"),

                // 5. Audio Modes
                AuraMode.MusicMode or AuraMode.AUDIO or AuraMode.AUDIOPULSE or AuraMode.FrequencyVisualizer or AuraMode.AudioSparkle or AuraMode.AudioRipple =>
                    (Color.FromArgb(0, 230, 255), Color.FromArgb(224, 64, 251), "AUDIO · PLAY SOUND"),

                // 6. Smart & Telemetry
                AuraMode.ScreenAmbiance or AuraMode.AMBIENT => (Color.FromArgb(0, 200, 255), Color.FromArgb(255, 130, 0), "SCREEN AMBIANCE"),
                AuraMode.TemperatureMode or AuraMode.CPUTemperature or AuraMode.HEATMAP => (Color.FromArgb(0, 136, 255), Color.FromArgb(255, 30, 30), "TEMPERATURE"),
                AuraMode.SystemMonitor or AuraMode.CPURAMVisualizer => (Color.FromArgb(0, 210, 255), Color.FromArgb(0, 255, 100), "SYSTEM MONITOR"),
                AuraMode.BATTERY => (Color.FromArgb(0, 230, 118), Color.FromArgb(255, 214, 0), "BATTERY"),
                AuraMode.GPUMODE => (Color.FromArgb(255, 160, 0), Color.FromArgb(0, 230, 150), "GPU MODE"),
                AuraMode.WPMHeatMap => (Color.FromArgb(255, 110, 0), Color.FromArgb(255, 20, 60), "WPM SPEED"),
                AuraMode.PomodoroTimer => (Color.FromArgb(0, 200, 83), Color.FromArgb(255, 171, 0), "POMODORO"),

                // 7. Customization
                AuraMode.CustomLighting or AuraMode.PerKeyRGB or AuraMode.ZoneBasedRGB or AuraMode.IndividualColor or
                AuraMode.StaticMultiColor or AuraMode.ColorSweep or AuraMode.ColorScan or AuraMode.ChromaticBreath or
                AuraMode.PartyMode or AuraMode.AuraCreator or AuraMode.ZONETEST =>
                    (Color.FromArgb(255, 0, 128), Color.FromArgb(0, 240, 255), "CUSTOM LIGHTING"),

                // 8. Curated Themes
                AuraMode.ThemeCyberpunk => (Color.FromArgb(255, 0, 127), Color.FromArgb(0, 240, 255), "CYBERPUNK"),
                AuraMode.ThemeSynthwave => (Color.FromArgb(255, 20, 147), Color.FromArgb(75, 0, 130), "SYNTHWAVE"),
                AuraMode.ThemeMatrix => (Color.FromArgb(0, 255, 65), Color.FromArgb(0, 70, 20), "MATRIX"),
                AuraMode.ThemeSunset => (Color.FromArgb(255, 107, 53), Color.FromArgb(74, 21, 75), "SUNSET"),
                AuraMode.ThemeNeon => (Color.FromArgb(57, 255, 20), Color.FromArgb(255, 7, 58), "NEON"),
                AuraMode.ThemeInferno => (Color.FromArgb(224, 17, 95), Color.FromArgb(255, 179, 0), "INFERNO"),
                AuraMode.ThemePastel => (Color.FromArgb(179, 157, 219), Color.FromArgb(128, 203, 196), "PASTEL"),
                AuraMode.ThemePolice => (Color.FromArgb(0, 60, 255), Color.FromArgb(255, 0, 0), "POLICE"),

                _ => (Color.FromArgb(0, 200, 255), Color.FromArgb(150, 0, 255), "LIGHTING MODE")
            };
        }

        private static bool TryFindAuraMode(string text, out AuraMode mode)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                mode = default;
                return false;
            }

            string trimmed = text.Trim();
            if (_modeNameCache.TryGetValue(trimmed, out mode))
                return true;

            foreach (var kvp in _modeNameCache)
            {
                if (string.Equals(kvp.Key, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    mode = kvp.Value;
                    return true;
                }
            }

            mode = default;
            return false;
        }

        // === High-Quality Real Vector Icon Renderers ===

        private static void DrawFlameIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            using GraphicsPath outer = new GraphicsPath();
            outer.StartFigure();
            outer.AddBezier(
                new Point(cx, b.Bottom - 4),
                new Point(b.Left + 4, b.Bottom - 12),
                new Point(b.Left + 6, b.Top + 18),
                new Point(cx - 6, b.Top + 2)
            );
            outer.AddBezier(
                new Point(cx - 6, b.Top + 2),
                new Point(cx + 2, b.Top + 14),
                new Point(cx + 8, b.Top + 8),
                new Point(cx + 10, b.Top + 4)
            );
            outer.AddBezier(
                new Point(cx + 10, b.Top + 4),
                new Point(b.Right - 4, b.Top + 20),
                new Point(b.Right - 6, b.Bottom - 12),
                new Point(cx, b.Bottom - 4)
            );
            outer.CloseFigure();

            using (LinearGradientBrush brushOuter = new LinearGradientBrush(b, Color.FromArgb(255, 60, 0), Color.FromArgb(255, 180, 0), LinearGradientMode.Vertical))
            {
                g.FillPath(brushOuter, outer);
            }

            using GraphicsPath inner = new GraphicsPath();
            inner.StartFigure();
            inner.AddBezier(
                new Point(cx, b.Bottom - 8),
                new Point(b.Left + 14, b.Bottom - 16),
                new Point(b.Left + 14, b.Top + 24),
                new Point(cx, b.Top + 16)
            );
            inner.AddBezier(
                new Point(cx, b.Top + 16),
                new Point(b.Right - 14, b.Top + 24),
                new Point(b.Right - 14, b.Bottom - 16),
                new Point(cx, b.Bottom - 8)
            );
            inner.CloseFigure();

            using (LinearGradientBrush brushInner = new LinearGradientBrush(b, Color.FromArgb(255, 220, 0), Color.FromArgb(255, 255, 200), LinearGradientMode.Vertical))
            {
                g.FillPath(brushInner, inner);
            }
        }

        private static void DrawLightningIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            Point[] pts = new Point[]
            {
                new Point(cx + 4, b.Top + 4),
                new Point(b.Left + 12, b.Top + 24),
                new Point(cx + 1, b.Top + 24),
                new Point(cx - 8, b.Bottom - 4),
                new Point(b.Right - 10, b.Top + 18),
                new Point(cx + 2, b.Top + 18)
            };
            using GraphicsPath path = new GraphicsPath();
            path.AddPolygon(pts);

            using (Pen glowPen = new Pen(Color.FromArgb(120, c1), 4f) { LineJoin = LineJoin.Round })
            {
                g.DrawPath(glowPen, path);
            }
            using (LinearGradientBrush brush = new LinearGradientBrush(b, c2, Color.White, 45f))
            {
                g.FillPath(brush, path);
            }
            using (Pen corePen = new Pen(Color.White, 1.2f) { LineJoin = LineJoin.Round })
            {
                g.DrawPath(corePen, path);
            }
        }

        private static void DrawWaterRippleIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2 + 3;

            using (Pen p3 = new Pen(Color.FromArgb(90, c1), 1.8f))
            {
                g.DrawEllipse(p3, cx - 22, cy - 11, 44, 22);
            }
            using (Pen p2 = new Pen(Color.FromArgb(180, c1), 2.2f))
            {
                g.DrawEllipse(p2, cx - 14, cy - 7, 28, 14);
            }
            using (Pen p1 = new Pen(Color.FromArgb(255, c2), 2.5f))
            {
                g.DrawEllipse(p1, cx - 7, cy - 3, 14, 7);
            }

            using (SolidBrush dropBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(dropBrush, cx - 3, cy - 15, 6, 8);
            }
        }

        private static void DrawWaveIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int left = b.Left + 4;
            int right = b.Right - 4;
            int w = right - left;
            int cy = b.Top + b.Height / 2;

            using (GraphicsPath wave1 = new GraphicsPath())
            {
                wave1.AddBezier(
                    new Point(left, cy - 6),
                    new Point(left + w / 4, cy - 18),
                    new Point(left + w / 2, cy + 8),
                    new Point(right, cy - 4)
                );
                using Pen p1 = new Pen(c1, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(p1, wave1);
            }

            using (GraphicsPath wave2 = new GraphicsPath())
            {
                wave2.AddBezier(
                    new Point(left, cy + 8),
                    new Point(left + w / 4, cy - 4),
                    new Point(left + w / 2, cy + 20),
                    new Point(right, cy + 10)
                );
                using Pen p2 = new Pen(c2, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(p2, wave2);
            }
        }

        private static void DrawStarIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;
            int rOuter = 20;
            int rInner = 6;

            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0 - Math.PI / 2.0;
                double r = (i % 2 == 0) ? rOuter : rInner;
                pts[i] = new PointF((float)(cx + r * Math.Cos(angle)), (float)(cy + r * Math.Sin(angle)));
            }

            using GraphicsPath star = new GraphicsPath();
            star.AddPolygon(pts);

            using (LinearGradientBrush br = new LinearGradientBrush(b, c1, Color.White, 45f))
            {
                g.FillPath(br, star);
            }
            using (Pen pen = new Pen(Color.White, 1.2f))
            {
                g.DrawPath(pen, star);
            }

            using (SolidBrush dotBr = new SolidBrush(Color.White))
            {
                g.FillEllipse(dotBr, b.Right - 8, b.Top + 6, 4, 4);
                g.FillEllipse(dotBr, b.Left + 6, b.Bottom - 10, 3, 3);
            }
        }

        private static void DrawSnowflakeIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;
            int len = 18;

            using Pen pen = new Pen(c1, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using Pen branchPen = new Pen(Color.White, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

            for (int i = 0; i < 6; i++)
            {
                double angle = i * Math.PI / 3.0;
                int ex = (int)(cx + len * Math.Cos(angle));
                int ey = (int)(cy + len * Math.Sin(angle));
                g.DrawLine(pen, cx, cy, ex, ey);

                int mx1 = (int)(cx + (len * 0.6) * Math.Cos(angle));
                int my1 = (int)(cy + (len * 0.6) * Math.Sin(angle));
                double bAngle1 = angle + Math.PI / 4.0;
                double bAngle2 = angle - Math.PI / 4.0;
                g.DrawLine(branchPen, mx1, my1, (int)(mx1 + 5 * Math.Cos(bAngle1)), (int)(my1 + 5 * Math.Sin(bAngle1)));
                g.DrawLine(branchPen, mx1, my1, (int)(mx1 + 5 * Math.Cos(bAngle2)), (int)(my1 + 5 * Math.Sin(bAngle2)));
            }

            using (SolidBrush core = new SolidBrush(Color.White))
            {
                g.FillEllipse(core, cx - 3, cy - 3, 6, 6);
            }
        }

        private static void DrawOmniReactiveIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            // Mini Keyboard on left (Lilac #D0A0FF)
            Rectangle kbRect = new Rectangle(b.Left + 4, cy - 14, 22, 28);
            using (GraphicsPath kbPath = Drawing.RoundedRect(kbRect, 4))
            {
                using Pen kbPen = new Pen(c1, 1.8f);
                g.DrawPath(kbPen, kbPath);
            }
            using (SolidBrush keyBrush = new SolidBrush(c1))
            {
                g.FillRectangle(keyBrush, kbRect.Left + 3, kbRect.Top + 4, 4, 3);
                g.FillRectangle(keyBrush, kbRect.Left + 9, kbRect.Top + 4, 4, 3);
                g.FillRectangle(keyBrush, kbRect.Left + 15, kbRect.Top + 4, 4, 3);

                g.FillRectangle(keyBrush, kbRect.Left + 3, kbRect.Top + 10, 4, 3);
                g.FillRectangle(keyBrush, kbRect.Left + 9, kbRect.Top + 10, 4, 3);
                g.FillRectangle(keyBrush, kbRect.Left + 15, kbRect.Top + 10, 4, 3);

                g.FillRectangle(keyBrush, kbRect.Left + 5, kbRect.Top + 17, 12, 4);
            }

            // Mini Mouse on right (Jade #00C88C)
            Rectangle mouseRect = new Rectangle(b.Left + 28, cy - 14, 18, 28);
            using (GraphicsPath mousePath = Drawing.RoundedRect(mouseRect, 8))
            {
                using Pen mousePen = new Pen(c2, 1.8f);
                g.DrawPath(mousePen, mousePath);
            }
            using (Pen divPen = new Pen(c2, 1.2f))
            {
                g.DrawLine(divPen, mouseRect.Left, mouseRect.Top + 10, mouseRect.Right, mouseRect.Top + 10);
                g.DrawLine(divPen, mouseRect.Left + mouseRect.Width / 2, mouseRect.Top, mouseRect.Left + mouseRect.Width / 2, mouseRect.Top + 10);
            }
            using (SolidBrush wheelBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(wheelBrush, mouseRect.Left + mouseRect.Width / 2 - 2, mouseRect.Top + 4, 4, 6);
            }

            // Energy wave between keyboard and mouse
            using (Pen arcPen = new Pen(Color.White, 1.2f) { DashStyle = DashStyle.Dot })
            {
                g.DrawArc(arcPen, cx - 12, cy - 18, 24, 36, 270, 180);
            }
        }

        private static void DrawAudioIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int left = b.Left + 6;
            int base_y = b.Bottom - 6;
            int[] heights = { 12, 22, 32, 24, 14 };
            int barWidth = 4;
            int gap = 3;

            for (int i = 0; i < 5; i++)
            {
                int h = heights[i];
                Rectangle bar = new Rectangle(left + i * (barWidth + gap), base_y - h, barWidth, h);
                using GraphicsPath p = Drawing.RoundedRect(bar, 2);
                using LinearGradientBrush br = new LinearGradientBrush(bar, c1, c2, LinearGradientMode.Vertical);
                g.FillPath(br, p);
            }

            int nx = b.Right - 10;
            int ny = b.Top + 6;
            using (Pen notePen = new Pen(Color.White, 2f))
            {
                g.DrawLine(notePen, nx, ny, nx, ny + 14);
                g.DrawLine(notePen, nx, ny, nx + 6, ny - 2);
            }
            using (SolidBrush noteHead = new SolidBrush(Color.White))
            {
                g.FillEllipse(noteHead, nx - 4, ny + 11, 6, 5);
            }
        }

        private static void DrawHeartbeatIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2 - 2;

            using GraphicsPath heart = new GraphicsPath();
            heart.StartFigure();
            heart.AddBezier(new Point(cx, cy + 14), new Point(cx - 16, cy + 2), new Point(cx - 18, cy - 14), new Point(cx - 8, cy - 14));
            heart.AddBezier(new Point(cx - 8, cy - 14), new Point(cx, cy - 8), new Point(cx, cy - 8), new Point(cx, cy - 4));
            heart.AddBezier(new Point(cx, cy - 4), new Point(cx, cy - 8), new Point(cx, cy - 8), new Point(cx + 8, cy - 14));
            heart.AddBezier(new Point(cx + 8, cy - 14), new Point(cx + 18, cy - 14), new Point(cx + 16, cy + 2), new Point(cx, cy + 14));
            heart.CloseFigure();

            using (LinearGradientBrush br = new LinearGradientBrush(b, c1, c2, LinearGradientMode.Vertical))
            {
                g.FillPath(br, heart);
            }

            Point[] ecg = new Point[]
            {
                new Point(b.Left + 4, cy + 2),
                new Point(cx - 10, cy + 2),
                new Point(cx - 6, cy - 10),
                new Point(cx - 2, cy + 10),
                new Point(cx + 2, cy - 6),
                new Point(cx + 6, cy + 2),
                new Point(b.Right - 4, cy + 2)
            };
            using (Pen ecgPen = new Pen(Color.White, 2f) { LineJoin = LineJoin.Round })
            {
                g.DrawLines(ecgPen, ecg);
            }
        }

        private static void DrawRainbowIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Bottom - 6;

            Color[] colors = new Color[]
            {
                Color.FromArgb(255, 30, 80),   // Red
                Color.FromArgb(255, 180, 0),   // Yellow
                Color.FromArgb(0, 230, 100),   // Green
                Color.FromArgb(0, 200, 255),   // Cyan
                Color.FromArgb(170, 50, 255)   // Purple
            };

            for (int i = 0; i < colors.Length; i++)
            {
                int r = 24 - i * 4;
                using Pen pen = new Pen(colors[i], 3f);
                g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, 180, 180);
            }
        }

        private static void DrawRainIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + 14;

            using GraphicsPath cloud = new GraphicsPath();
            cloud.AddArc(cx - 16, cy - 6, 12, 12, 180, 180);
            cloud.AddArc(cx - 8, cy - 14, 16, 16, 180, 180);
            cloud.AddArc(cx + 4, cy - 8, 14, 14, 270, 180);
            cloud.AddLine(cx + 14, cy + 6, cx - 16, cy + 6);
            cloud.CloseFigure();

            using (SolidBrush br = new SolidBrush(Color.FromArgb(220, 240, 255)))
            {
                g.FillPath(br, cloud);
            }

            using (Pen rainPen = new Pen(c1, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(rainPen, cx - 10, cy + 12, cx - 13, cy + 22);
                g.DrawLine(rainPen, cx - 2, cy + 10, cx - 5, cy + 24);
                g.DrawLine(rainPen, cx + 6, cy + 12, cx + 3, cy + 22);
            }
        }

        private static void DrawThermometerIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            Rectangle bulb = new Rectangle(cx - 7, b.Bottom - 18, 14, 14);
            Rectangle stem = new Rectangle(cx - 4, b.Top + 6, 8, b.Height - 20);

            using GraphicsPath path = new GraphicsPath();
            path.AddArc(stem.Left, stem.Top, stem.Width, stem.Width, 180, 180);
            path.AddLine(stem.Right, stem.Top + stem.Width / 2, stem.Right, bulb.Top + 2);
            path.AddArc(bulb.Left, bulb.Top, bulb.Width, bulb.Height, 300, 300);
            path.AddLine(stem.Left, bulb.Top + 2, stem.Left, stem.Top + stem.Width / 2);
            path.CloseFigure();

            using (LinearGradientBrush br = new LinearGradientBrush(b, c2, c1, LinearGradientMode.Vertical))
            {
                g.FillPath(br, path);
            }
            using (Pen p = new Pen(Color.White, 1.5f))
            {
                g.DrawPath(p, path);
            }
            using (Pen tick = new Pen(Color.White, 1.2f))
            {
                g.DrawLine(tick, cx + 6, b.Top + 12, cx + 10, b.Top + 12);
                g.DrawLine(tick, cx + 6, b.Top + 18, cx + 11, b.Top + 18);
                g.DrawLine(tick, cx + 6, b.Top + 24, cx + 10, b.Top + 24);
            }
        }

        private static void DrawBatteryIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            Rectangle body = new Rectangle(cx - 16, cy - 9, 28, 18);
            using (GraphicsPath p = Drawing.RoundedRect(body, 3))
            using (Pen pen = new Pen(Color.White, 1.8f))
            {
                g.DrawPath(pen, p);
            }
            using (SolidBrush nub = new SolidBrush(Color.White))
            {
                g.FillRectangle(nub, body.Right, cy - 4, 3, 8);
            }
            using (SolidBrush bar = new SolidBrush(c1))
            {
                g.FillRectangle(bar, body.Left + 3, body.Top + 3, 6, 12);
                g.FillRectangle(bar, body.Left + 11, body.Top + 3, 6, 12);
                g.FillRectangle(bar, body.Left + 19, body.Top + 3, 6, 12);
            }
        }

        private static void DrawCrosshairIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            using (Pen pen = new Pen(c1, 1.8f))
            {
                g.DrawEllipse(pen, cx - 14, cy - 14, 28, 28);
                g.DrawEllipse(pen, cx - 6, cy - 6, 12, 12);
                g.DrawLine(pen, cx - 18, cy, cx - 8, cy);
                g.DrawLine(pen, cx + 8, cy, cx + 18, cy);
                g.DrawLine(pen, cx, cy - 18, cx, cy - 8);
                g.DrawLine(pen, cx, cy + 8, cx, cy + 18);
            }
            using (SolidBrush dot = new SolidBrush(c2))
            {
                g.FillEllipse(dot, cx - 2, cy - 2, 4, 4);
            }
        }

        private static void DrawCometIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int hx = b.Right - 8;
            int hy = b.Top + 8;

            using (Pen t1 = new Pen(Color.FromArgb(200, c1), 3f) { StartCap = LineCap.Round })
            using (Pen t2 = new Pen(Color.FromArgb(140, c2), 2f) { StartCap = LineCap.Round })
            using (Pen t3 = new Pen(Color.FromArgb(80, c1), 1.5f) { StartCap = LineCap.Round })
            {
                g.DrawLine(t1, hx - 4, hy + 4, b.Left + 4, b.Bottom - 4);
                g.DrawLine(t2, hx - 2, hy + 8, b.Left + 10, b.Bottom - 2);
                g.DrawLine(t3, hx - 8, hy + 2, b.Left + 2, b.Bottom - 10);
            }

            using (SolidBrush br = new SolidBrush(Color.White))
            {
                g.FillEllipse(br, hx - 6, hy - 6, 12, 12);
            }
            using (Pen p = new Pen(c1, 2f))
            {
                g.DrawEllipse(p, hx - 6, hy - 6, 12, 12);
            }
        }

        private static void DrawMatrixIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int left = b.Left + 8;
            int top = b.Top + 6;
            int[] colX = { left, left + 9, left + 18, left + 27 };

            using (SolidBrush faint = new SolidBrush(Color.FromArgb(120, c2)))
            using (SolidBrush bright = new SolidBrush(c1))
            using (SolidBrush lead = new SolidBrush(Color.White))
            {
                g.FillRectangle(faint, colX[0], top, 4, 4);
                g.FillRectangle(bright, colX[0], top + 7, 4, 4);
                g.FillRectangle(bright, colX[0], top + 14, 4, 4);
                g.FillRectangle(lead, colX[0], top + 21, 4, 4);

                g.FillRectangle(bright, colX[1], top + 4, 4, 4);
                g.FillRectangle(bright, colX[1], top + 11, 4, 4);
                g.FillRectangle(lead, colX[1], top + 18, 4, 4);

                g.FillRectangle(faint, colX[2], top, 4, 4);
                g.FillRectangle(bright, colX[2], top + 8, 4, 4);
                g.FillRectangle(bright, colX[2], top + 16, 4, 4);
                g.FillRectangle(bright, colX[2], top + 24, 4, 4);
                g.FillRectangle(lead, colX[2], top + 31, 4, 4);

                g.FillRectangle(bright, colX[3], top + 6, 4, 4);
                g.FillRectangle(lead, colX[3], top + 14, 4, 4);
            }
        }

        private static void DrawCyberpunkIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            Rectangle sunRect = new Rectangle(cx - 16, cy - 16, 32, 32);
            using (LinearGradientBrush sunBr = new LinearGradientBrush(sunRect, c1, c2, LinearGradientMode.Vertical))
            {
                g.FillPie(sunBr, sunRect.Left, sunRect.Top, sunRect.Width, sunRect.Height, 180, 180);
            }

            using (Pen bgPen = new Pen(Color.FromArgb(160, Color.Black), 2f))
            {
                g.DrawLine(bgPen, sunRect.Left + 2, cy - 4, sunRect.Right - 2, cy - 4);
                g.DrawLine(bgPen, sunRect.Left + 6, cy - 9, sunRect.Right - 6, cy - 9);
            }

            using (Pen hPen = new Pen(c2, 2f))
            {
                g.DrawLine(hPen, b.Left + 4, cy + 1, b.Right - 4, cy + 1);
            }

            using (Pen gPen = new Pen(Color.FromArgb(140, c2), 1.2f))
            {
                g.DrawLine(gPen, cx - 14, b.Bottom - 6, cx - 6, cy + 1);
                g.DrawLine(gPen, cx, b.Bottom - 6, cx, cy + 1);
                g.DrawLine(gPen, cx + 14, b.Bottom - 6, cx + 6, cy + 1);
            }
        }

        private static void DrawTimerIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2 + 2;

            using (SolidBrush btn = new SolidBrush(Color.White))
            {
                g.FillRectangle(btn, cx - 3, b.Top + 4, 6, 4);
            }
            using (Pen p = new Pen(c1, 2f))
            {
                g.DrawEllipse(p, cx - 14, cy - 14, 28, 28);
            }
            using (Pen hand = new Pen(c2, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(hand, cx, cy, cx + 7, cy - 7);
            }
            using (SolidBrush dot = new SolidBrush(Color.White))
            {
                g.FillEllipse(dot, cx - 2, cy - 2, 4, 4);
            }
        }

        private static void DrawSnakeIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int left = b.Left + 6;
            int cy = b.Top + b.Height / 2;

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(
                    new Point(left, cy + 8),
                    new Point(left + 10, cy - 14),
                    new Point(left + 22, cy + 14),
                    new Point(b.Right - 10, cy - 8)
                );
                using Pen p = new Pen(c1, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(p, path);
            }
            using (SolidBrush head = new SolidBrush(Color.White))
            {
                g.FillEllipse(head, b.Right - 12, cy - 12, 8, 8);
            }
        }

        private static void DrawPulseRingsIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            using (Pen p3 = new Pen(Color.FromArgb(70, c1), 1.5f))
            {
                g.DrawEllipse(p3, cx - 18, cy - 18, 36, 36);
            }
            using (Pen p2 = new Pen(Color.FromArgb(140, c1), 2f))
            {
                g.DrawEllipse(p2, cx - 12, cy - 12, 24, 24);
            }
            using (LinearGradientBrush core = new LinearGradientBrush(new Rectangle(cx - 6, cy - 6, 12, 12), c1, c2, 45f))
            {
                g.FillEllipse(core, cx - 6, cy - 6, 12, 12);
            }
            using (Pen coreRing = new Pen(Color.White, 1.2f))
            {
                g.DrawEllipse(coreRing, cx - 6, cy - 6, 12, 12);
            }
        }

        private static void DrawKeyboardGlowIcon(Graphics g, Rectangle b, Color c1, Color c2)
        {
            int cx = b.Left + b.Width / 2;
            int cy = b.Top + b.Height / 2;

            Rectangle kb = new Rectangle(cx - 16, cy - 11, 32, 22);
            using (GraphicsPath p = Drawing.RoundedRect(kb, 3))
            using (Pen pen = new Pen(Color.White, 1.8f))
            {
                g.DrawPath(pen, p);
            }

            using (SolidBrush glow = new SolidBrush(Color.FromArgb(140, c1)))
            {
                g.FillRectangle(glow, kb.Left + 3, kb.Top + 3, kb.Width - 6, kb.Height - 6);
            }

            using (SolidBrush key = new SolidBrush(Color.White))
            {
                g.FillRectangle(key, kb.Left + 4, kb.Top + 4, 5, 4);
                g.FillRectangle(key, kb.Left + 11, kb.Top + 4, 5, 4);
                g.FillRectangle(key, kb.Left + 18, kb.Top + 4, 5, 4);
                g.FillRectangle(key, kb.Left + 25, kb.Top + 4, 4, 4);

                g.FillRectangle(key, kb.Left + 8, kb.Top + 12, 16, 4);
            }
        }

        private static void DrawModeIcon(Graphics g, AuraMode mode, Rectangle bounds, Color c1, Color c2)
        {
            switch (mode)
            {
                case AuraMode.Fire or AuraMode.RealisticFire or AuraMode.Fireball or AuraMode.ThemeInferno:
                    DrawFlameIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Lightning:
                    DrawLightningIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.WaterRipple or AuraMode.Ripple or AuraMode.TypingRainbowRipple:
                    DrawWaterRippleIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Wave or AuraMode.SmoothWave or AuraMode.Flow or AuraMode.OceanWave:
                    DrawWaveIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Star or AuraMode.Starlight or AuraMode.StarryNight or AuraMode.Sparkle:
                    DrawStarIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Snowing:
                    DrawSnowflakeIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.OmniReactive:
                    DrawOmniReactiveIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.MusicMode or AuraMode.AUDIO or AuraMode.AUDIOPULSE or AuraMode.FrequencyVisualizer or AuraMode.AudioSparkle or AuraMode.AudioRipple:
                    DrawAudioIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Heartbeat:
                    DrawHeartbeatIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.AuraRainbow or AuraMode.RainbowWave or AuraMode.SpiralRainbow or AuraMode.SpectrumCycling or AuraMode.AuraColorCycle:
                    DrawRainbowIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Rain or AuraMode.Raindrop:
                    DrawRainIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.TemperatureMode or AuraMode.CPUTemperature or AuraMode.HEATMAP:
                    DrawThermometerIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.BATTERY:
                    DrawBatteryIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Crosshair or AuraMode.Highlight or AuraMode.Laser:
                    DrawCrosshairIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Comet or AuraMode.MeteorShower:
                    DrawCometIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.ThemeMatrix:
                    DrawMatrixIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.ThemeCyberpunk or AuraMode.ThemeSynthwave or AuraMode.ThemeSunset:
                    DrawCyberpunkIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.PomodoroTimer or AuraMode.WPMHeatMap:
                    DrawTimerIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Snake:
                    DrawSnakeIcon(g, bounds, c1, c2);
                    break;
                case AuraMode.Pulse or AuraMode.AuraBreathe or AuraMode.ChromaticBreath:
                    DrawPulseRingsIcon(g, bounds, c1, c2);
                    break;
                default:
                    DrawKeyboardGlowIcon(g, bounds, c1, c2);
                    break;
            }
        }

        protected override void PerformPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int cornerRadius = 14;
            e.Graphics.FillRoundedRectangle(_toastBrush, Bound, cornerRadius);

            if (toastAccent.HasValue)
            {
                var (c1, c2, subtitle) = toastAccent.Value;

                // 1. Glowing outer card border
                using (Pen borderPen = new Pen(Color.FromArgb(80, c1), 1.5f))
                {
                    using GraphicsPath borderPath = Drawing.RoundedRect(Bound, cornerRadius);
                    e.Graphics.DrawPath(borderPen, borderPath);
                }

                // 2. Left vertical accent pill
                int barMargin = 12;
                Rectangle barRect = new Rectangle(0, barMargin, 5, Bound.Height - barMargin * 2);
                using (GraphicsPath barPath = Drawing.RoundedRect(barRect, 2))
                using (LinearGradientBrush barBrush = new LinearGradientBrush(barRect, c1, c2, LinearGradientMode.Vertical))
                {
                    e.Graphics.FillPath(barBrush, barPath);
                }

                // 3. Ambient Glow behind Icon
                int iconCenterX = 52;
                int iconCenterY = Bound.Height / 2;

                using (SolidBrush glowOuter = new SolidBrush(Color.FromArgb(28, c1)))
                {
                    e.Graphics.FillEllipse(glowOuter, iconCenterX - 28, iconCenterY - 28, 56, 56);
                }
                using (SolidBrush glowMid = new SolidBrush(Color.FromArgb(60, c2)))
                {
                    e.Graphics.FillEllipse(glowMid, iconCenterX - 21, iconCenterY - 21, 42, 42);
                }

                // 4. Draw the Real Vector Icon for this mode
                Rectangle iconBox = new Rectangle(iconCenterX - 20, iconCenterY - 20, 40, 40);
                AuraMode effectiveMode = toastAuraMode ?? AuraMode.AuraStatic;
                DrawModeIcon(e.Graphics, effectiveMode, iconBox, c1, c2);

                // 5. Text Rendering (Mode Title + Subtitle)
                int shiftX = 26;

                if (!string.IsNullOrEmpty(subtitle))
                {
                    using Font titleFont = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel);
                    using Font subFont = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
                    using SolidBrush subBrush = new SolidBrush(Color.FromArgb(200, c1));

                    PointF titlePos = new PointF(Bound.Width / 2 + shiftX, Bound.Height / 2 - 10);
                    PointF subPos = new PointF(Bound.Width / 2 + shiftX, Bound.Height / 2 + 20);

                    e.Graphics.DrawString(toastText, titleFont, _toastTextBrush, titlePos, _toastFormat);
                    e.Graphics.DrawString(subtitle, subFont, subBrush, subPos, _toastFormat);
                }
                else
                {
                    e.Graphics.DrawString(toastText, _toastFont, _toastTextBrush,
                        new PointF(Bound.Width / 2 + shiftX, Bound.Height / 2), _toastFormat);
                }
            }
            else
            {
                // Standard Icon Toast
                using Bitmap? icon = toastIcon switch
                {
                    ToastIcon.BrightnessUp   => Properties.Resources.brightness_up,
                    ToastIcon.BrightnessDown => Properties.Resources.brightness_down,
                    ToastIcon.BacklightUp    => Properties.Resources.backlight_up,
                    ToastIcon.BacklightDown  => Properties.Resources.backlight_down,
                    ToastIcon.Microphone     => Properties.Resources.icons8_microphone_96,
                    ToastIcon.MicrophoneMute => Properties.Resources.icons8_mute_unmute_96,
                    ToastIcon.Touchpad       => Properties.Resources.icons8_touchpad_96,
                    ToastIcon.FnLock         => Properties.Resources.icons8_function,
                    ToastIcon.Battery        => Properties.Resources.icons8_charged_battery_96,
                    ToastIcon.Charger        => Properties.Resources.icons8_charging_battery_96,
                    ToastIcon.Controller     => Properties.Resources.icons8_controller_96,
                    _                        => null
                };

                int shiftX = 0;

                if (icon is not null)
                {
                    e.Graphics.DrawImage(icon, 18, 18, 64, 64);
                    shiftX = 40;
                }

                e.Graphics.DrawString(toastText, _toastFont, _toastTextBrush,
                    new PointF(Bound.Width / 2 + shiftX, Bound.Height / 2), _toastFormat);
            }
        }

        public static void ReadText(string text)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = "PowerShell.exe";
            startInfo.Arguments = $"-Command \"Add-Type -AssemblyName System.Speech; (New-Object System.Speech.Synthesis.SpeechSynthesizer).Speak('{text}')\"";
            startInfo.CreateNoWindow = true;
            Process.Start(startInfo);
        }

        public void RunAuraToast(AuraMode mode, string text)
        {
            if (AppConfig.Is("disable_osd")) return;

            var accents = GetAuraModeAccents(mode);
            ShowToast(text, null, mode, accents);
        }

        public void RunToast(string text, ToastIcon? icon = null)
        {
            if (AppConfig.Is("disable_osd")) return;

            AuraMode? matched = null;
            (Color c1, Color c2, string? subtitle)? accents = null;
            if (icon == ToastIcon.BacklightUp && TryFindAuraMode(text, out var m))
            {
                matched = m;
                accents = GetAuraModeAccents(m);
                icon = null;
            }

            ShowToast(text, icon, matched, accents);
        }

        private void ShowToast(string text, ToastIcon? icon, AuraMode? mode, (Color c1, Color c2, string? subtitle)? accents)
        {
            Program.settingsForm.Invoke(delegate
            {
                timer.Stop();

                toastText = text;
                toastIcon = icon;
                toastAuraMode = mode;
                toastAccent = accents;

                nint dpiContext = User32.SetThreadDpiAwarenessContext(User32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

                Screen screen1 = Screen.FromHandle(Handle);

                Width = Math.Max(340, 120 + toastText.Length * 20);
                Height = 100;
                X = screen1.Bounds.X + (screen1.Bounds.Width - Width) / 2;
                int targetBottom = Math.Min(screen1.Bounds.Y + screen1.Bounds.Height - 120, screen1.WorkingArea.Bottom - 40);
                Y = targetBottom - Height;

                Show();
                User32.SetThreadDpiAwarenessContext(dpiContext);

                timer.Start();

                Program.settingsForm.AccessibilityObject.RaiseAutomationNotification(
                    System.Windows.Forms.Automation.AutomationNotificationKind.ActionCompleted,
                    System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent,
                    text);
            });
        }

        private void timer_Tick(object? sender, EventArgs e)
        {
            Hide();
            timer.Stop();
        }
    }
}
