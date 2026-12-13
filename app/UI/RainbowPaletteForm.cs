using GHelper.Helpers;
using GHelper.TUF;
using GHelper.USB;
using System.Drawing.Drawing2D;

namespace GHelper.UI
{
    /// <summary>
    /// Interactive 7-Box Color Studio replicating the EvoFox utility for Rainbow / Flowing Water Effect.
    /// Provides customizable 7 color swatches, dynamic per-slot enable checkboxes,
    /// traversal directions (Clockwise, Anti Clockwise, Two way, Overwrite), symmetry mirroring,
    /// and live single-zone hardware streaming.
    /// </summary>
    public class RainbowPaletteForm : RForm
    {
        private float scale;
        private int S(int v) => (int)Math.Round(v * scale);

        private bool isUpdatingUi = false;

        private RComboBox comboPreset;
        private readonly Button[] swatchButtons = new Button[7];
        private readonly CheckBox[] slotCheckboxes = new CheckBox[7];
        private RTrackBar trackBrightness;
        private Label labelBrightnessVal;
        private RTrackBar trackSpeed;
        private Label labelSpeedVal;

        private CheckBox checkSymmetry;
        private RadioButton radioClockwise;
        private RadioButton radioAntiClockwise;
        private RadioButton radioTwoWay;
        private RadioButton radioOverwrite;

        private Panel livePreviewPanel;
        private System.Windows.Forms.Timer previewTimer;

        private List<Color> currentColors;
        private bool[] currentEnabled;

        public RainbowPaletteForm()
        {
            Font = new Font("Segoe UI", 9F);
            Text = "Rainbow Palette Studio — Flowing Water Effect";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;

            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            currentColors = LightingCatalog.GetCustomRainbowColors();
            currentEnabled = LightingCatalog.GetCustomRainbowEnabled();

            int savedPal = AppConfig.Get("tuf_rainbow_palette", 0);
            if (savedPal >= 1 && savedPal <= LightingCatalog.RainbowPalettes.Count)
            {
                var pal = LightingCatalog.RainbowPalettes[savedPal - 1];
                for (int i = 0; i < 7; i++)
                {
                    if (i < pal.Colors.Length)
                    {
                        currentColors[i] = pal.Colors[i];
                        currentEnabled[i] = true;
                    }
                    else
                    {
                        currentEnabled[i] = false;
                    }
                }
            }

            // Ensure mode is AuraRainbow when opening studio
            AppConfig.Set("aura_mode", (int)AuraMode.AuraRainbow);
            Aura.Mode = AuraMode.AuraRainbow;

            BuildLayout();
            InitTheme();

            TufLightingEngine.UpdateBrightness(trackBrightness.Value);
            TufLightingEngine.InvalidateRainbowCache();
            Aura.ApplyAura();

            previewTimer = new System.Windows.Forms.Timer { Interval = 33 };
            previewTimer.Tick += (s, e) => livePreviewPanel.Invalidate();
            previewTimer.Start();

            FormClosing += (s, e) =>
            {
                previewTimer.Stop();
                previewTimer.Dispose();
            };
        }

        private void BuildLayout()
        {
            int pad = S(16);
            int formWidth = S(480);
            ClientSize = new Size(formWidth, S(470));

            // 1. Preset Dropdown Header
            var labelEffect = new Label
            {
                Text = "Lighting Effect / Preset:",
                Location = new Point(pad, pad),
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold)
            };
            Controls.Add(labelEffect);

