using GHelper.USB;

namespace GHelper.TUF
{
    public enum EffectCategory
    {
        AsusNative,
        Basic,
        Moving,
        Reactive,
        Special,
        Audio,
        Smart,
        Custom,
        Themes
    }

    public record EffectDefinition(
        AuraMode Mode,
        string DisplayName,
        EffectCategory Category,
        string Description,
        bool IsHardwareNative = false
    );

    public record RainbowPalette(int Id, string Name, string Description, Color[] Colors);

    public static class LightingCatalog
    {
        // 7-Color EvoFox Custom Flowing Water Palette Defaults:
        // Yellow, Blue, Pink, Magenta, Red, Cyan, Purple
        public static readonly Color[] DefaultCustomRainbowColors = new Color[]
        {
            Color.FromArgb(255, 255, 0),   // 1. Yellow (#FFFF00)
            Color.FromArgb(0, 128, 255),   // 2. Blue (#0080FF)
            Color.FromArgb(255, 0, 127),   // 3. Pink (#FF007F)
            Color.FromArgb(255, 0, 255),   // 4. Magenta (#FF00FF)
            Color.FromArgb(255, 0, 0),     // 5. Red (#FF0000)
            Color.FromArgb(0, 255, 255),   // 6. Cyan (#00FFFF)
            Color.FromArgb(128, 0, 255)    // 7. Purple (#8000FF)
        };

        public static List<Color> GetCustomRainbowColors()
        {
            string? raw = AppConfig.GetString("tuf_rainbow_custom_stops");
            if (string.IsNullOrWhiteSpace(raw))
                return new List<Color>(DefaultCustomRainbowColors);

            try
            {
                var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var list = new List<Color>();
                foreach (var p in parts)
                {
                    string clean = p.TrimStart('#');
                    if (int.TryParse(clean, System.Globalization.NumberStyles.HexNumber, null, out int rgb))
                    {
                        list.Add(Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF));
                    }
                }
                return list.Count == 7 ? list : new List<Color>(DefaultCustomRainbowColors);
            }
            catch
            {
                return new List<Color>(DefaultCustomRainbowColors);
            }
        }

