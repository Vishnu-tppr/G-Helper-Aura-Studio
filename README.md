# G-Helper Aura Studio

> [!IMPORTANT]
> **Fork Notice:** This repository is a custom fork of **[seerge/g-helper](https://github.com/seerge/g-helper)** — the lightweight Armoury Crate alternative for ASUS laptops.  
> All original laptop controls (performance modes, fan curves, GPU MUX/Eco, battery charge limit, display refresh/overdrive) remain intact, while adding a **Software TUF RGB Lighting Engine (70+ modes)**, **7-Color Rainbow Palette Studio**, **Real-Time Screen Ambient Sync & LAN Phone/Tablet Browser Sync**, **WASAPI Audio-Reactive Visualizer**, **Homescreen Speed Slider**, and **Fn + F4 Aura Mode Cycling**.

---

## Key Additions in This Fork

| Feature | Description |
| :--- | :--- |
| **Software TUF RGB Engine (70+ Modes)** | Unlocks 70+ Native, Moving, Reactive, Special, Audio, Smart, and Curated Theme lighting modes via smooth software streaming |
| **7-Color Rainbow Palette Studio** | 8 built-in palettes + customizable 7-stop flowing gradient with per-color toggles, speed, direction (`Forward`/`Reverse`), and mirror symmetry |
| **Real-Time Screen Ambient Sync** | Extracts dominant **Vibrant (Material-You 18-hue)** or **Average** screen colors up to 60 FPS with white-scene preservation, black-bar cropping, and safe **volatile EC RAM (`0xB3`)** streaming |
| **Phone / Browser Ambient Sync** | Built-in local HTTP + SSE server streaming your PC's live ambient color over Wi-Fi or USB tethering to turn any phone/tablet browser into a synchronized backlight |
| **WASAPI Audio Visualizer** | Captures Windows playback audio (32-bit float & Realtek 24-bit PCM) for Music, Frequency, Sparkle, Ripple & Sound Control modes *(black when silent)* |
| **Black-When-Idle Reactive & Fluid Water Ripple** | Key/mouse reactive modes & WPM Heat Map stay completely dark until input; **Water Ripple** glows continuously with undulating ambient water waves and crests on typing |
| **Homescreen Animation Speed Slider** | Adjust animation speed (`1–10`) directly from the **Laptop Keyboard** panel on the main window |
| **Fn + F4 Aura Cycling & OSD Toast** | Intercepts `Fn + F4` with debouncing to cycle RGB modes and show a custom vector icon toast above the taskbar instead of opening the screenshot tool |

---

## Core Features (From Upstream)

1. **Performance Modes:** Silent, Balanced, and Turbo
2. **GPU Modes:** Eco, Standard, Ultimate, and Optimized
3. **Fan Curves & Power Limits:** Custom CPU/GPU fan curve editor and TDP/SPL sliders
4. **Battery Care:** Custom battery charge limit (`60%–100%`)
5. **Display Controls:** Refresh rate switching and panel overdrive toggle
6. **Hotkeys & Fn-Lock:** Full ASUS ACPI hotkey support
7. **Live Telemetry:** CPU/GPU temperature, fan RPM, and battery power monitoring

---

## Keybindings

- `Fn + F4` — Cycle Aura RGB modes *(fixed & debounced)*
- `Fn + F5` — Cycle performance modes *(Silent / Balanced / Turbo)*
- `Fn + Up / Down` — Adjust keyboard backlight brightness
- `Fn + C` / `Fn + Esc` — Toggle Fn-Lock
- `Ctrl + Shift + F12` — Open / toggle G-Helper window

---

## Rainbow Palettes & 7-Color Studio

Used by **Rainbow**, **Rainbow Wave**, and **Spiral Rainbow** modes (click **Color** in the **Laptop Keyboard** panel to open **Rainbow Palette Studio**):

| ID | Palette Name | Color Preview | Description |
| :-: | :--- | :---: | :--- |
| **1** | **Red-Black** | ![Red-Black](docs/previews/palette-1.png) | Bright red fading into deep black |
| **2** | **Blue-Purple-Red** | ![Blue-Purple-Red](docs/previews/palette-2.png) | Blue blending through purple into red |
| **3** | **Blue-Red-Black repeat** | ![Blue-Red-Black](docs/previews/palette-3.png) | Repeated dark, blue, and red bands |
| **4** | **Orange-Pink-Red** | ![Orange-Pink-Red](docs/previews/palette-4.png) | Warm orange blending into pink and red |
| **5** | **Lime-Cyan** | ![Lime-Cyan](docs/previews/palette-5.png) | Lime-green ends with a cyan centre |
| **6** | **Yellow-Pink repeat** | ![Yellow-Pink](docs/previews/palette-6.png) | Alternating yellow, orange, and pink |
| **7** | **Magenta-Purple** | ![Magenta-Purple](docs/previews/palette-7.png) | Pink/magenta ends with a deep-purple centre |
| **8** | **Full Spectrum** | ![Full Spectrum](docs/previews/palette-8.png) | Purple → blue → cyan → green → yellow → orange → red |
| **Custom** | **7-Color Studio (Default)** | ![7-Color Studio](docs/previews/palette-custom-7.png) | 7 customizable stops (`#FFFF00`, `#0080FF`, `#FF007F`, `#FF00FF`, `#FF0000`, `#00FFFF`, `#8000FF`) with enable toggles, speed, direction & mirror symmetry |

---

## Complete RGB Modes Reference (with Color Previews)

> Swatches below use default user colors **Color 1 (`#00DCFF`)** and **Color 2 (`#FF0080`)** where a mode is user-color driven.  
> Modes showing **black on the left → color on the right** remain **completely off/black when idle** and illuminate only on keystrokes, mouse input, or audio playback.

### 1. ASUS Native Aura Modes
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Static** *(HW)* | ![Static](docs/previews/static.png) | Solid steady single color (`Color 1`) |
| **Breathing** *(HW)* | ![Breathing](docs/previews/breathe.png) | Smooth rhythmic fading in and out (`Color 1` / `Color 2`) |
| **Color Cycle** *(HW)* | ![Color Cycle](docs/previews/cycle.png) | Continuous full-spectrum HSV rotation |
| **Strobing / Flashing** *(HW)* | ![Strobing](docs/previews/strobe.png) | Rapid pulsing flash / disco strobe (`Color 1`) |
| **Rainbow** *(HW/SW)* | ![Rainbow](docs/previews/rainbow.png) | Rolling multi-color flow using the 8 selectable palettes or 7-Color Studio |
| **Comet** | ![Comet](docs/previews/comet.png) | Celestial comet trailing bright ice-white into `Color 1` |
| **Wave** | ![Wave](docs/previews/wave.png) | Sinusoidal color flux rolling across the keyboard |
| **Marquee** | ![Marquee](docs/previews/marquee.png) | Alternating carnival ticker-light between `Color 1` & `Color 2` |
| **Gradient** | ![Gradient](docs/previews/gradient.png) | Smooth harmonic gradient between `Color 1` and `Color 2` |
| **Glowing Yo-Yo** | ![Glowing Yo-Yo](docs/previews/yoyo.png) | Elastic oscillatory bounce between `Color 1` and `Color 2` |
| **Starry Night** | ![Starry Night](docs/previews/starry.png) | Deep night sky (`#14235A`) with twinkling star bursts |
| **Spectrum Cycle** *(HW)* | ![Spectrum Cycle](docs/previews/cycle.png) | Full chromatic rotation with gentle hue shifts |
| **Music** | ![Music](docs/previews/audio-vis.png) | Real-time audio rhythm and spectral equalizer (black when silent) |
| **Adaptive Color** | ![Adaptive Color](docs/previews/ambient.png) | SyncRGB Screen Sync — **Vibrant (Material-You 18-hue)** extraction matching active display colors in real time *(click Color for Studio & Phone Sync)* |
| **Custom / Aura Creator** | ![Aura Creator](docs/previews/aura-creator.png) | Multi-node keyframe progression (`#FF0080` → `#00DCFF` → `#FFC800` → `#A000FF`) |

### 2. Basic RGB Modes
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Pulse** | ![Pulse](docs/previews/pulse.png) | Sharp dynamic heartbeat-style brightness pulse (`Color 1`) |
| **Spectrum Cycling** | ![Spectrum Cycling](docs/previews/cycle.png) | Continuous gentle chromatic rotation |
| **Rainbow Wave** | ![Rainbow Wave](docs/previews/rainbow.png) | Harmonic multi-hue wave following selected Rainbow Palette |
| **Smooth** | ![Smooth](docs/previews/gradient.png) | Ultra-gradual dual-color crossfade (`Color 1` ↔ `Color 2`) |
| **Off** | ![Off](docs/previews/off.png) | Turns off keyboard RGB backlight completely |

### 3. Moving RGB Effects
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Wave** | ![Wave](docs/previews/wave.png) | Sinusoidal color flux across the keyboard |
| **Smooth Wave** | ![Smooth Wave](docs/previews/breathe.png) | Fluid continuous sinusoidal luminosity wave |
| **Spiral Rainbow** | ![Spiral Rainbow](docs/previews/spiral.png) | Fast rotating chromatic spiral shimmer |
| **Flow** | ![Flow](docs/previews/flow.png) | Cascading tidal color stream |
| **Swipe** | ![Swipe](docs/previews/swipe.png) | Directional sweep filling and emptying brightness |
| **Scan** | ![Scan](docs/previews/scan.png) | Discrete progressive zone radar scan |
| **Scanner / Cylon** | ![Scanner Cylon](docs/previews/scan.png) | Back-and-forth sweeping scanner beam |
| **Marquee** | ![Marquee](docs/previews/marquee.png) | Alternating ticker-light effect |
| **Snake** | ![Snake](docs/previews/snake.png) | Kinetic trailing pulse bouncing edge to edge |
| **Ribbon** | ![Ribbon](docs/previews/ribbon.png) | Silk ribbon smooth harmonic color flow |
| **Crosshair** | ![Crosshair](docs/previews/crosshair.png) | Focus reticle targeting pulse with white center flash |

### 4. Keyboard & Mouse Reactive Effects
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Reactive** | ![Reactive](docs/previews/reactive.png) | Black when idle; instant `Color 1` burst on keystroke |
| **Reactive Fade** | ![Reactive Fade](docs/previews/reactive.png) | Black when idle; bright flash with smooth exponential decay |
| **Reactive Punch** | ![Reactive Punch](docs/previews/reactive-punch.png) | Black when idle; white-hot strike decaying into `Color 1` |
| **Reactive Tornado** | ![Reactive Tornado](docs/previews/reactive-tornado.png) | Black when idle; swirling hue vortex advancing on each key |
| **Water Ripple** | ![Water Ripple](docs/previews/water-ripple.png) | **Always lit:** ambient undulating water waves (`Color 1`), surging to bright cyan-white crests on typing |
| **Typing Rainbow Ripple** | ![Typing Rainbow Ripple](docs/previews/typing-rainbow.png) | Black when idle; each keystroke triggers a random rainbow hue |
| **Raindrop / Rain** | ![Raindrop](docs/previews/raindrop.png) | Deep blue rain ambiance with bright cyan/white droplet splashes |
| **Mouse-Reactive Aura** | ![Mouse-Reactive Aura](docs/previews/mouse-reactive.png) | Black when idle; bursts with `Color 1` on global mouse clicks |
| **Omni Reactive** | ![Omni Reactive](docs/previews/omni-reactive.png) | Black when idle; unique per-key colors (`A–Z`, `0–9`, `F1–F12`, Numpad) + mouse click & scroll reactivity |

### 5. Special RGB Effects
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Starlight** | ![Starlight](docs/previews/starry.png) | Cascading starlight twinkles over deep sky |
| **Sparkle** | ![Sparkle](docs/previews/starry.png) | High-frequency diamond sparkle glimmers |
| **Lightning** | ![Lightning](docs/previews/lightning.png) | Dark storm sky (`#101637`) with sudden white lightning bursts |
| **Fire** | ![Fire](docs/previews/fire.png) | Warm fireplace embers (`#5A0000` → `#FF8C00` → `#FFDC00`) |
| **Realistic Fire** | ![Realistic Fire](docs/previews/fire.png) | Turbulent blazing flame physics |
| **Fireball** | ![Fireball](docs/previews/fireball.png) | Ember base (`#2D0C00`) erupting into white-hot `#FFF0C8` comets |
| **Meteor Shower** | ![Meteor Shower](docs/previews/fireball.png) | Blazing meteorites trailing across the horizon |
| **Snowing** | ![Snowing](docs/previews/snowing.png) | Gentle crystalline snowfall (`#DCF0FF`) |
| **Aurora Borealis** | ![Aurora Borealis](docs/previews/aurora.png) | Arctic Northern Lights shifting across emerald, cyan & violet |
| **Ocean Wave** | ![Ocean Wave](docs/previews/ocean.png) | Deep-sea swells (`#0032B4`) and turquoise tide breaks (`#00E6D2`) |
| **Nebula** | ![Nebula](docs/previews/nebula.png) | Cosmic gas cloud shifting between violet (`#5000B4`) & hot pink (`#FF1493`) |
| **Heartbeat** | ![Heartbeat](docs/previews/heartbeat.png) | Anatomical double-pulse cardiac rhythm (`#FF0028`) |
| **Random** | ![Random](docs/previews/random.png) | Chaotic kaleidoscopic color jumping |

### 6. Audio-Reactive Modes
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Music Mode** | ![Music Mode](docs/previews/audio-music.png) | Black when silent; pulsates between `Color 1` & `Color 2` to audio rhythm |
| **Audio Visualizer** | ![Audio Visualizer](docs/previews/audio-vis.png) | Black when silent; real-time spectral hue & intensity equalizer |
| **Frequency Visualizer** | ![Frequency Visualizer](docs/previews/audio-vis.png) | Black when silent; bass-to-treble spectral color shifts |
| **Audio Sparkle** | ![Audio Sparkle](docs/previews/audio-sparkle.png) | Black when silent; acoustic peaks burst into white-hot glimmers |
| **Audio Ripple** | ![Audio Ripple](docs/previews/audio-ripple.png) | Black when silent; beat transients trigger expanding `Color 1` → `Color 2` waves |
| **Sound Control** | ![Sound Control](docs/previews/audio-pulse.png) | Black when silent; full audio dynamic range modulating `Color 1` brightness |

### 7. Smart & System-Based Modes
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Screen Ambiance** | ![Screen Ambiance](docs/previews/ambient.png) | SyncRGB Screen Sync — **Average (Full-Screen Mean)** glow matching movies/games *(click Color for Studio & Phone Sync)* |
| **Temperature Mode** | ![Temperature Mode](docs/previews/temp.png) | Cool cyan → green → amber → red thermal zone visualizer |
| **System Monitor** | ![System Monitor](docs/previews/sysmon.png) | Integrated CPU load and system health color scale |
| **CPU Temperature** | ![CPU Temperature](docs/previews/temp.png) | Real-time CPU thermal package telemetry |
| **CPU / RAM Usage Visualizer** | ![CPU RAM Visualizer](docs/previews/sysmon.png) | Combined CPU load and RAM saturation scale |
| **Battery Visualizer** | ![Battery Visualizer](docs/previews/battery.png) | Red (`≤20%`) → Amber (`≤50%`) → Green (`>50%`), white pulse when charging |
| **WPM Heat Map** | ![WPM Heat Map](docs/previews/wpm.png) | Black when idle (0 WPM); shifts cyan → yellow → red as typing speed rises |
| **Pomodoro Timer** | ![Pomodoro Timer](docs/previews/pomodoro.png) | 25-min emerald-to-amber focus timer → cool blue (`#0064FF`) rest glow |

### 8. Customization Modes
| Mode | Preview | Behavior & Colors |
| :--- | :---: | :--- |
| **Custom Lighting** | ![Custom Lighting](docs/previews/static.png) | Custom user-defined color (`Color 1`) |
| **Per-Key RGB** | ![Per-Key RGB](docs/previews/static.png) | Software per-key emulation baseline |
| **Zone-Based RGB** | ![Zone-Based RGB](docs/previews/static.png) | Multi-zone color interpolation |
| **Individual Color Assignment** | ![Individual Color](docs/previews/static.png) | Direct custom color mapping |
| **Static Multi-Color** | ![Static Multi-Color](docs/previews/static.png) | Multi-color blend across keyboard lighting |
| **Gradient** | ![Gradient](docs/previews/gradient.png) | Smooth gradient between `Color 1` and `Color 2` |
| **Color Sweep** | ![Color Sweep](docs/previews/cycle.png) | Panoramic sweep across the entire hue spectrum |
| **Color Scan** | ![Color Scan](docs/previews/scan.png) | High-contrast scanning beam through spectrum |
| **Chromatic Breath** | ![Chromatic Breath](docs/previews/rainbow.png) | Multi-color breathing shifting hue on every inhale |
| **Party Mode** | ![Party Mode](docs/previews/party.png) | Ultra-energetic dance club disco strobe |

### 9. Curated Aesthetic Themes
| Mode | Preview | Palette |
| :--- | :---: | :--- |
| **Theme: Cyberpunk 2077** | ![Cyberpunk 2077](docs/previews/theme-cyberpunk.png) | Neon Pink (`#FF0080`) → Electric Violet → Toxic Cyan (`#00F0FF`) |
| **Theme: Synthwave 80s** | ![Synthwave 80s](docs/previews/theme-synthwave.png) | Hot Pink (`#FF1493`) → Electric Indigo (`#8A2BE2`) → Neon Cyan |
| **Theme: Matrix Terminal** | ![Matrix Terminal](docs/previews/theme-matrix.png) | Phosphor digital rain pulse (`#0A320F` → `#00FF3C`) |
| **Theme: Sunset Horizon** | ![Sunset Horizon](docs/previews/theme-sunset.png) | Blood Orange (`#FF3C00`) → Dusk Violet (`#8C00B4`) |
| **Theme: Neon Tokyo** | ![Neon Tokyo](docs/previews/theme-neon.png) | Electric Magenta (`#FF0064`) → Violet → Cyan (`#00FFDC`) |
| **Theme: Inferno Fire** | ![Inferno Fire](docs/previews/theme-inferno.png) | Scarlet Red (`#FF2800`) → Gold (`#FFB400`) |
| **Theme: Pastel Dream** | ![Pastel Dream](docs/previews/theme-pastel.png) | Baby Pink (`#FFB4D2`) → Soft Ice Blue (`#B4DCFF`) |
| **Theme: Police Strobe** | ![Police Strobe](docs/previews/theme-police.png) | Alternating Emergency Red (`#FF0000`) & Cobalt Blue (`#0050FF`) |

---

## Requirements

- **OS:** Windows 10 / 11 (x64)
- **Hardware:** ASUS laptop (TUF Gaming / Dash series for the software RGB engine; turn **Windows Dynamic Lighting** OFF so G-Helper controls your keyboard directly)
- **Driver:** ASUS System Control Interface v3 (from ASUS / Armoury Crate)
- **Runtime:** None required for the standalone `GHelper.exe` release *(*.NET 10 SDK* required only if building from source)*

---

## Installation

1. Go to the [Releases](../../releases) page.
2. Download the latest **`GHelper.exe`** *(portable single-file)* or **`GHelper.zip`**.
3. Verify the file hash against **`SHA256SUMS.txt`** if desired, extract *(if `.zip`)*, and run **`GHelper.exe`**.

---

## Building From Source

Requires **.NET 10 SDK** (`net10.0-windows`):

```powershell
git clone https://github.com/Vishnu-tppr/g-helper-aura-studio.git
cd g-helper-aura-studio

# Standard Release build
dotnet build app\GHelper.sln -c Release

# Framework-dependent publish
dotnet publish app\GHelper.csproj -c Release -r win-x64 --no-self-contained

# Self-contained single-file portable .exe
dotnet publish app\GHelper.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o app\bin\x64\Release\net10.0-windows\win-x64\standalone
```

---

## Credits

- **Original Project:** [seerge/g-helper](https://github.com/seerge/g-helper) — Lightweight Armoury Crate alternative for ASUS laptops.
- **License:** [GNU General Public License v3.0](LICENSE)

---

## ⚠️ Disclaimer

> [!WARNING]
> "Asus", "ROG", "TUF" and "Armoury Crate" are trademarks of AsusTek Computer, Inc. This software is provided "as is" without warranty. Misuse could cause system instability.
