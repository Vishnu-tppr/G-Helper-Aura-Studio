using GHelper.Helpers;
using GHelper.USB;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace GHelper.TUF
{
    public static class TufLightingEngine
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private static Thread? _thread;
        private static volatile bool _running = false;
        private static readonly object _lock = new();

        private static AuraMode _currentMode = AuraMode.AuraStatic;
        private static Color _color1 = Color.FromArgb(0, 220, 255);
        private static Color _color2 = Color.FromArgb(255, 0, 128);
        private static AuraSpeed _speed = AuraSpeed.Normal;
        private static volatile int _speedLevel = 5;
        private static volatile int _brightness = 100;

        public static bool IsRunning => _running;
        public static int Brightness
        {
            get => _brightness;
            set => _brightness = Math.Clamp(value, 0, 100);
        }

        private static volatile bool _rainbowCacheDirty = true;
        private static Color[] _cachedRainbowStops = Array.Empty<Color>();
        private static int _cachedRainbowDir = 0;
        private static int _cachedPalIdx = 0;

        public static void InvalidateRainbowCache()
        {
            _rainbowCacheDirty = true;
        }

        private static void RefreshRainbowCacheIfNeeded()
        {
            if (!_rainbowCacheDirty && _cachedRainbowStops.Length > 0) return;

            int palIdx = AppConfig.Get("tuf_rainbow_palette", 0);
            _cachedPalIdx = palIdx;
            _cachedRainbowDir = AppConfig.Get("tuf_rainbow_direction", 0);

            var active = new List<Color>();

            if (palIdx == 0)
            {
                var allColors = LightingCatalog.GetCustomRainbowColors();
                var enabled = LightingCatalog.GetCustomRainbowEnabled();
                for (int i = 0; i < 7 && i < allColors.Count; i++)
                {
                    if (i < enabled.Length && enabled[i])
                        active.Add(allColors[i]);
                }
            }
            else if (palIdx >= 1 && palIdx <= LightingCatalog.RainbowPalettes.Count)
            {
                active.AddRange(LightingCatalog.RainbowPalettes[palIdx - 1].Colors);
            }

            if (active.Count == 0)
            {
                active.AddRange(LightingCatalog.DefaultCustomRainbowColors);
            }

            bool symmetry = AppConfig.Get("tuf_rainbow_symmetry", 0) == 1;
            if (symmetry && active.Count > 2)
            {
                var mirrored = new List<Color>(active);
                for (int j = active.Count - 2; j > 0; j--)
                    mirrored.Add(active[j]);
                active = mirrored;
            }

            _cachedRainbowStops = active.ToArray();
            _rainbowCacheDirty = false;
        }

        // === Live Audio-Reactive Telemetry & Subscription ===
        private const double AudioNoiseGate = 0.20;
        private static readonly object _audioLock = new();
        private static volatile bool _audioSubscribed = false;
        private static readonly List<double> _audioMaxes = new();
        private static double _audioLevel = 0.0;
        private static double _audioBass = 0.0;
        private static double _audioMid = 0.0;
        private static double _audioTreble = 0.0;
        private static double _audioHue = 0.0;
        private static double _audioBeatIntensity = 0.0;
        private static long _lastAudioTimestamp = 0;

        private static void OnAudioSpectrum(double[] fftMag)
        {
            if (fftMag == null || fftMag.Length < 4) return;

            int n = fftMag.Length;
            // Skip DC offset bin 0 to prevent audio driver bias from triggering false detection
            int bassStart = 1;
            int bassEnd = Math.Max(bassStart + 1, n / 4);
            int midEnd = Math.Max(bassEnd + 1, 3 * n / 4);

            double bassSum = 0;
            for (int i = bassStart; i < bassEnd; i++)
                bassSum += Math.Sqrt(fftMag[i] * 10000.0);
            double bass = bassSum / (bassEnd - bassStart);

            double midSum = 0;
            for (int i = bassEnd; i < midEnd; i++)
                midSum += Math.Sqrt(fftMag[i] * 10000.0);
            double mid = midSum / (midEnd - bassEnd);

            double trebleSum = 0;
            for (int i = midEnd; i < n; i++)
                trebleSum += Math.Sqrt(fftMag[i] * 10000.0);
            double treble = trebleSum / (n - midEnd);

            double currentMax = Math.Max(bass, Math.Max(mid * 1.2, treble * 1.5));

            lock (_audioLock)
            {
                // Strict noise gate: below threshold is absolute silence
                if (currentMax < AudioNoiseGate)
                {
                    _audioLevel *= 0.60;
                    if (_audioLevel < 0.02) _audioLevel = 0.0;
                    _audioBass = 0.0;
                    _audioMid = 0.0;
                    _audioTreble = 0.0;
                    _audioBeatIntensity = 0.0;
                    return; // Do NOT update _lastAudioTimestamp on silence
                }

                _audioMaxes.Add(currentMax);
                if (_audioMaxes.Count > 100) _audioMaxes.RemoveAt(0);

                double maxAvg = _audioMaxes.OrderByDescending(x => x).ElementAt(_audioMaxes.Count / 10);
                if (maxAvg < 2.5) maxAvg = 2.5;

                double normBass = Math.Min(1.0, bass / maxAvg);
                double normMid = Math.Min(1.0, (mid * 1.2) / maxAvg);
                double normTreble = Math.Min(1.0, (treble * 1.5) / maxAvg);
                double instantLevel = Math.Clamp(currentMax / maxAvg, 0.0, 1.0);

                // Smooth envelope with fast attack and exponential musical decay
                if (instantLevel > _audioLevel)
                {
                    _audioLevel = instantLevel;
                }
                else
                {
                    _audioLevel = _audioLevel * 0.80 + instantLevel * 0.20;
                    if (_audioLevel < 0.01) _audioLevel = 0.0;
                }

                _audioBass = _audioBass * 0.70 + normBass * 0.30;
                _audioMid = _audioMid * 0.70 + normMid * 0.30;
                _audioTreble = _audioTreble * 0.70 + normTreble * 0.30;

                // Beat detection: rapid rise in bass energy
                if (normBass > _audioBass * 1.15 && normBass > 0.20)
                {
                    _audioBeatIntensity = 1.0;
                }
                else
                {
                    _audioBeatIntensity *= 0.85;
                }

                // Spectral centroid mapped to Hue (0 = Red, 120 = Green, 240 = Blue)
                double totalEnergy = normBass + normMid + normTreble;
                if (totalEnergy > 0.03)
                {
                    double centroid = (normBass * 0.0 + normMid * 120.0 + normTreble * 240.0) / totalEnergy;
                    _audioHue = (_audioHue * 0.75 + centroid * 0.25) % 360.0;
                }

                _lastAudioTimestamp = Stopwatch.GetTimestamp();
            }
        }

        private static void SyncAudioSubscription(AuraMode mode)
        {
            bool needsAudio = LightingCatalog.IsAudioMode(mode);
            if (needsAudio)
            {
                lock (_audioLock)
                {
                    _audioLevel = 0.0;
                    _audioBass = 0.0;
                    _audioMid = 0.0;
                    _audioTreble = 0.0;
                    _audioBeatIntensity = 0.0;
                    _lastAudioTimestamp = 0;
                    _audioMaxes.Clear();
                }

                if (!_audioSubscribed)
                {
                    _audioSubscribed = AudioVisualizer.Shared.Subscribe(OnAudioSpectrum);
                    Logger.WriteLine($"[TufLightingEngine] Subscribed to AudioVisualizer for {mode}");
                }
            }
            else if (_audioSubscribed)
            {
                AudioVisualizer.Shared.Unsubscribe(OnAudioSpectrum);
                _audioSubscribed = false;
                Logger.WriteLine("[TufLightingEngine] Unsubscribed from AudioVisualizer");
            }
        }

        private static void SyncMouseHook(AuraMode mode)
        {
            try
            {
                if (mode == AuraMode.OmniReactive)
                {
                    Program.settingsForm?.BeginInvoke(new Action(() => GlobalMouseHook.Start()));
                }
                else
                {
                    Program.settingsForm?.BeginInvoke(new Action(() => GlobalMouseHook.Stop()));
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"[TufLightingEngine] SyncMouseHook error: {ex.Message}");
            }
        }

        private static readonly Dictionary<int, Color> OmniKeyColors = new()
        {
            // === Alphabet Keys (A-Z) - Creative Mnemonic Color Map ===
            ['A'] = Color.FromArgb(0, 136, 255),     // A = Azure (#0088FF)
            ['B'] = Color.FromArgb(0, 64, 255),      // B = Blue (#0040FF)
            ['C'] = Color.FromArgb(0, 240, 255),     // C = Cyan (#00F0FF)
            ['D'] = Color.FromArgb(220, 20, 60),     // D = Crimson (#DC143C)
            ['E'] = Color.FromArgb(0, 255, 128),     // E = Emerald (#00FF80)
            ['F'] = Color.FromArgb(255, 0, 220),     // F = Fuchsia (#FF00DC)
            ['G'] = Color.FromArgb(0, 255, 30),      // G = Green (#00FF1E)
            ['H'] = Color.FromArgb(255, 20, 147),    // H = Hot Pink (#FF1493)
            ['I'] = Color.FromArgb(90, 0, 220),      // I = Indigo (#5A00DC)
            ['J'] = Color.FromArgb(0, 200, 140),     // J = Jade (#00C88C)
            ['K'] = Color.FromArgb(255, 192, 0),     // K = Gold (#FFC000)
            ['L'] = Color.FromArgb(180, 140, 255),   // L = Lavender (#B48CFF)
            ['M'] = Color.FromArgb(255, 0, 200),     // M = Magenta (#FF00C8)
            ['N'] = Color.FromArgb(180, 255, 0),     // N = Neon Lime (#B4FF00)
            ['O'] = Color.FromArgb(255, 64, 0),      // O = Orange-Red (#FF4000)
            ['P'] = Color.FromArgb(150, 0, 255),     // P = Purple (#9600FF)
            ['Q'] = Color.FromArgb(255, 120, 90),    // Q = Quartz Coral (#FF785A)
            ['R'] = Color.FromArgb(255, 0, 0),       // R = Red (#FF0000)
            ['S'] = Color.FromArgb(102, 255, 194),   // S = Seafoam (#66FFC2)
            ['T'] = Color.FromArgb(0, 220, 200),     // T = Turquoise (#00DCC8)
            ['U'] = Color.FromArgb(30, 80, 255),     // U = Ultramarine (#1E50FF)
            ['V'] = Color.FromArgb(145, 40, 255),    // V = Violet (#9128FF)
            ['W'] = Color.FromArgb(220, 245, 255),   // W = Frost White (#DCF5FF)
            ['X'] = Color.FromArgb(200, 30, 255),    // X = Electric Orchid (#C81EFF)
            ['Y'] = Color.FromArgb(255, 230, 0),     // Y = Yellow (#FFE600)
            ['Z'] = Color.FromArgb(255, 140, 26),    // Z = Tangerine (#FF8C1A)

            // === Number Row (0-9) ===
            ['1'] = Color.FromArgb(224, 17, 95),     // 1 = Ruby (#E0115F)
            ['2'] = Color.FromArgb(255, 160, 96),    // 2 = Apricot (#FFA060)
            ['3'] = Color.FromArgb(255, 170, 0),     // 3 = Sun Gold (#FFAA00)
            ['4'] = Color.FromArgb(127, 255, 0),     // 4 = Chartreuse (#7FFF00)
            ['5'] = Color.FromArgb(60, 255, 160),    // 5 = Mint (#3CFFA0)
            ['6'] = Color.FromArgb(0, 255, 210),     // 6 = Aquamarine (#00FFD2)
            ['7'] = Color.FromArgb(60, 180, 255),    // 7 = Sky Blue (#3CB4FF)
            ['8'] = Color.FromArgb(40, 80, 255),     // 8 = Cobalt (#2850FF)
            ['9'] = Color.FromArgb(120, 40, 200),    // 9 = Royal Purple (#7828C8)
            ['0'] = Color.FromArgb(255, 40, 180),    // 0 = Pink Magenta (#FF28B4)

            // === Numeric Keypad (Numpad 0-9 & Math Operators) ===
            [0x60] = Color.FromArgb(255, 40, 180),   // Numpad 0 = Pink Magenta (#FF28B4)
            [0x61] = Color.FromArgb(224, 17, 95),    // Numpad 1 = Ruby (#E0115F)
            [0x62] = Color.FromArgb(255, 160, 96),   // Numpad 2 = Apricot (#FFA060)
            [0x63] = Color.FromArgb(255, 170, 0),    // Numpad 3 = Sun Gold (#FFAA00)
            [0x64] = Color.FromArgb(127, 255, 0),    // Numpad 4 = Chartreuse (#7FFF00)
            [0x65] = Color.FromArgb(60, 255, 160),   // Numpad 5 = Mint (#3CFFA0)
            [0x66] = Color.FromArgb(0, 255, 210),    // Numpad 6 = Aquamarine (#00FFD2)
            [0x67] = Color.FromArgb(60, 180, 255),   // Numpad 7 = Sky Blue (#3CB4FF)
            [0x68] = Color.FromArgb(40, 80, 255),    // Numpad 8 = Cobalt (#2850FF)
            [0x69] = Color.FromArgb(120, 40, 200),   // Numpad 9 = Royal Purple (#7828C8)
            [0x6A] = Color.FromArgb(255, 170, 0),    // Numpad * (Multiply) = Sun Gold (#FFAA00)
            [0x6B] = Color.FromArgb(0, 255, 100),    // Numpad + (Add) = Bright Emerald (#00FF64)
            [0x6C] = Color.FromArgb(128, 255, 255),  // Numpad Separator = Aqua Ice (#80FFFF)
            [0x6D] = Color.FromArgb(255, 50, 0),     // Numpad - (Subtract) = Alert Orange-Red (#FF3200)
            [0x6E] = Color.FromArgb(128, 255, 255),  // Numpad . (Decimal) = Aqua Ice (#80FFFF)
            [0x6F] = Color.FromArgb(0, 230, 180),    // Numpad / (Divide) = Mint Teal (#00E6B4)
            [0x90] = Color.FromArgb(255, 241, 118),  // Num Lock = Lemon Ice (#FFF176)
            [0x0C] = Color.FromArgb(60, 255, 160),   // Numpad 5 (Clear / NumLock off) = Mint (#3CFFA0)

            // === Function Keys (F1-F12) ===
            [0x70] = Color.FromArgb(175, 255, 255),  // F1 = Ice White-Cyan (#AFFFFF)
            [0x71] = Color.FromArgb(120, 230, 255),  // F2 = Glacier Cyan (#78E6FF)
            [0x72] = Color.FromArgb(70, 210, 255),   // F3 = Sky Ice (#46D2FF)
            [0x73] = Color.FromArgb(0, 190, 255),    // F4 = Electric Cyan (#00BEFF)
            [0x74] = Color.FromArgb(255, 240, 160),  // F5 = Pale Gold (#FFF0A0)
            [0x75] = Color.FromArgb(255, 210, 80),   // F6 = Honey (#FFD250)
            [0x76] = Color.FromArgb(255, 180, 0),    // F7 = Amber (#FFB400)
            [0x77] = Color.FromArgb(255, 150, 0),    // F8 = Deep Amber (#FF9600)
            [0x78] = Color.FromArgb(255, 100, 200),  // F9 = Synth Pink (#FF64C8)
            [0x79] = Color.FromArgb(230, 80, 255),   // F10 = Neon Violet (#E650FF)
            [0x7A] = Color.FromArgb(180, 60, 255),   // F11 = Electric Lilac (#B43CFF)
            [0x7B] = Color.FromArgb(127, 30, 200),   // F12 = Deep Violet (#7F1EC8)

            // === Modifiers, Navigation & Space ===
            [0x1B] = Color.FromArgb(255, 0, 40),     // Esc = Alert Crimson (#FF0028)
            [0x09] = Color.FromArgb(0, 230, 180),    // Tab = Mint Teal (#00E6B4)
            [0x14] = Color.FromArgb(255, 241, 118),  // Caps Lock = Lemon Ice (#FFF176)
            [0x08] = Color.FromArgb(255, 50, 0),     // Backspace = Alert Orange-Red (#FF3200)
            [0x0D] = Color.FromArgb(0, 255, 100),    // Enter = Bright Emerald (#00FF64)
            [0x20] = Color.FromArgb(170, 80, 255),   // Space = Cosmic Purple (#AA50FF)
            [0x10] = Color.FromArgb(0, 110, 255),    // Shift (Generic) = Electric Blue (#006EFF)
            [0xA0] = Color.FromArgb(0, 110, 255),    // Left Shift = Electric Blue (#006EFF)
            [0xA1] = Color.FromArgb(0, 150, 255),    // Right Shift = Bright Blue (#0096FF)
            [0x11] = Color.FromArgb(120, 0, 255),    // Ctrl (Generic) = Neon Violet (#7800FF)
            [0xA2] = Color.FromArgb(120, 0, 255),    // Left Ctrl = Neon Violet (#7800FF)
            [0xA3] = Color.FromArgb(160, 0, 255),    // Right Ctrl = Violet-Magenta (#A000FF)
            [0x12] = Color.FromArgb(255, 130, 0),    // Alt (Generic) = Warm Amber (#FF8200)
            [0xA4] = Color.FromArgb(255, 130, 0),    // Left Alt = Warm Amber (#FF8200)
            [0xA5] = Color.FromArgb(255, 160, 64),   // Right Alt = Amber Orange (#FFA040)
            [0x5B] = Color.FromArgb(192, 192, 192),  // Left Windows = Silver (#C0C0C0)
            [0x5C] = Color.FromArgb(192, 192, 192),  // Right Windows = Silver (#C0C0C0)
            [0xFF] = Color.FromArgb(255, 96, 160),   // Fn key = Soft Pink (#FF60A0)

            // === Arrow Keys (Aqua Ice #80FFFF) ===
            [0x26] = Color.FromArgb(128, 255, 255),  // Up Arrow = Aqua Ice (#80FFFF)
            [0x28] = Color.FromArgb(128, 255, 255),  // Down Arrow = Aqua Ice (#80FFFF)
            [0x25] = Color.FromArgb(128, 255, 255),  // Left Arrow = Aqua Ice (#80FFFF)
            [0x27] = Color.FromArgb(128, 255, 255),  // Right Arrow = Aqua Ice (#80FFFF)

            // === Navigation / Editing ===
            [0x2E] = Color.FromArgb(255, 0, 40),     // Delete = Alert Crimson (#FF0028)
            [0x24] = Color.FromArgb(128, 255, 255),  // Home = Aqua Ice (#80FFFF)
            [0x23] = Color.FromArgb(128, 255, 255),  // End = Aqua Ice (#80FFFF)
            [0x21] = Color.FromArgb(128, 255, 255),  // Page Up = Aqua Ice (#80FFFF)
            [0x22] = Color.FromArgb(128, 255, 255),  // Page Down = Aqua Ice (#80FFFF)
            [0x2D] = Color.FromArgb(128, 255, 255),  // Insert = Aqua Ice (#80FFFF)
            
            // === OEM Punctuation & Symbols ===
            [0xBA] = Color.FromArgb(0, 220, 200),    // ;: = Turquoise (#00DCC8)
            [0xBB] = Color.FromArgb(0, 255, 100),    // =+ = Bright Emerald (#00FF64)
            [0xBC] = Color.FromArgb(0, 240, 255),    // ,< = Cyan (#00F0FF)
            [0xBD] = Color.FromArgb(255, 50, 0),     // -_ = Orange-Red (#FF3200)
            [0xBE] = Color.FromArgb(128, 255, 255),  // .> = Aqua Ice (#80FFFF)
            [0xBF] = Color.FromArgb(0, 230, 180),    // /? = Mint Teal (#00E6B4)
            [0xC0] = Color.FromArgb(255, 140, 26),   // `~ = Tangerine (#FF8C1A)
            [0xDB] = Color.FromArgb(180, 140, 255),  // [{ = Lavender (#B48CFF)
            [0xDC] = Color.FromArgb(200, 30, 255),   // \| = Electric Orchid (#C81EFF)
            [0xDD] = Color.FromArgb(180, 140, 255),  // ]} = Lavender (#B48CFF)
            [0xDE] = Color.FromArgb(255, 160, 96),   // '" = Apricot (#FFA060)
        };

        public static void Start(AuraMode mode, Color c1, Color c2, AuraSpeed speed)
        {
            lock (_lock)
            {
                _currentMode = mode;
                _color1 = c1;
                _color2 = c2;
                _speed = speed;

                int savedSpeed = AppConfig.Get("lighting_speed", -1);
                if (savedSpeed >= 1 && savedSpeed <= 10)
                {
                    _speedLevel = savedSpeed;
                }
                else
                {
                    _speedLevel = speed switch
                    {
                        AuraSpeed.Slow => 2,
                        AuraSpeed.Fast => 8,
                        _ => 5
                    };
                }

                SyncAudioSubscription(mode);
                SyncMouseHook(mode);

                if (_running) return;

                _running = true;
                _thread = new Thread(AnimationLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.Normal,
                    Name = "TufLightingEngineThread"
                };
                _thread.Start();
                Logger.WriteLine($"[TufLightingEngine] Started animation loop for mode: {mode}");
            }
        }

        public static void Stop()
        {
            lock (_lock)
            {
                if (_audioSubscribed)
                {
                    AudioVisualizer.Shared.Unsubscribe(OnAudioSpectrum);
                    _audioSubscribed = false;
                    Logger.WriteLine("[TufLightingEngine] Unsubscribed from AudioVisualizer on Stop");
                }

                if (!_running) return;
                _running = false;
                _thread?.Join(250);
                _thread = null;
                SyncMouseHook(AuraMode.AuraStatic);
                ScreenSyncEngine.ReleaseCaptureBuffers();
                Logger.WriteLine("[TufLightingEngine] Stopped animation loop.");
            }
        }

        public static void UpdateMode(AuraMode mode)
        {
            lock (_lock)
            {
                _currentMode = mode;
                SyncAudioSubscription(mode);
                SyncMouseHook(mode);
            }
        }

        public static void UpdateColors(Color c1, Color c2)
        {
            _color1 = c1;
            _color2 = c2;
        }

        public static void UpdateSpeed(int speedLevel)
        {
            _speedLevel = Math.Clamp(speedLevel, 1, 10);
            _speed = _speedLevel <= 3 ? AuraSpeed.Slow : (_speedLevel >= 8 ? AuraSpeed.Fast : AuraSpeed.Normal);
        }

        public static void UpdateSpeed(AuraSpeed speed)
        {
            _speed = speed;
            _speedLevel = speed switch
            {
                AuraSpeed.Slow => 2,
                AuraSpeed.Fast => 8,
                _ => 5
            };
        }

        public static void UpdateBrightness(int brightness)
        {
            _brightness = Math.Clamp(brightness, 0, 100);
        }

        private static void AnimationLoop()
        {
            var sw = Stopwatch.StartNew();
            long frameCount = 0;

            double stateLevel = 0.0;
            double stateHue = 0.0;
            int stateKeystrokes = 0;
            DateTime stateLastWpm = DateTime.UtcNow;
            int stateWpm = 0;
            DateTime statePomodoroStart = DateTime.UtcNow;
            double stateTelemetryTime = 0;
            int stateCpuTemp = 40;
            int stateBattery = 100;
            int stateGpuActive = 1;
            var rand = new Random();
            double stateLastRipple = 0;
            double stateRipplePhase = 1.0;
            AuraMode stateLastMode = AuraMode.AuraStatic;
            double stateModeEnterSec = 0.0;
            Color stateAmbientColor = _color1;

            // Omni Reactive state
            double stateOmniKeyLevel = 0.0;
            Color stateOmniKeyColor = Color.Black;
            double stateOmniLeftClickLevel = 0.0;
            double stateOmniScrollbarClickLevel = 0.0;
            double stateOmniRightClickLevel = 0.0;
            double stateOmniMiddleClickLevel = 0.0;
            double stateOmniScrollLevel = 0.0;
            Color stateOmniScrollColor = Color.Black;
            double stateOmniMotionLevel = 0.0;
            POINT stateLastCursor = new POINT();
            GetCursorPos(out stateLastCursor);

            while (_running)
            {
                try
                {
                    int speedVal = Math.Clamp(_speedLevel, 1, 10);

                    int frameMs = LightingCatalog.IsAmbientMode(_currentMode)
                        ? Math.Clamp(1000 / ScreenSyncEngine.TargetFps, 16, 100)
                        : Math.Clamp(75 - speedVal * 4, 25, 60);

                    bool shouldWriteHardware = true;

                    frameCount++;
                    double sec = sw.ElapsedMilliseconds / 1000.0;
                    Color curColor = Color.Black;

                    Color c1 = _color1;
                    Color c2 = _color2;

                    if (_currentMode != stateLastMode)
                    {
                        stateLastMode = _currentMode;
                        stateModeEnterSec = sec;
                        stateLevel = 0.0;
                        stateRipplePhase = 0.0;
                        stateLastRipple = sec;
                        stateOmniKeyLevel = 0.0;
                        stateOmniKeyColor = Color.Black;
                        if (LightingCatalog.IsAmbientMode(_currentMode))
                        {
                            ScreenSyncEngine.ResetState();
                        }
                    }

                    double modeAgeSec = sec - stateModeEnterSec;

                    switch (_currentMode)
                    {
                        // === ASUS Native Aura Modes ===
                        case AuraMode.AuraStatic:
                            curColor = c1;
                            break;

                        case AuraMode.AuraBreathe:
                            {
                                double f = (1.0 - Math.Cos(2.0 * Math.PI * (sec / (3.5 / speedVal)))) / 2.0;
                                curColor = DimColor(c1, f);
                            }
                            break;

                        case AuraMode.AuraColorCycle:
                        case AuraMode.SpectrumCycling:
                            {
                                double h = (sec * (speedVal * 35.0)) % 360.0;
                                curColor = HsvToRgb(h, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.AuraRainbow:  
                        case AuraMode.RainbowWave:
                            {
                                RefreshRainbowCacheIfNeeded();
                                var activeColors = _cachedRainbowStops;
                                int dir = _cachedRainbowDir;
                                int count = activeColors.Length;

                                if (count == 0)
                                {
                                    curColor = Color.Black;
                                    break;
                                }

                                // Serene, non-flashy flowing water effect (10s to 26s full cycle matching real ASUS Aura)
                                double cycleSec = Math.Clamp(26.0 - (speedVal - 1) * 1.8, 8.0, 26.0);
                                double rawPhase = (sec % cycleSec) / cycleSec;

                                double phase = rawPhase;
                                if (dir == 1) // Anti-Clockwise
                                {
                                    phase = (1.0 - rawPhase) % 1.0;
                                }
                                else if (dir == 2) // Two-way
                                {
                                    double triPhase = (sec % (cycleSec * 2.0)) / cycleSec;
                                    phase = triPhase <= 1.0 ? triPhase : (2.0 - triPhase);
                                }

                                if (dir == 3) // Overwrite with soft non-jarring crossfade
                                {
                                    double pos = phase * count;
                                    int idx1 = (int)Math.Floor(pos) % count;
                                    int idx2 = (idx1 + 1) % count;
                                    double sub = pos - Math.Floor(pos);
                                    if (sub < 0.85)
                                    {
                                        curColor = activeColors[idx1];
                                    }
                                    else
                                    {
                                        double f = (sub - 0.85) / 0.15;
                                        curColor = BlendColorsSmooth(activeColors[idx1], activeColors[idx2], f);
                                    }
                                }
                                else // Silky smooth organic chromatic flow
                                {
                                    double pos = phase * count;
                                    int idx1 = (int)Math.Floor(pos) % count;
                                    int idx2 = (idx1 + 1) % count;
                                    double f = pos - Math.Floor(pos);
                                    curColor = BlendColorsSmooth(activeColors[idx1], activeColors[idx2], f);
                                }
                            }
                            break;

                        case AuraMode.AuraStrobe:
                            {
                                bool on = (((int)(sec * speedVal * 6)) % 2) == 0;
                                curColor = on ? c1 : Color.Black;
                            }
                            break;

                        case AuraMode.Star:
                        case AuraMode.Starlight:
                        case AuraMode.Sparkle:
                            {
                                stateLevel *= 0.75;
                                if (rand.Next(0, 100) < (speedVal * 5))
                                {
                                    stateLevel = rand.Next(60, 100) / 100.0;
                                }
                                curColor = DimColor(c1, Math.Max(0.12, stateLevel));
                            }
                            break;

                        case AuraMode.Rain:
                        case AuraMode.Raindrop:
                            {
                                stateLevel *= 0.82;
                                if (rand.Next(0, 100) < (speedVal * 6))
                                {
                                    stateLevel = 1.0;
                                }
                                curColor = DimColor(c1, Math.Max(0.06, stateLevel));
                            }
                            break;

                        case AuraMode.Highlight:
                            {
                                stateLevel *= 0.88;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }
                                curColor = (stateLevel > 0.02) ? DimColor(c1, stateLevel) : Color.Black;
                            }
                            break;

                        case AuraMode.Laser:
                            {
                                double period = Math.Max(0.25, 1.5 / speedVal);
                                double phase = (sec % period) / period;
                                double laserImpulse = Math.Exp(-1.0 * Math.Pow((phase - 0.5) * 8.0, 2.0));
                                curColor = BlendColors(DimColor(c1, 0.12), Color.White, laserImpulse);
                            }
                            break;

                        case AuraMode.Ripple:
                        case AuraMode.WaterRipple:
                            {
                                stateLevel *= 0.88;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }

                                // Continuous multi-wave concentric water ripple simulation (never black when idle)
                                double freq1 = 1.2 + speedVal * 0.45;
                                double freq2 = 2.4 + speedVal * 0.85;
                                double w1 = Math.Sin(sec * freq1);
                                double w2 = Math.Sin(sec * freq2 + 1.2);
                                double ambientWave = (w1 + w2 * 0.6) / 1.6;
                                double baseWater = 0.32 + ((ambientWave + 1.0) / 2.0) * 0.42;

                                if (stateLevel > 0.02)
                                {
                                    // Typing impact creates expanding water ripple surge and specular crest
                                    double surgeOsc = (1.0 + Math.Sin(sec * (freq2 * 2.2))) / 2.0;
                                    double rippleFactor = Math.Clamp(baseWater + stateLevel * 0.45 * surgeOsc, 0.0, 1.0);
                                    Color crest = BlendColors(c1, Color.FromArgb(200, 245, 255), stateLevel * 0.35);
                                    curColor = DimColor(crest, rippleFactor);
                                }
                                else
                                {
                                    // Ambient undulating fluid water ripples when idle
                                    curColor = DimColor(c1, baseWater);
                                }
                            }
                            break;

                        case AuraMode.Comet:
                            {
                                double period = Math.Max(0.5, 2.5 / speedVal);
                                double phase = (sec % period) / period;
                                double f = phase < 0.2 ? phase / 0.2 : Math.Exp(-3.5 * (phase - 0.2));
                                curColor = BlendColors(DimColor(c1, 0.22), Color.FromArgb(200, 240, 255), f);
                            }
                            break;

                        case AuraMode.Flash:
                            {
                                stateLevel *= 0.78;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }
                                if (stateLevel > 0.02)
                                {
                                    curColor = stateLevel > 0.75 ? Color.White : DimColor(c1, stateLevel);
                                }
                                else
                                {
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.HEATMAP:
                        case AuraMode.TemperatureMode:
                        case AuraMode.CPUTemperature:
                            {
                                if (sec > stateTelemetryTime)
                                {
                                    stateTelemetryTime = sec + 1.5;
                                    stateCpuTemp = (int)HardwareControl.GetCPUTemp();
                                }
                                if (stateCpuTemp >= 80) curColor = Color.Red;
                                else if (stateCpuTemp >= 55) curColor = Color.FromArgb(255, 180, 0);
                                else curColor = Color.FromArgb(0, 255, 60);
                            }
                            break;

                        case AuraMode.GPUMODE:
                            {
                                if (sec > stateTelemetryTime)
                                {
                                    stateTelemetryTime = sec + 2.0;
                                    stateGpuActive = Gpu.GPUModeControl.gpuMode;
                                }
                                curColor = stateGpuActive switch
                                {
                                    AsusACPI.GPUModeEco => Color.FromArgb(0, 255, 60),
                                    AsusACPI.GPUModeUltimate => Color.FromArgb(255, 0, 0),
                                    _ => Color.FromArgb(0, 220, 255)
                                };
                            }
                            break;

                        case AuraMode.AMBIENT:
                        case AuraMode.ScreenAmbiance:
                            {
                                bool preferAverage = _currentMode == AuraMode.ScreenAmbiance;
                                curColor = ScreenSyncEngine.CaptureFrame(preferAverage, out shouldWriteHardware);
                                stateAmbientColor = curColor;
                            }
                            break;

                        // === 1. Basic Modes ===
                        case AuraMode.Pulse:
                            {
                                double f = Math.Pow(Math.Max(0.0, Math.Sin(2.0 * Math.PI * (sec * (speedVal * 0.45)))), 5.0);
                                curColor = DimColor(c1, f);
                            }
                            break;

                        case AuraMode.Smooth:
                            {
                                double f = (1.0 - Math.Cos(2.0 * Math.PI * (sec / (5.0 / speedVal)))) / 2.0;
                                curColor = BlendColors(c1, c2, f);
                            }
                            break;

                        case AuraMode.Off:
                            curColor = Color.Black;
                            break;

                        // === 2. Moving Effects ===
                        case AuraMode.Wave:
                        case AuraMode.SmoothWave:
                            {
                                double f = (1.0 - Math.Cos(2.0 * Math.PI * (sec * (speedVal * 0.4)))) / 2.0;
                                curColor = DimColor(c1, 0.15 + f * 0.85);
                            }
                            break;

                        case AuraMode.SpiralRainbow:
                            {
                                double h = (sec * (speedVal * 65.0) + Math.Sin(sec * 3.0) * 45.0) % 360.0;
                                curColor = HsvToRgb(h, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.Flow:
                        case AuraMode.Swipe:
                            {
                                double phase = (sec * (speedVal * 0.8)) % 2.0;
                                double f = phase <= 1.0 ? phase : 2.0 - phase;
                                curColor = DimColor(c1, f);
                            }
                            break;

                        case AuraMode.Scan:
                        case AuraMode.ScannerCylon:
                            {
                                double period = Math.Max(0.5, 2.5 / speedVal);
                                double phase = (sec % period) / period;
                                double pos = phase <= 0.5 ? phase * 2.0 : (1.0 - phase) * 2.0;
                                double f = Math.Pow(pos, 2.5);
                                curColor = DimColor(c1, 0.08 + f * 0.92);
                            }
                            break;

                        case AuraMode.Marquee:
                            {
                                bool on = (((int)(sec * speedVal * 3)) % 2) == 0;
                                curColor = on ? c1 : Color.FromArgb(20, 20, 20);
                            }
                            break;

                        case AuraMode.Snake:
                            {
                                double f = Math.Abs(Math.Sin(sec * speedVal * 2.5));
                                curColor = DimColor(c1, Math.Pow(f, 3.0));
                            }
                            break;

                        case AuraMode.Ribbon:
                            {
                                double h1 = (sec * 40.0 * speedVal) % 360.0;
                                double h2 = (h1 + 60.0) % 360.0;
                                double f = (1.0 + Math.Sin(sec * 2.0 * speedVal)) / 2.0;
                                curColor = BlendColors(HsvToRgb(h1, 1.0, 1.0), HsvToRgb(h2, 1.0, 1.0), f);
                            }
                            break;

                        case AuraMode.Crosshair:
                            {
                                double f = Math.Pow(Math.Max(0.0, Math.Sin(sec * speedVal * 4.0)), 8.0);
                                curColor = DimColor(c1, 0.1 + f * 0.9);
                            }
                            break;

                        case AuraMode.GlowingYoYo:
                            {
                                double period = Math.Max(0.5, 2.2 / speedVal);
                                double phase = (sec % period) / period;
                                double f = Math.Pow(Math.Abs(Math.Sin(phase * Math.PI)), 1.6);
                                curColor = DimColor(c1, 0.08 + f * 0.92);
                            }
                            break;

                        // === 3. Keyboard-Reactive Effects ===
                        case AuraMode.Reactive:
                        case AuraMode.ReactiveFade:
                            {
                                stateLevel *= 0.85;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }
                                curColor = (stateLevel > 0.02) ? DimColor(c1, stateLevel) : Color.Black;
                            }
                            break;

                        case AuraMode.ReactivePunch:
                            {
                                stateLevel *= 0.78;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }
                                if (stateLevel > 0.02)
                                {
                                    curColor = stateLevel > 0.65
                                        ? BlendColors(c1, Color.White, (stateLevel - 0.65) / 0.35)
                                        : DimColor(c1, stateLevel / 0.65);
                                }
                                else
                                {
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.ReactiveTornado:
                            {
                                stateLevel *= 0.88;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        stateHue = (stateHue + 35.0) % 360.0;
                                        break;
                                    }
                                }
                                curColor = (stateLevel > 0.02) ? DimColor(HsvToRgb(stateHue, 1.0, 1.0), stateLevel) : Color.Black;
                            }
                            break;

                        case AuraMode.TypingRainbowRipple:
                            {
                                stateLevel *= 0.85;
                                for (int vk = 0x08; vk <= 0xFE; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        stateHue = rand.Next(0, 360);
                                        break;
                                    }
                                }
                                curColor = (stateLevel > 0.02) ? DimColor(HsvToRgb(stateHue, 1.0, 1.0), stateLevel) : Color.Black;
                            }
                            break;

                        case AuraMode.MouseReactiveAura:
                            {
                                stateLevel *= 0.86;
                                for (int btn = 1; btn <= 5; btn++)
                                {
                                    if ((GetAsyncKeyState(btn) & 0x8000) != 0)
                                    {
                                        stateLevel = 1.0;
                                        break;
                                    }
                                }
                                curColor = (stateLevel > 0.02) ? DimColor(c1, stateLevel) : Color.Black;
                            }
                            break;

                        case AuraMode.OmniReactive:
                            {
                                // --- 1. Keyboard Chromatic Input ---
                                bool anyKeyPressed = false;
                                int pressedCount = 0;
                                int rSum = 0, gSum = 0, bSum = 0;

                                foreach (var kvp in OmniKeyColors)
                                {
                                    if ((GetAsyncKeyState(kvp.Key) & 0x8000) != 0)
                                    {
                                        anyKeyPressed = true;
                                        pressedCount++;
                                        rSum += kvp.Value.R;
                                        gSum += kvp.Value.G;
                                        bSum += kvp.Value.B;
                                    }
                                }

                                if (anyKeyPressed && pressedCount > 0)
                                {
                                    stateOmniKeyLevel = 1.0;
                                    stateOmniKeyColor = Color.FromArgb(rSum / pressedCount, gSum / pressedCount, bSum / pressedCount);
                                }
                                else
                                {
                                    // Smooth fast decay to black on key release
                                    stateOmniKeyLevel *= 0.72;
                                    if (stateOmniKeyLevel < 0.02) stateOmniKeyLevel = 0.0;
                                }

                                // --- 2. Mouse Click Inputs ---
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceScrollbar = (double)(nowTicks - GlobalMouseHook.LastScrollbarClickTimestamp) / Stopwatch.Frequency;
                                bool isScrollbarClicked = timeSinceScrollbar < 0.35;

                                if ((GetAsyncKeyState(0x01) & 0x8000) != 0)
                                {
                                    if (isScrollbarClicked)
                                    {
                                        // Scrollbar Click: Teal (#00C8A0)
                                        stateOmniScrollbarClickLevel = 1.0;
                                        stateOmniLeftClickLevel = 0.0;
                                    }
                                    else
                                    {
                                        // Regular Left Click: Flash White (#FFFFFF)
                                        stateOmniLeftClickLevel = 1.0;
                                        stateOmniScrollbarClickLevel = 0.0;
                                    }
                                }
                                else
                                {
                                    stateOmniLeftClickLevel *= 0.74;
                                    if (stateOmniLeftClickLevel < 0.02) stateOmniLeftClickLevel = 0.0;

                                    stateOmniScrollbarClickLevel *= 0.74;
                                    if (stateOmniScrollbarClickLevel < 0.02) stateOmniScrollbarClickLevel = 0.0;
                                }

                                // Right Click: Vivid Fiery Orange Strike (#FF5A00)
                                if ((GetAsyncKeyState(0x02) & 0x8000) != 0)
                                    stateOmniRightClickLevel = 1.0;
                                else
                                {
                                    stateOmniRightClickLevel *= 0.74;
                                    if (stateOmniRightClickLevel < 0.02) stateOmniRightClickLevel = 0.0;
                                }

                                // Middle Click: Electric Deep Purple Strike (#AA00FF)
                                if ((GetAsyncKeyState(0x04) & 0x8000) != 0)
                                    stateOmniMiddleClickLevel = 1.0;
                                else
                                {
                                    stateOmniMiddleClickLevel *= 0.74;
                                    if (stateOmniMiddleClickLevel < 0.02) stateOmniMiddleClickLevel = 0.0;
                                }

                                // --- 3. Mouse Wheel Scroll (Upward/Downward Waves) ---
                                double timeSinceScroll = (double)(nowTicks - GlobalMouseHook.LastScrollTimestamp) / Stopwatch.Frequency;
                                if (timeSinceScroll < 0.35 && GlobalMouseHook.ScrollDirection != 0)
                                {
                                    double scrollPhase = timeSinceScroll / 0.35; // 0.0 -> 1.0
                                    stateOmniScrollLevel = Math.Sin(scrollPhase * Math.PI); // Smooth rise & fall wave
                                    // Scroll UP = Radiant Cyan/Ice wave; Scroll DOWN = Warm Gold/Amber wave
                                    stateOmniScrollColor = GlobalMouseHook.ScrollDirection > 0
                                        ? Color.FromArgb(0, 255, 230)
                                        : Color.FromArgb(255, 185, 0);
                                }
                                else
                                {
                                    stateOmniScrollLevel *= 0.75;
                                    if (stateOmniScrollLevel < 0.02) stateOmniScrollLevel = 0.0;
                                }

                                // --- 4. Mouse Movement (Jade #00C88C, max 100% brightness) ---
                                if (GetCursorPos(out POINT currentCursor))
                                {
                                    int dx = currentCursor.X - stateLastCursor.X;
                                    int dy = currentCursor.Y - stateLastCursor.Y;
                                    double dist = Math.Sqrt(dx * dx + dy * dy);
                                    stateLastCursor = currentCursor;

                                    if (dist > 6.0)
                                    {
                                        // Dynamic motion aura scaling up to 100% brightness (1.0)
                                        stateOmniMotionLevel = Math.Min(1.0, stateOmniMotionLevel + dist * 0.007);
                                    }
                                    else
                                    {
                                        stateOmniMotionLevel *= 0.85;
                                        if (stateOmniMotionLevel < 0.02) stateOmniMotionLevel = 0.0;
                                    }
                                }

                                // --- 5. Simultaneous Multi-Source Blending ---
                                double totalWeight = stateOmniKeyLevel 
                                                   + stateOmniLeftClickLevel 
                                                   + stateOmniScrollbarClickLevel
                                                   + stateOmniRightClickLevel 
                                                   + stateOmniMiddleClickLevel 
                                                   + stateOmniScrollLevel 
                                                   + stateOmniMotionLevel;

                                if (totalWeight <= 0.02)
                                {
                                    // Completely OFF / Black when no reaction is there
                                    curColor = Color.Black;
                                }
                                else
                                {
                                    double blendR = 0.0, blendG = 0.0, blendB = 0.0;

                                    if (stateOmniKeyLevel > 0.02)
                                    {
                                        blendR += stateOmniKeyColor.R * stateOmniKeyLevel;
                                        blendG += stateOmniKeyColor.G * stateOmniKeyLevel;
                                        blendB += stateOmniKeyColor.B * stateOmniKeyLevel;
                                    }
                                    if (stateOmniScrollbarClickLevel > 0.02)
                                    {
                                        // Scrollbar Click: Teal (#00C8A0)
                                        blendR += 0.0 * stateOmniScrollbarClickLevel;
                                        blendG += 200.0 * stateOmniScrollbarClickLevel;
                                        blendB += 160.0 * stateOmniScrollbarClickLevel;
                                    }
                                    if (stateOmniLeftClickLevel > 0.02)
                                    {
                                        // Left Click: Flash White (#FFFFFF)
                                        blendR += 255.0 * stateOmniLeftClickLevel;
                                        blendG += 255.0 * stateOmniLeftClickLevel;
                                        blendB += 255.0 * stateOmniLeftClickLevel;
                                    }
                                    if (stateOmniRightClickLevel > 0.02)
                                    {
                                        // Right Click: Orange (#FF5A00)
                                        blendR += 255.0 * stateOmniRightClickLevel;
                                        blendG += 90.0 * stateOmniRightClickLevel;
                                        blendB += 0.0 * stateOmniRightClickLevel;
                                    }
                                    if (stateOmniMiddleClickLevel > 0.02)
                                    {
                                        // Middle Click: Purple (#AA00FF)
                                        blendR += 170.0 * stateOmniMiddleClickLevel;
                                        blendG += 0.0 * stateOmniMiddleClickLevel;
                                        blendB += 255.0 * stateOmniMiddleClickLevel;
                                    }
                                    if (stateOmniScrollLevel > 0.02)
                                    {
                                        // Scroll: Rising Cyan (#00FFE6) or Falling Gold (#FFB900)
                                        blendR += stateOmniScrollColor.R * stateOmniScrollLevel;
                                        blendG += stateOmniScrollColor.G * stateOmniScrollLevel;
                                        blendB += stateOmniScrollColor.B * stateOmniScrollLevel;
                                    }
                                    if (stateOmniMotionLevel > 0.02)
                                    {
                                        // Movement: Jade (#00C88C) at up to 100% brightness
                                        blendR += 0.0 * stateOmniMotionLevel;
                                        blendG += 200.0 * stateOmniMotionLevel;
                                        blendB += 140.0 * stateOmniMotionLevel;
                                    }

                                    double maxChannel = Math.Max(blendR, Math.Max(blendG, blendB));
                                    if (maxChannel > 255.0)
                                    {
                                        double scale = 255.0 / maxChannel;
                                        blendR *= scale;
                                        blendG *= scale;
                                        blendB *= scale;
                                    }

                                    curColor = Color.FromArgb(
                                        Math.Clamp((int)Math.Round(blendR), 0, 255),
                                        Math.Clamp((int)Math.Round(blendG), 0, 255),
                                        Math.Clamp((int)Math.Round(blendB), 0, 255)
                                    );
                                }
                            }
                            break;

                        // === 4. Special Effects ===
                        case AuraMode.Lightning:
                            {
                                stateLevel *= 0.72;
                                if (rand.Next(0, 100) < (speedVal * 2))
                                {
                                    stateLevel = 1.0;
                                }
                                Color stormSky = Color.FromArgb(16, 22, 55);
                                curColor = stateLevel > 0.75 ? Color.White : BlendColors(stormSky, c1, stateLevel);
                            }
                            break;

                        case AuraMode.Fire:
                        case AuraMode.RealisticFire:
                            {
                                double r = rand.Next(0, 100) / 100.0;
                                stateLevel = stateLevel * 0.65 + r * 0.35;
                                double fireHue = 10.0 + stateLevel * 25.0;
                                curColor = HsvToRgb(fireHue, 1.0, 0.35 + stateLevel * 0.65);
                            }
                            break;

                        case AuraMode.Fireball:
                        case AuraMode.MeteorShower:
                            {
                                stateLevel *= 0.82;
                                if (rand.Next(0, 100) < (speedVal * 5))
                                {
                                    stateLevel = 1.0;
                                }
                                Color emberBase = Color.FromArgb(45, 12, 0);
                                curColor = stateLevel > 0.85
                                    ? Color.FromArgb(255, 240, 200)
                                    : BlendColors(emberBase, Color.FromArgb(255, 110, 0), stateLevel);
                            }
                            break;

                        case AuraMode.Snowing:
                            {
                                double f = 0.5 + 0.5 * Math.Sin(sec * speedVal * 1.5);
                                curColor = DimColor(Color.FromArgb(220, 240, 255), 0.3 + f * 0.7);
                            }
                            break;

                        case AuraMode.AuroraBorealis:
                            {
                                double h = 130.0 + 130.0 * Math.Sin(sec * 0.6 * speedVal);
                                curColor = HsvToRgb(h, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.OceanWave:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 0.8)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(0, 50, 180), Color.FromArgb(0, 230, 210), f);
                            }
                            break;

                        case AuraMode.Nebula:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 0.6)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(80, 0, 180), Color.FromArgb(255, 20, 147), f);
                            }
                            break;

                        case AuraMode.Heartbeat:
                            {
                                double period = 1.0 / Math.Max(0.5, speedVal * 0.25);
                                double phase = (sec % period) / period;
                                double g1 = Math.Exp(-1.0 * Math.Pow((phase - 0.2) * 16.0, 2.0));
                                double g2 = Math.Exp(-1.0 * Math.Pow((phase - 0.45) * 20.0, 2.0)) * 0.7;
                                double f = Math.Min(1.0, g1 + g2);
                                curColor = DimColor(Color.FromArgb(255, 0, 40), 0.05 + f * 0.95);
                            }
                            break;

                        case AuraMode.Random:
                            {
                                if (frameCount % Math.Max(1, 15 / speedVal) == 0)
                                {
                                    stateHue = rand.Next(0, 360);
                                }
                                curColor = HsvToRgb(stateHue, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.StarryNight:
                            {
                                stateLevel *= 0.78;
                                if (rand.Next(0, 100) < (speedVal * 5))
                                {
                                    stateLevel = rand.Next(50, 100) / 100.0;
                                }
                                Color deepSky = Color.FromArgb(20, 35, 90);
                                curColor = BlendColors(deepSky, c1, stateLevel);
                            }
                            break;

                        // === 5. Audio-Reactive Modes ===
                        case AuraMode.AUDIOPULSE:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Live Audio Pulse: dynamic sound volume and kicks modulating intensity directly to beats
                                    double pulseVal = Math.Clamp(Math.Pow(_audioLevel, 1.4), 0.0, 1.0);
                                    curColor = (pulseVal > 0.02) ? DimColor(c1, pulseVal) : Color.Black;
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.AUDIO:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Spectral Equalizer: Pitch/Centroid controls Hue, Sound intensity controls Brightness
                                    double audioBri = Math.Clamp(Math.Pow(_audioLevel, 1.3), 0.0, 1.0);
                                    if (audioBri > 0.02)
                                    {
                                        Color spectralColor = HsvToRgb(_audioHue, 1.0, 1.0);
                                        curColor = DimColor(spectralColor, audioBri);
                                    }
                                    else
                                    {
                                        curColor = Color.Black;
                                    }
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.MusicMode:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Music Mode: background melody in c2, surges into c1 on bass drops & beats
                                    double beatPower = Math.Max(_audioBass, _audioBeatIntensity);
                                    double surge = Math.Clamp(Math.Pow(beatPower, 1.3), 0.0, 1.0);
                                    Color blended = BlendColors(c2, c1, surge);
                                    double bri = Math.Clamp(Math.Pow(_audioLevel, 1.2), 0.0, 1.0);
                                    curColor = (bri > 0.02) ? DimColor(blended, bri) : Color.Black;
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.FrequencyVisualizer:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Frequency visualizer: Bass = Red/Gold, Mids = Green, Treble = Cyan/Violet
                                    double bri = Math.Clamp(Math.Pow(_audioLevel, 1.3), 0.0, 1.0);
                                    if (bri > 0.02)
                                    {
                                        Color freqColor = HsvToRgb(_audioHue, 0.95, 1.0);
                                        curColor = DimColor(freqColor, bri);
                                    }
                                    else
                                    {
                                        curColor = Color.Black;
                                    }
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.AudioSparkle:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Base pulse in c1, high frequency/snare transients explode in bright white/cyan sparks
                                    double bri = Math.Clamp(Math.Pow(_audioLevel, 1.3), 0.0, 1.0);
                                    if (bri > 0.02)
                                    {
                                        Color baseCol = DimColor(c1, bri);
                                        if (_audioTreble > 0.30 || rand.NextDouble() < _audioTreble * 0.45)
                                        {
                                            double sparkBri = Math.Min(1.0, _audioTreble * 1.5);
                                            curColor = BlendColors(baseCol, Color.White, sparkBri);
                                        }
                                        else
                                        {
                                            curColor = baseCol;
                                        }
                                    }
                                    else
                                    {
                                        curColor = Color.Black;
                                    }
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        case AuraMode.AudioRipple:
                            {
                                long nowTicks = Stopwatch.GetTimestamp();
                                double timeSinceAudio = (double)(nowTicks - _lastAudioTimestamp) / Stopwatch.Frequency;
                                bool isAudioPlaying = (_lastAudioTimestamp > 0) && (timeSinceAudio < 0.28) && (_audioLevel > 0.02);
                                if (isAudioPlaying)
                                {
                                    // Beat hits launch expanding ripples across color transition
                                    if (_audioBeatIntensity > 0.55 && (sec - stateLastRipple) > 0.18)
                                    {
                                        stateLastRipple = sec;
                                        stateRipplePhase = 0.0;
                                    }
                                    stateRipplePhase += frameMs / 250.0;
                                    if (stateRipplePhase <= 1.0)
                                    {
                                        double wave = Math.Sin(stateRipplePhase * Math.PI);
                                        double rippleBri = Math.Clamp(Math.Pow(wave, 1.4) * _audioLevel * 1.3, 0.0, 1.0);
                                        curColor = BlendColors(c1, c2, stateRipplePhase);
                                        curColor = (rippleBri > 0.02) ? DimColor(curColor, rippleBri) : Color.Black;
                                    }
                                    else
                                    {
                                        double bri = Math.Clamp(Math.Pow(_audioLevel, 1.4), 0.0, 1.0);
                                        curColor = (bri > 0.02) ? DimColor(c1, bri) : Color.Black;
                                    }
                                }
                                else
                                {
                                    // Completely OFF / Black when no audio plays
                                    curColor = Color.Black;
                                }
                            }
                            break;

                        // === 6. Smart & System-Based ===
                        case AuraMode.BATTERY:
                            {
                                if (sec > stateTelemetryTime)
                                {
                                    stateTelemetryTime = sec + 3.0;
                                    stateBattery = (int)HardwareControl.GetBatteryChargePercentage();
                                }
                                if (stateBattery <= 20) curColor = Color.Red;
                                else if (stateBattery <= 50) curColor = Color.FromArgb(255, 200, 0);
                                else curColor = Color.FromArgb(0, 255, 70);
                            }
                            break;

                        case AuraMode.SystemMonitor:
                        case AuraMode.CPURAMVisualizer:
                            {
                                if (sec > stateTelemetryTime)
                                {
                                    stateTelemetryTime = sec + 1.5;
                                    stateCpuTemp = (int)HardwareControl.GetCPUTemp();
                                }
                                double hue = Math.Max(0.0, 120.0 - (stateCpuTemp * 1.2));
                                curColor = HsvToRgb(hue, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.WPMHeatMap:
                            {
                                for (int vk = 0x20; vk <= 0x5A; vk++)
                                {
                                    if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                                    {
                                        stateKeystrokes++;
                                        break;
                                    }
                                }
                                var now = DateTime.UtcNow;
                                double elapsedSec = (now - stateLastWpm).TotalSeconds;
                                if (elapsedSec >= 1.0)
                                {
                                    double cpm = stateKeystrokes * 60.0 / elapsedSec;
                                    stateWpm = (int)(cpm / 5.0);
                                    stateKeystrokes = 0;
                                    stateLastWpm = now;
                                }
                                if (stateWpm <= 0)
                                {
                                    // Completely OFF / Black when no typing reaction is there
                                    curColor = Color.Black;
                                }
                                else
                                {
                                    double wpmHue = Math.Max(0.0, 180.0 - (stateWpm * 2.5));
                                    double wpmBri = Math.Clamp(stateWpm / 20.0, 0.35, 1.0);
                                    curColor = DimColor(HsvToRgb(wpmHue, 1.0, 1.0), wpmBri);
                                }
                            }
                            break;

                        case AuraMode.PomodoroTimer:
                            {
                                double elapsedMins = (DateTime.UtcNow - statePomodoroStart).TotalMinutes;
                                if (elapsedMins < 25.0)
                                {
                                    double h = 120.0 - (elapsedMins / 25.0) * 75.0;
                                    curColor = HsvToRgb(h, 1.0, 1.0);
                                }
                                else
                                {
                                    curColor = Color.FromArgb(0, 100, 255);
                                }
                            }
                            break;

                        // === 7. Customization Modes ===
                        case AuraMode.CustomLighting:
                        case AuraMode.PerKeyRGB:
                        case AuraMode.ZoneBasedRGB:
                        case AuraMode.IndividualColor:
                        case AuraMode.StaticMultiColor:
                            curColor = c1;
                            break;

                        case AuraMode.GRADIENT:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 1.2)) / 2.0;
                                curColor = BlendColors(c1, c2, f);
                            }
                            break;

                        case AuraMode.ColorSweep:
                        case AuraMode.ColorScan:
                            {
                                double h = (sec * (speedVal * 50.0)) % 360.0;
                                curColor = HsvToRgb(h, 1.0, 1.0);
                            }
                            break;

                        case AuraMode.ChromaticBreath:
                            {
                                double f = (1.0 - Math.Cos(2.0 * Math.PI * (sec / (3.0 / speedVal)))) / 2.0;
                                double h = (sec * 30.0) % 360.0;
                                curColor = DimColor(HsvToRgb(h, 1.0, 1.0), f);
                            }
                            break;

                        case AuraMode.PartyMode:
                            curColor = HsvToRgb(rand.Next(0, 360), 1.0, 1.0);
                            break;

                        case AuraMode.AuraCreator:
                            {
                                Color[] creatorKeyframes = new[] { Color.FromArgb(255, 0, 128), Color.FromArgb(0, 220, 255), Color.FromArgb(255, 200, 0), Color.FromArgb(160, 0, 255) };
                                curColor = SamplePalette(creatorKeyframes, sec * (speedVal * 0.15));
                            }
                            break;

                        // === Curated Aesthetic Themes ===
                        case AuraMode.ThemeCyberpunk:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 1.5)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(255, 0, 128), Color.FromArgb(0, 240, 255), f);
                            }
                            break;

                        case AuraMode.ThemeSynthwave:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 1.2)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(255, 20, 147), Color.FromArgb(138, 43, 226), f);
                            }
                            break;

                        case AuraMode.ThemeMatrix:
                            {
                                double f = Math.Pow(Math.Abs(Math.Sin(sec * speedVal * 2.0)), 2.0);
                                curColor = DimColor(Color.FromArgb(0, 255, 60), 0.2 + f * 0.8);
                            }
                            break;

                        case AuraMode.ThemeSunset:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 0.8)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(255, 60, 0), Color.FromArgb(140, 0, 180), f);
                            }
                            break;

                        case AuraMode.ThemeNeon:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 1.4)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(255, 0, 100), Color.FromArgb(0, 255, 220), f);
                            }
                            break;

                        case AuraMode.ThemeInferno:
                            {
                                double f = Math.Abs(Math.Sin(sec * speedVal * 1.8));
                                curColor = BlendColors(Color.FromArgb(255, 40, 0), Color.FromArgb(255, 180, 0), f);
                            }
                            break;

                        case AuraMode.ThemePastel:
                            {
                                double f = (1.0 + Math.Sin(sec * speedVal * 0.7)) / 2.0;
                                curColor = BlendColors(Color.FromArgb(255, 180, 210), Color.FromArgb(180, 220, 255), f);
                            }
                            break;

                        case AuraMode.ThemePolice:
                            {
                                bool on = (((int)(sec * speedVal * 4)) % 2) == 0;
                                curColor = on ? Color.FromArgb(255, 0, 0) : Color.FromArgb(0, 80, 255);
                            }
                            break;

                        default:
                            curColor = c1;
                            break;
                    }

                    // Scale frame color by brightness controller percentage
                    if (_brightness <= 0)
                    {
                        curColor = Color.Black;
                    }
                    else if (_brightness < 100)
                    {
                        double scale = Math.Pow(_brightness / 100.0, 1.15);
                        curColor = DimColor(curColor, scale);
                    }

                    // Keep Phone / Browser ambient stream synced even on sub-threshold frames
                    if (PhoneSyncServer.IsRunning)
                    {
                        PhoneSyncServer.UpdateColor(curColor);
                    }

                    // Directly stream computed frame color to hardware (skip sub-delta updates in Ambient mode)
                    if (shouldWriteHardware)
                    {
                        Aura.ApplyDirect(curColor);
                    }
                    Thread.Sleep(frameMs);
                }
                catch (Exception ex)
                {
                    Logger.WriteLine($"[TufLightingEngine] Error in loop: {ex.Message}");
                    Thread.Sleep(50);
                }
            }
        }

        private static Color SamplePalette(Color[] pal, double phase)
        {
            double p = phase % 1.0;
            if (p < 0) p += 1.0;
            int count = pal.Length;
            int idx1 = (int)Math.Floor(p * count) % count;
            int idx2 = (idx1 + 1) % count;
            float f = (float)((p * count) - Math.Floor(p * count));
            return ColorUtils.GetWeightedAverage(pal[idx1], pal[idx2], f);
        }

        private static Color DimColor(Color c, double brightness)
        {
            double b = Math.Clamp(brightness, 0.0, 1.0);
            return Color.FromArgb((int)(c.R * b), (int)(c.G * b), (int)(c.B * b));
        }

        private static Color BlendColors(Color c1, Color c2, double factor)
        {
            double f = Math.Clamp(factor, 0.0, 1.0);
            return Color.FromArgb(
                (int)(c1.R + (c2.R - c1.R) * f),
                (int)(c1.G + (c2.G - c1.G) * f),
                (int)(c1.B + (c2.B - c1.B) * f)
            );
        }

        private static Color HsvToRgb(double h, double s, double v)
        {
            h = h % 360.0;
            if (h < 0) h += 360.0;
            int i = (int)Math.Floor(h / 60.0) % 6;
            double f = h / 60.0 - Math.Floor(h / 60.0);
            int p = (int)Math.Round(v * (1.0 - s) * 255.0);
            int q = (int)Math.Round(v * (1.0 - f * s) * 255.0);
            int t = (int)Math.Round(v * (1.0 - (1.0 - f) * s) * 255.0);
            int c = (int)Math.Round(v * 255.0);

            return i switch
            {
                0 => Color.FromArgb(c, t, p),
                1 => Color.FromArgb(q, c, p),
                2 => Color.FromArgb(p, c, t),
                3 => Color.FromArgb(p, q, c),
                4 => Color.FromArgb(t, p, c),
                _ => Color.FromArgb(c, p, q)
            };
        }

        private static (double h, double s, double v) RgbToHsv(Color color)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            double h = 0.0;
            if (delta > 0.0001)
            {
                if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
                else if (max == g) h = 60.0 * ((b - r) / delta + 2.0);
                else h = 60.0 * ((r - g) / delta + 4.0);
            }
            if (h < 0.0) h += 360.0;

            double s = max < 0.0001 ? 0.0 : delta / max;
            double v = max;
            return (h, s, v);
        }

        private static Color BlendColorsSmooth(Color c1, Color c2, double factor)
        {
            double f = Math.Clamp(factor, 0.0, 1.0);
            double smoothF = (1.0 - Math.Cos(f * Math.PI)) / 2.0;

            var (h1, s1, v1) = RgbToHsv(c1);
            var (h2, s2, v2) = RgbToHsv(c2);

            if (s1 < 0.08 || s2 < 0.08 || v1 < 0.08 || v2 < 0.08)
            {
                return Color.FromArgb(
                    (int)Math.Round(c1.R + (c2.R - c1.R) * smoothF),
                    (int)Math.Round(c1.G + (c2.G - c1.G) * smoothF),
                    (int)Math.Round(c1.B + (c2.B - c1.B) * smoothF)
                );
            }

            double diff = h2 - h1;
            if (diff > 180.0) diff -= 360.0;
            else if (diff < -180.0) diff += 360.0;
            double h = (h1 + diff * smoothF) % 360.0;
            if (h < 0.0) h += 360.0;

            double s = s1 + (s2 - s1) * smoothF;
            double v = v1 + (v2 - v1) * smoothF;

            return HsvToRgb(h, s, v);
        }
    }
}