            comboPreset = new RComboBox
            {
                Location = new Point(pad, pad + S(24)),
                Size = new Size(formWidth - pad * 2, S(28)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            comboPreset.Items.Add("★ Flowing Water Effect (7 Custom Colors)");
            foreach (var pal in LightingCatalog.RainbowPalettes)
            {
                comboPreset.Items.Add($"Preset {pal.Id}: {pal.Name}");
            }

            int savedPal = AppConfig.Get("tuf_rainbow_palette", 0);
            isUpdatingUi = true;
            comboPreset.SelectedIndex = (savedPal >= 0 && savedPal <= LightingCatalog.RainbowPalettes.Count) ? savedPal : 0;
            isUpdatingUi = false;
            comboPreset.SelectedIndexChanged += ComboPreset_SelectedIndexChanged;
            Controls.Add(comboPreset);

            // 2. 7 Color Swatch Boxes & Checkboxes
            int swatchesTop = pad + S(64);
            int slotWidth = S(44);
            int slotHeight = S(44);
            int totalSlotsWidth = 7 * slotWidth;
            int gap = (formWidth - pad * 2 - totalSlotsWidth) / 6;

            for (int i = 0; i < 7; i++)
            {
                int idx = i;
                int x = pad + i * (slotWidth + gap);

                // Color Swatch Button
                var btn = new Button
                {
                    Location = new Point(x, swatchesTop),
                    Size = new Size(slotWidth, slotHeight),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = currentColors[i],
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                btn.FlatAppearance.BorderSize = 2;
                btn.FlatAppearance.BorderColor = currentEnabled[i] ? Color.White : Color.FromArgb(50, 50, 50);
                btn.Click += (s, e) => OnSlotColorClick(idx);
                swatchButtons[i] = btn;
                Controls.Add(btn);

                // Slot Enable Checkbox directly beneath
                var chk = new CheckBox
                {
                    Location = new Point(x + (slotWidth - S(18)) / 2, swatchesTop + slotHeight + S(6)),
                    Size = new Size(S(18), S(18)),
                    Checked = currentEnabled[i],
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                chk.CheckedChanged += (s, e) =>
                {
                    if (isUpdatingUi) return;
                    currentEnabled[idx] = chk.Checked;
                    swatchButtons[idx].FlatAppearance.BorderColor = chk.Checked ? Color.White : Color.FromArgb(50, 50, 50);

                    isUpdatingUi = true;
                    AppConfig.Set("tuf_rainbow_palette", 0);
                    comboPreset.SelectedIndex = 0; // Switch to custom
                    isUpdatingUi = false;

                    SaveAndApply();
                };
                slotCheckboxes[i] = chk;
                Controls.Add(chk);
            }

            // 3. Live Keyboard Hardware Backlight Preview Strip
            int previewTop = swatchesTop + slotHeight + S(36);
            livePreviewPanel = new Panel
            {
                Location = new Point(pad, previewTop),
                Size = new Size(formWidth - pad * 2, S(36)),
                BorderStyle = BorderStyle.FixedSingle
            };
            livePreviewPanel.Paint += LivePreviewPanel_Paint;
            Controls.Add(livePreviewPanel);

            // 4. Sliders Section: Brightness & Speed
            int slidersTop = previewTop + S(46);

            var labelBrightness = new Label
            {
                Text = "Brightness",
                Location = new Point(pad, slidersTop + S(4)),
                Size = new Size(S(80), S(22))
            };
            Controls.Add(labelBrightness);

            trackBrightness = new RTrackBar
            {
                Location = new Point(pad + S(85), slidersTop),
                Size = new Size(formWidth - pad * 2 - S(140), S(30)),
                Minimum = 0,
                Maximum = 100,
                Value = Math.Clamp(AppConfig.Get("aura_brightness", 100), 0, 100),
                TickStyle = TickStyle.None
            };
            trackBrightness.Scroll += (s, e) =>
            {
                labelBrightnessVal.Text = $"{trackBrightness.Value}%";
                AppConfig.Set("aura_brightness", trackBrightness.Value);
                TufLightingEngine.UpdateBrightness(trackBrightness.Value);
            };
            Controls.Add(trackBrightness);

            labelBrightnessVal = new Label
            {
                Text = $"{trackBrightness.Value}%",
                Location = new Point(formWidth - pad - S(48), slidersTop + S(4)),
                Size = new Size(S(48), S(22)),
                TextAlign = ContentAlignment.MiddleRight
            };
            Controls.Add(labelBrightnessVal);

            // Speed Slider
            int speedTop = slidersTop + S(34);
            var labelSpeed = new Label
            {
                Text = "Speed",
                Location = new Point(pad, speedTop + S(4)),
                Size = new Size(S(80), S(22))
            };
            Controls.Add(labelSpeed);

            int currentSpeedVal = AppConfig.Get("lighting_speed", -1);
            if (currentSpeedVal < 1 || currentSpeedVal > 10)
            {
                currentSpeedVal = Aura.Speed switch
                {
                    AuraSpeed.Slow => 2,
                    AuraSpeed.Fast => 8,
                    _ => 5
                };
            }
            trackSpeed = new RTrackBar
            {
                Location = new Point(pad + S(85), speedTop),
                Size = new Size(formWidth - pad * 2 - S(140), S(30)),
                Minimum = 1,
                Maximum = 10,
                Value = currentSpeedVal,
                TickStyle = TickStyle.None
            };
            trackSpeed.Scroll += (s, e) =>
            {
                int val = trackSpeed.Value;
                labelSpeedVal.Text = val <= 3 ? "Slow" : (val >= 8 ? "Fast" : "Med");
                AuraSpeed sMode = val <= 3 ? AuraSpeed.Slow : (val >= 8 ? AuraSpeed.Fast : AuraSpeed.Normal);
                Aura.Speed = sMode;
                AppConfig.Set("lighting_speed", val);
                AppConfig.Set("aura_speed", (int)sMode);
                TufLightingEngine.UpdateSpeed(val);
                Program.settingsForm?.UpdateKeyboardSpeedSlider(val);
            };
            Controls.Add(trackSpeed);

            labelSpeedVal = new Label
            {
                Text = trackSpeed.Value <= 3 ? "Slow" : (trackSpeed.Value >= 8 ? "Fast" : "Med"),
                Location = new Point(formWidth - pad - S(48), speedTop + S(4)),
                Size = new Size(S(48), S(22)),
                TextAlign = ContentAlignment.MiddleRight
            };
            Controls.Add(labelSpeedVal);

            // 5. Direction & Symmetry Options
            int optionsTop = speedTop + S(42);

            checkSymmetry = new CheckBox
            {
                Text = "Symmetry",
                Location = new Point(pad + S(10), optionsTop),
                Size = new Size(S(180), S(24)),
                Checked = AppConfig.Get("tuf_rainbow_symmetry", 0) == 1,
                Cursor = Cursors.Hand
            };
            checkSymmetry.CheckedChanged += (s, e) =>
            {
                if (isUpdatingUi) return;
                AppConfig.Set("tuf_rainbow_symmetry", checkSymmetry.Checked ? 1 : 0);
                SaveAndApply();
            };
            Controls.Add(checkSymmetry);

            int dir = AppConfig.Get("tuf_rainbow_direction", 0);
            int radioRow1 = optionsTop + S(28);
            int radioRow2 = radioRow1 + S(24);
            int col1X = pad + S(10);
            int col2X = pad + S(220);

            radioClockwise = new RadioButton
            {
                Text = "Clockwise",
                Location = new Point(col1X, radioRow1),
                Size = new Size(S(180), S(22)),
                Checked = (dir == 0),
                Cursor = Cursors.Hand
            };
            radioClockwise.CheckedChanged += (s, e) => { if (radioClockwise.Checked && !isUpdatingUi) SetDirection(0); };
            Controls.Add(radioClockwise);

            radioAntiClockwise = new RadioButton
            {
                Text = "Anti Clockwise",
                Location = new Point(col2X, radioRow1),
                Size = new Size(S(180), S(22)),
                Checked = (dir == 1),
                Cursor = Cursors.Hand
            };
            radioAntiClockwise.CheckedChanged += (s, e) => { if (radioAntiClockwise.Checked && !isUpdatingUi) SetDirection(1); };
            Controls.Add(radioAntiClockwise);

            radioTwoWay = new RadioButton
            {
                Text = "Two way",
                Location = new Point(col1X, radioRow2),
                Size = new Size(S(180), S(22)),
                Checked = (dir == 2),
                Cursor = Cursors.Hand
            };
            radioTwoWay.CheckedChanged += (s, e) => { if (radioTwoWay.Checked && !isUpdatingUi) SetDirection(2); };
            Controls.Add(radioTwoWay);

            radioOverwrite = new RadioButton
            {
                Text = "Overwrite",
                Location = new Point(col2X, radioRow2),
                Size = new Size(S(180), S(22)),
                Checked = (dir == 3),
                Cursor = Cursors.Hand
            };
            radioOverwrite.CheckedChanged += (s, e) => { if (radioOverwrite.Checked && !isUpdatingUi) SetDirection(3); };
            Controls.Add(radioOverwrite);

            // 6. Action Bar
            int buttonsTop = radioRow2 + S(34);
            var btnReset = new RButton
            {
                Text = "Reset Defaults",
                Location = new Point(pad, buttonsTop),
                Size = new Size(S(130), S(30))
            };
            btnReset.Click += (s, e) => ResetDefaults();
            Controls.Add(btnReset);

            var btnClose = new RButton
            {
                Text = "Close",
                Location = new Point(formWidth - pad - S(90), buttonsTop),
                Size = new Size(S(90), S(30)),
                DialogResult = DialogResult.OK
            };
            Controls.Add(btnClose);
        }

        private void OnSlotColorClick(int idx)
        {
            using var picker = new RColorPicker(currentColors[idx]);
            picker.ColorChanged += c =>
            {
                ApplySlotColor(idx, c);
            };
            if (picker.ShowDialog(this) == DialogResult.OK)
            {
                ApplySlotColor(idx, picker.Color);
            }
        }

        private void ApplySlotColor(int idx, Color c)
        {
            currentColors[idx] = c;
            swatchButtons[idx].BackColor = c;
            currentEnabled[idx] = true;
            slotCheckboxes[idx].Checked = true;
            swatchButtons[idx].FlatAppearance.BorderColor = Color.White;

            isUpdatingUi = true;
            AppConfig.Set("tuf_rainbow_palette", 0);
            comboPreset.SelectedIndex = 0; // Switch to custom
            isUpdatingUi = false;

            SaveAndApply();
        }

        private void SetDirection(int d)
        {
            AppConfig.Set("tuf_rainbow_direction", d);
            SaveAndApply();
        }

        private void ComboPreset_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (isUpdatingUi) return;

            int sel = comboPreset.SelectedIndex;
            AppConfig.Set("tuf_rainbow_palette", sel);

            isUpdatingUi = true;
            if (sel >= 1 && sel <= LightingCatalog.RainbowPalettes.Count)
            {
                var pal = LightingCatalog.RainbowPalettes[sel - 1];
                for (int i = 0; i < 7; i++)
                {
                    if (i < pal.Colors.Length)
                    {
                        currentColors[i] = pal.Colors[i];
                        currentEnabled[i] = true;
                    }
                    else
                    {
                        currentEnabled[i] = false;
                    }
                    swatchButtons[i].BackColor = currentColors[i];
                    slotCheckboxes[i].Checked = currentEnabled[i];
                    swatchButtons[i].FlatAppearance.BorderColor = currentEnabled[i] ? Color.White : Color.FromArgb(50, 50, 50);
                }
            }
            else if (sel == 0)
            {
                currentColors = LightingCatalog.GetCustomRainbowColors();
                currentEnabled = LightingCatalog.GetCustomRainbowEnabled();
                for (int i = 0; i < 7; i++)
                {
                    swatchButtons[i].BackColor = currentColors[i];
                    slotCheckboxes[i].Checked = currentEnabled[i];
                    swatchButtons[i].FlatAppearance.BorderColor = currentEnabled[i] ? Color.White : Color.FromArgb(50, 50, 50);
                }
            }
            isUpdatingUi = false;

            SaveAndApply();
        }

        private void ResetDefaults()
        {
            isUpdatingUi = true;
            currentColors = new List<Color>(LightingCatalog.DefaultCustomRainbowColors);
            currentEnabled = new bool[] { true, true, true, true, true, true, true };
            checkSymmetry.Checked = false;
            radioClockwise.Checked = true;
            comboPreset.SelectedIndex = 0;

            for (int i = 0; i < 7; i++)
            {
                swatchButtons[i].BackColor = currentColors[i];
                slotCheckboxes[i].Checked = true;
                swatchButtons[i].FlatAppearance.BorderColor = Color.White;
            }
            isUpdatingUi = false;

            AppConfig.Set("tuf_rainbow_palette", 0);
            AppConfig.Set("tuf_rainbow_direction", 0);
            AppConfig.Set("tuf_rainbow_symmetry", 0);
            SaveAndApply();
        }

        private void SaveAndApply()
        {
            AppConfig.Set("aura_mode", (int)AuraMode.AuraRainbow);
            Aura.Mode = AuraMode.AuraRainbow;
            LightingCatalog.SetCustomRainbowColors(currentColors, currentEnabled);
            TufLightingEngine.InvalidateRainbowCache();
            Aura.ApplyAura();
        }

        private void LivePreviewPanel_Paint(object? sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Gather active colors
            var active = new List<Color>();
            for (int i = 0; i < 7 && i < currentColors.Count; i++)
            {
                if (i < currentEnabled.Length && currentEnabled[i])
                    active.Add(currentColors[i]);
            }
            if (active.Count == 0) active.Add(Color.Black);

            if (checkSymmetry.Checked && active.Count > 2)
            {
                var mirrored = new List<Color>(active);
                for (int j = active.Count - 2; j > 0; j--)
                    mirrored.Add(active[j]);
                active = mirrored;
            }

            double sec = DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond;
            int speedVal = trackSpeed.Value;
            // Serene, non-flashy flowing water effect (10s to 26s full cycle matching real ASUS Aura)
            double cycleSec = Math.Clamp(26.0 - (speedVal - 1) * 1.8, 8.0, 26.0);
            double rawPhase = (sec % cycleSec) / cycleSec;

            int dir = AppConfig.Get("tuf_rainbow_direction", 0);
            double phase = rawPhase;
            if (dir == 1) phase = (1.0 - rawPhase) % 1.0;
            else if (dir == 2)
            {
                double tri = (sec % (cycleSec * 2.0)) / cycleSec;
                phase = tri <= 1.0 ? tri : (2.0 - tri);
            }

            int count = active.Count;
            Color liveCol;
            if (dir == 3)
            {
                double pos = phase * count;
                int idx1 = (int)Math.Floor(pos) % count;
                int idx2 = (idx1 + 1) % count;
                double sub = pos - Math.Floor(pos);
                if (sub < 0.85)
                {
                    liveCol = active[idx1];
                }
                else
                {
                    double f = (sub - 0.85) / 0.15;
                    liveCol = BlendColorsSmooth(active[idx1], active[idx2], f);
                }
            }
            else
            {
                double pos = phase * count;
                int i1 = (int)Math.Floor(pos) % count;
                int i2 = (i1 + 1) % count;
                double f = pos - Math.Floor(pos);
                liveCol = BlendColorsSmooth(active[i1], active[i2], f);
            }

            // Fill preview panel background with computed color
            using (var brush = new SolidBrush(liveCol))
            {
                g.FillRectangle(brush, livePreviewPanel.ClientRectangle);
            }

            // Text overlay
            string text = $"Single-Zone Live Stream: #{liveCol.R:X2}{liveCol.G:X2}{liveCol.B:X2} ({active.Count} stops)";
            Color textCol = (liveCol.R * 0.299 + liveCol.G * 0.587 + liveCol.B * 0.114) > 130 ? Color.Black : Color.White;
            using (var textBrush = new SolidBrush(textCol))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(text, Font, textBrush, livePreviewPanel.ClientRectangle, sf);
            }
        }

        private static (double H, double S, double V) RgbToHsv(Color c)
        {
            double r = c.R / 255.0;
            double g = c.G / 255.0;
            double b = c.B / 255.0;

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
    }
}