        public static bool[] GetCustomRainbowEnabled()
        {
            string? raw = AppConfig.GetString("tuf_rainbow_custom_enabled");
            if (string.IsNullOrWhiteSpace(raw))
                return new bool[] { true, true, true, true, true, true, true };

            try
            {
                var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length == 7)
                {
                    return parts.Select(p => p == "1" || p.Equals("true", StringComparison.OrdinalIgnoreCase)).ToArray();
                }
            }
            catch { }
            return new bool[] { true, true, true, true, true, true, true };
        }

        public static void SetCustomRainbowColors(IList<Color> colors, bool[] enabled)
        {
            string colStr = string.Join(",", colors.Take(7).Select(c => (c.ToArgb() & 0xFFFFFF).ToString("X6")));
            string enStr = string.Join(",", enabled.Take(7).Select(b => b ? "1" : "0"));
            AppConfig.Set("tuf_rainbow_custom_stops", colStr);
            AppConfig.Set("tuf_rainbow_custom_enabled", enStr);
        }

        public static readonly List<RainbowPalette> RainbowPalettes = new()
        {
            new(1, "Red-Black", "Bright red fading into black", new[] { Color.Red, Color.FromArgb(10, 0, 0), Color.FromArgb(255, 30, 0), Color.Black }),
            new(2, "Blue-Purple-Red", "Blue blending through purple into red", new[] { Color.FromArgb(0, 50, 255), Color.FromArgb(140, 0, 220), Color.FromArgb(255, 0, 80), Color.FromArgb(0, 100, 255) }),
            new(3, "Blue-Red-Black repeat", "Repeated dark, blue and red bands", new[] { Color.FromArgb(0, 40, 255), Color.Black, Color.FromArgb(255, 0, 40), Color.Black }),
            new(4, "Orange-Pink-Red", "Warm orange blending into pink and red", new[] { Color.FromArgb(255, 100, 0), Color.FromArgb(255, 20, 120), Color.FromArgb(255, 0, 40), Color.FromArgb(255, 140, 0) }),
            new(5, "Lime-Cyan", "Lime-green ends with a cyan centre", new[] { Color.FromArgb(80, 255, 0), Color.FromArgb(0, 255, 200), Color.FromArgb(0, 200, 255), Color.FromArgb(140, 255, 0) }),
            new(6, "Yellow-Pink repeat", "Alternating yellow, orange and pink", new[] { Color.FromArgb(255, 220, 0), Color.FromArgb(255, 80, 0), Color.FromArgb(255, 20, 147), Color.FromArgb(255, 180, 0) }),
            new(7, "Magenta-Purple", "Pink/magenta ends with a deep-purple centre", new[] { Color.FromArgb(255, 0, 200), Color.FromArgb(160, 0, 255), Color.FromArgb(75, 0, 130), Color.FromArgb(255, 20, 180) }),
            new(8, "Full Spectrum", "Purple -> blue -> cyan -> green -> yellow -> orange -> red", new[] { Color.FromArgb(160, 0, 255), Color.FromArgb(0, 70, 255), Color.FromArgb(0, 230, 255), Color.FromArgb(0, 255, 50), Color.FromArgb(255, 220, 0), Color.FromArgb(255, 100, 0), Color.FromArgb(255, 0, 0) })
        };

        public static readonly List<EffectDefinition> Effects = new()
        {
            // === ASUS Native Aura Modes (15 Modes) ===
            new(AuraMode.AuraStatic, "Static", EffectCategory.AsusNative, "Solid steady single color (Hardware autonomous or SW)", true),
            new(AuraMode.AuraBreathe, "Breathing", EffectCategory.AsusNative, "Smooth rhythmic fading in and out", true),
            new(AuraMode.AuraColorCycle, "Color Cycle", EffectCategory.AsusNative, "Continuous full spectrum rotation", true),
            new(AuraMode.AuraStrobe, "Strobing / Flashing", EffectCategory.AsusNative, "Rapid pulsing flash / disco strobe effect", true),
            new(AuraMode.AuraRainbow, "Rainbow", EffectCategory.AsusNative, "Rolling multi-color flow (8 selectable color-pattern palettes)", true),
            new(AuraMode.Comet, "Comet", EffectCategory.AsusNative, "Blazing celestial comet trailing light across the board"),
            new(AuraMode.Wave, "Wave", EffectCategory.AsusNative, "Sinusoidal color flux rolling across the keyboard"),
            new(AuraMode.Marquee, "Marquee", EffectCategory.AsusNative, "Alternating carnival ticker-light effect"),
            new(AuraMode.GRADIENT, "Gradient", EffectCategory.AsusNative, "Rich smooth harmonic gradient between two user colors"),
            new(AuraMode.GlowingYoYo, "Glowing Yo-Yo", EffectCategory.AsusNative, "Elastic oscillatory harmonic bounce with non-linear spring physics"),
            new(AuraMode.StarryNight, "Starry Night", EffectCategory.AsusNative, "Deep night sky with randomized celestial stars and twinkling shimmers"),
            new(AuraMode.SpectrumCycling, "Spectrum Cycle", EffectCategory.AsusNative, "Full chromatic rotation with continuous gentle hue shifts", true),
            new(AuraMode.AUDIO, "Music", EffectCategory.AsusNative, "Real-time audio rhythm and intensity equalizer"),
            new(AuraMode.AMBIENT, "Adaptive Color", EffectCategory.AsusNative, "Aura Smart Screen Sync matching active display pixels"),
            new(AuraMode.AuraCreator, "Custom / Aura Creator effect", EffectCategory.AsusNative, "Multi-node keyframe chromatic progression from Aura Creator"),

            // === 1. Basic RGB Modes ===
            new(AuraMode.Pulse, "Pulse", EffectCategory.Basic, "Sharp dynamic heartbeat-style brightness pulse"),
            new(AuraMode.SpectrumCycling, "Spectrum Cycling", EffectCategory.Basic, "Continuous gentle chromatic rotation"),
            new(AuraMode.RainbowWave, "Rainbow Wave", EffectCategory.Basic, "Harmonic multi-hue progressive wave"),
            new(AuraMode.Smooth, "Smooth", EffectCategory.Basic, "Ultra-gradual dual-color crossfade transition"),
            new(AuraMode.Off, "Off", EffectCategory.Basic, "Turn off keyboard RGB backlight"),

            // === 2. Moving RGB Effects ===
            new(AuraMode.Wave, "Wave", EffectCategory.Moving, "Sinusoidal color flux across the keyboard"),
            new(AuraMode.SmoothWave, "Smooth Wave", EffectCategory.Moving, "Fluid continuous sinusoidal luminosity wave"),
            new(AuraMode.SpiralRainbow, "Spiral Rainbow", EffectCategory.Moving, "Fast rotating chromatic spiral shimmer"),
            new(AuraMode.Flow, "Flow", EffectCategory.Moving, "Cascading tidal color stream"),
            new(AuraMode.Swipe, "Swipe", EffectCategory.Moving, "Directional sweep filling and emptying brightness"),
            new(AuraMode.Scan, "Scan", EffectCategory.Moving, "Discrete progressive zone radar scan"),
            new(AuraMode.ScannerCylon, "Scanner / Cylon", EffectCategory.Moving, "Battlestar Galactica style back-and-forth beam"),
            new(AuraMode.Marquee, "Marquee", EffectCategory.Moving, "Alternating carnival ticker-light effect"),
            new(AuraMode.Snake, "Snake", EffectCategory.Moving, "Kinetic trailing pulse bouncing edge to edge"),
            new(AuraMode.Ribbon, "Ribbon", EffectCategory.Moving, "Silk ribbon smooth harmonic color flow"),
            new(AuraMode.Crosshair, "Crosshair", EffectCategory.Moving, "Focus reticle targeting pulse"),

            // === 3. Keyboard-Reactive Effects ===
            new(AuraMode.Reactive, "Reactive", EffectCategory.Reactive, "Instant color burst on any physical keystroke"),
            new(AuraMode.ReactiveFade, "Reactive Fade", EffectCategory.Reactive, "Immediate high brightness flash with graceful exponential decay"),
            new(AuraMode.ReactivePunch, "Reactive Punch", EffectCategory.Reactive, "High-velocity chromatic strike reacting to keystrokes"),
            new(AuraMode.ReactiveTornado, "Reactive Tornado", EffectCategory.Reactive, "Swirling fiery vortex triggered on typing"),
            new(AuraMode.WaterRipple, "Water Ripple", EffectCategory.Reactive, "Multi-wave concentric water ripple simulation"),
            new(AuraMode.TypingRainbowRipple, "Typing Rainbow Ripple", EffectCategory.Reactive, "Each keystroke detonates a brand new random rainbow hue"),
            new(AuraMode.Raindrop, "Raindrop / Rain", EffectCategory.Reactive, "Natural rain showers with randomized droplet splashes"),
            new(AuraMode.MouseReactiveAura, "Mouse-Reactive Aura", EffectCategory.Reactive, "Reactive aura lighting responding to mouse clicks"),
            new(AuraMode.OmniReactive, "Omni Reactive", EffectCategory.Reactive, "Chromatic per-key color mapping with simultaneous mouse click & scroll reactivity"),

            // === 4. Special RGB Effects ===
            new(AuraMode.Starlight, "Starlight", EffectCategory.Special, "Cascading multi-color starlight twinkles"),
            new(AuraMode.Sparkle, "Sparkle", EffectCategory.Special, "High-frequency diamond sparkle glimmers"),
            new(AuraMode.Lightning, "Lightning", EffectCategory.Special, "Sudden intense storm flash with fractal multi-bursts"),
            new(AuraMode.Fire, "Fire", EffectCategory.Special, "Warm fireplace embers with fluctuating thermals"),
            new(AuraMode.RealisticFire, "Realistic Fire", EffectCategory.Special, "Realistic blazing flame with turbulent physics"),
            new(AuraMode.Fireball, "Fireball", EffectCategory.Special, "High-velocity fiery comets traversing the board"),
            new(AuraMode.MeteorShower, "Meteor Shower", EffectCategory.Special, "Blazing meteorites trailing across the horizon"),
            new(AuraMode.Snowing, "Snowing", EffectCategory.Special, "Gentle crystalline snowfall drifting slowly down"),
            new(AuraMode.AuroraBorealis, "Aurora Borealis", EffectCategory.Special, "Shifting Arctic Northern Lights across emerald and violet"),
            new(AuraMode.OceanWave, "Ocean Wave", EffectCategory.Special, "Rolling deep-sea swells and turquoise tide breaks"),
            new(AuraMode.Nebula, "Nebula", EffectCategory.Special, "Cosmic gas cloud shifting between violet, cyan, and magenta"),
            new(AuraMode.Heartbeat, "Heartbeat", EffectCategory.Special, "Anatomical double-pulse cardiac rhythm"),
            new(AuraMode.Random, "Random", EffectCategory.Special, "Chaotic kaleidoscopic color jumping"),

            // === 5. Audio-Reactive Modes ===
            new(AuraMode.MusicMode, "Music Mode", EffectCategory.Audio, "Pulsates and shines to the rhythm of playing audio"),
            new(AuraMode.AUDIO, "Audio Visualizer", EffectCategory.Audio, "Real-time audio intensity equalizer"),
            new(AuraMode.FrequencyVisualizer, "Frequency Visualizer", EffectCategory.Audio, "Bass-to-treble spectral frequency color shifts"),
            new(AuraMode.AudioSparkle, "Audio Sparkle", EffectCategory.Audio, "Acoustic peaks burst into shimmering glimmers"),
            new(AuraMode.AudioRipple, "Audio Ripple", EffectCategory.Audio, "Music beats trigger expanding acoustic shockwaves"),
            new(AuraMode.AUDIOPULSE, "Sound Control", EffectCategory.Audio, "Full audio dynamic range modulating backlight intensity"),

            // === 6. Smart & System-Based Modes ===
            new(AuraMode.ScreenAmbiance, "Screen Ambiance", EffectCategory.Smart, "Smooth color ambient glow matching active movies/games"),
            new(AuraMode.TemperatureMode, "Temperature Mode", EffectCategory.Smart, "Direct CPU/GPU thermal zone temperature visualizer"),
            new(AuraMode.SystemMonitor, "System Monitor", EffectCategory.Smart, "Integrated CPU load and system health monitor"),
            new(AuraMode.CPUTemperature, "CPU Temperature", EffectCategory.Smart, "Real-time CPU thermal package telemetry"),
            new(AuraMode.CPURAMVisualizer, "CPU / RAM Usage Visualizer", EffectCategory.Smart, "Combined CPU computing load and RAM saturation scale"),
            new(AuraMode.BATTERY, "Battery Visualizer", EffectCategory.Smart, "Battery status indicator (Green=Full, Red=Low, White pulse=Charging)"),
            new(AuraMode.WPMHeatMap, "WPM Heat Map", EffectCategory.Smart, "Typing speed speedometer glowing brighter as WPM rises"),
            new(AuraMode.PomodoroTimer, "Pomodoro Timer", EffectCategory.Smart, "Productivity timer: 25-min emerald focus -> warm rest glow"),

            // === 7. Customization Modes ===
            new(AuraMode.CustomLighting, "Custom Lighting", EffectCategory.Custom, "Custom user-defined multi-color palette"),
            new(AuraMode.PerKeyRGB, "Per-Key RGB", EffectCategory.Custom, "Per-key emulation via high-speed chromatic gradient modulation"),
            new(AuraMode.ZoneBasedRGB, "Zone-Based RGB", EffectCategory.Custom, "Multi-zone color matrix interpolation"),
            new(AuraMode.IndividualColor, "Individual Color Assignment", EffectCategory.Custom, "Direct custom color mapping"),
            new(AuraMode.StaticMultiColor, "Static Multi-Color", EffectCategory.Custom, "Multi-color blend across keyboard lighting"),
            new(AuraMode.GRADIENT, "Gradient", EffectCategory.Custom, "Rich smooth gradient between two user colors"),
            new(AuraMode.ColorSweep, "Color Sweep", EffectCategory.Custom, "Panoramic color sweep across entire hue spectrum"),
            new(AuraMode.ColorScan, "Color Scan", EffectCategory.Custom, "High-contrast scanning beam through selected palette"),
            new(AuraMode.ChromaticBreath, "Chromatic Breath", EffectCategory.Custom, "Multi-color breathing shifting hue on every inhale"),
            new(AuraMode.PartyMode, "Party Mode", EffectCategory.Custom, "Ultra-energetic dance club disco strobe pattern"),

            // === Curated Aesthetic Themes ===
            new(AuraMode.ThemeCyberpunk, "Theme: Cyberpunk 2077", EffectCategory.Themes, "Neon Pink to Toxic Cyan to Deep Violet wave"),
            new(AuraMode.ThemeSynthwave, "Theme: Synthwave 80s", EffectCategory.Themes, "Retro Outrun: Hot Pink, Electric Indigo, Neon Cyan"),
            new(AuraMode.ThemeMatrix, "Theme: Matrix Terminal", EffectCategory.Themes, "Phosphor digital rain pulse cascade"),
            new(AuraMode.ThemeSunset, "Theme: Sunset Horizon", EffectCategory.Themes, "Warm gradient transition: Blood Orange and Dusk Violet"),
            new(AuraMode.ThemeNeon, "Theme: Neon Tokyo", EffectCategory.Themes, "Electric Magenta, Violet, Laser Yellow, and Cyan"),
            new(AuraMode.ThemeInferno, "Theme: Inferno Fire", EffectCategory.Themes, "Blazing flame embers between Scarlet Red and Gold"),
            new(AuraMode.ThemePastel, "Theme: Pastel Dream", EffectCategory.Themes, "Gentle aesthetic harmony: Baby Pink and Soft Mint"),
            new(AuraMode.ThemePolice, "Theme: Police Strobe", EffectCategory.Themes, "Emergency dual-strobe alternating red and cobalt blue")
        };

        public static Dictionary<AuraMode, string> GetAllModes()
        {
            var dict = new Dictionary<AuraMode, string>();
            foreach (var effect in Effects)
            {
                dict[effect.Mode] = effect.DisplayName;
            }
            return dict;
        }

        public static bool IsHardwareMode(AuraMode mode)
        {
            return mode is AuraMode.AuraStatic or AuraMode.AuraBreathe or AuraMode.AuraColorCycle or AuraMode.AuraStrobe;
        }

        public static bool IsRainbowMode(AuraMode mode)
        {
            return mode is AuraMode.AuraRainbow or AuraMode.RainbowWave or AuraMode.SpiralRainbow;
        }

        public static bool IsAudioMode(AuraMode mode)
        {
            return mode is AuraMode.AUDIO or AuraMode.AUDIOPULSE or AuraMode.MusicMode 
                       or AuraMode.FrequencyVisualizer or AuraMode.AudioSparkle or AuraMode.AudioRipple;
        }

        public static bool IsAmbientMode(AuraMode mode)
        {
            return mode is AuraMode.AMBIENT or AuraMode.ScreenAmbiance;
        }
    }
}
