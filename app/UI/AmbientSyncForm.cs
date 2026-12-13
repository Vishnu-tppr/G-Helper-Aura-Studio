using GHelper.Helpers;
using GHelper.TUF;
using GHelper.USB;
using System.Diagnostics;

namespace GHelper.UI
{
    /// <summary>
    /// Interactive Studio dialog for real-time Screen Ambient Light Sync & LAN Phone/Browser Sync.
    /// Exposes Vibrant (Material-You 18-hue) vs Average extraction, multi-monitor selection,
    /// FPS/smoothing/saturation/gain/delta sliders, volatile 0xB3 vs 0xB4 mode, and the embedded Phone Sync SSE server.
    /// </summary>
    public class AmbientSyncForm : RForm
    {
        private readonly float scale;
        private int S(int v) => (int)Math.Round(v * scale);

        private bool isUpdatingUi = false;

        private Panel liveSwatchPanel = null!;
        private Label labelTelemetry = null!;
        private RComboBox comboMode = null!;
        private RComboBox comboMonitor = null!;

        private RTrackBar trackFps = null!;
        private Label valFps = null!;
        private RTrackBar trackSmoothing = null!;
        private Label valSmoothing = null!;
        private RTrackBar trackSaturation = null!;
        private Label valSaturation = null!;
        private RTrackBar trackGain = null!;
        private Label valGain = null!;
        private RTrackBar trackDelta = null!;
        private Label valDelta = null!;
        private RTrackBar trackDark = null!;
        private Label valDark = null!;
        private RTrackBar trackCrop = null!;
        private Label valCrop = null!;

        private CheckBox checkNormalize = null!;
        private CheckBox checkBiosApply = null!;

        // Phone Sync Server controls
        private RButton buttonPhoneToggle = null!;
        private RButton buttonCopyUrl = null!;
        private RButton buttonOpenUrl = null!;
        private TextBox textPhoneUrl = null!;
        private Label labelPhoneStatus = null!;

        private readonly System.Windows.Forms.Timer liveTimer;

        public AmbientSyncForm()
        {
            Font = new Font("Segoe UI", 9F);
            Text = "Ambient Screen Sync & Phone Light Studio";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;

            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            BuildLayout();
            LoadValuesFromConfig();
            InitTheme();
            RefreshPhoneUi();

            liveTimer = new System.Windows.Forms.Timer { Interval = 50 };
            liveTimer.Tick += (s, e) => RefreshTelemetry();
            liveTimer.Start();

            FormClosing += (s, e) =>
            {
                liveTimer.Stop();
                liveTimer.Dispose();
            };
        }

        private void BuildLayout()
        {
            int pad = S(16);
            int width = S(500);
            int y = pad;

            // 1. Live Swatch + Telemetry Header
            liveSwatchPanel = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, S(34)),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.Black
            };
            Controls.Add(liveSwatchPanel);
            y += S(40);

            labelTelemetry = new Label
            {
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, S(20)),
                Text = "RGB(0, 0, 0) | Waiting for Ambient frames..."
            };
            Controls.Add(labelTelemetry);
            y += S(28);

            // 2. Mode & Monitor Dropdowns
            int halfW = (width - pad * 3) / 2;

            Controls.Add(new Label
            {
                Text = "Extraction Mode:",
                Location = new Point(pad, y),
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold)
            });
            Controls.Add(new Label
            {
                Text = "Target Monitor:",
                Location = new Point(pad * 2 + halfW, y),
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold)
            });
            y += S(22);

            comboMode = new RComboBox
            {
                Location = new Point(pad, y),
                Size = new Size(halfW, S(28)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            comboMode.Items.AddRange(new object[]
            {
                "Auto (Vibrant / Screen Average)",
                "Vibrant (Accent / Material You)",
                "Average (Full Screen Mean)"
            });
            comboMode.SelectedIndexChanged += (s, e) =>
            {
                if (isUpdatingUi) return;
                string modeStr = comboMode.SelectedIndex switch
                {
                    1 => "vibrant",
                    2 => "average",
                    _ => "auto"
                };
                AppConfig.Set("ambient_mode", modeStr);
                ScreenSyncEngine.ResetState();
            };
            Controls.Add(comboMode);

            comboMonitor = new RComboBox
            {
                Location = new Point(pad * 2 + halfW, y),
                Size = new Size(halfW, S(28)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            var screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                var b = screens[i].Bounds;
                string tag = screens[i].Primary ? " (Primary)" : "";
                comboMonitor.Items.Add($"[{i}] {b.Width}x{b.Height}{tag}");
            }
            if (comboMonitor.Items.Count == 0) comboMonitor.Items.Add("[0] Primary Display");
            comboMonitor.SelectedIndexChanged += (s, e) =>
            {
                if (isUpdatingUi) return;
                AppConfig.Set("ambient_monitor", Math.Max(0, comboMonitor.SelectedIndex));
                ScreenSyncEngine.ResetState();
            };
            Controls.Add(comboMonitor);
            y += S(38);

            // 3. Tuning Sliders
            (trackFps, valFps) = AddSliderRow("Target FPS", ref y, pad, width, 10, 60,
                v => { AppConfig.Set("ambient_fps", v); return $"{v} fps"; });
            (trackSmoothing, valSmoothing) = AddSliderRow("Smoothing", ref y, pad, width, 5, 100,
                v => { AppConfig.Set("ambient_smoothing", v); return $"{v / 100.0:0.00}"; });
            (trackSaturation, valSaturation) = AddSliderRow("Saturation", ref y, pad, width, 50, 250,
                v => { AppConfig.Set("ambient_saturation", v); return $"{v / 100.0:0.00}x"; });
            (trackGain, valGain) = AddSliderRow("Bright Gain", ref y, pad, width, 50, 350,
                v => { AppConfig.Set("ambient_gain", v); return $"{v / 100.0:0.00}x"; });
            (trackDelta, valDelta) = AddSliderRow("Delta Filter", ref y, pad, width, 1, 10,
                v => { AppConfig.Set("ambient_delta", v); return $"{v}"; });
            (trackDark, valDark) = AddSliderRow("Dark Cutoff", ref y, pad, width, 0, 40,
                v => { AppConfig.Set("ambient_dark_threshold", v); return $"{v}"; });
            (trackCrop, valCrop) = AddSliderRow("Crop Bars", ref y, pad, width, 0, 30,
                v => { AppConfig.Set("ambient_crop", v); return $"{v}%"; });

            // 4. Options Checkboxes
            checkNormalize = new CheckBox
            {
                Text = "Normalize 100% Brightness",
                Location = new Point(pad, y),
                AutoSize = true,
                Cursor = Cursors.Hand
            };
            checkNormalize.CheckedChanged += (s, e) =>
            {
                if (isUpdatingUi) return;
                AppConfig.Set("ambient_normalize", checkNormalize.Checked ? 1 : 0);
            };
            Controls.Add(checkNormalize);

            checkBiosApply = new CheckBox
            {
                Text = "Use BIOS Save (0xB4) instead of Volatile RAM (0xB3)",
                Location = new Point(pad + S(205), y),
                AutoSize = true,
                Cursor = Cursors.Hand
            };
            checkBiosApply.CheckedChanged += (s, e) =>
            {
                if (isUpdatingUi) return;
                AppConfig.Set("tuf_bios_apply", checkBiosApply.Checked ? 1 : 0);
            };
            Controls.Add(checkBiosApply);
            y += S(30);

            // 5. Phone / Browser Ambient Sync Section
            var phoneHeader = new Label
            {
                Text = "Phone / Tablet Browser Sync (LAN Wi-Fi / USB Tethering):",
                Location = new Point(pad, y),
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold)
            };
            Controls.Add(phoneHeader);
            y += S(24);

            buttonPhoneToggle = new RButton
            {
                Text = "Start Server",
                Location = new Point(pad, y),
                Size = new Size(S(115), S(28)),
                BorderColor = colorStandard
            };
            buttonPhoneToggle.Click += (s, e) => TogglePhoneServer();
            Controls.Add(buttonPhoneToggle);

            textPhoneUrl = new TextBox
            {
                Location = new Point(pad + S(123), y + S(2)),
                Size = new Size(width - pad * 2 - S(260), S(24)),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(textPhoneUrl);

            buttonCopyUrl = new RButton
            {
                Text = "Copy",
                Location = new Point(width - pad - S(130), y),
                Size = new Size(S(60), S(28)),
                BorderColor = colorStandard
            };
            buttonCopyUrl.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(textPhoneUrl.Text))
                {
                    Clipboard.SetText(textPhoneUrl.Text);
                    labelPhoneStatus.Text = "Copied URL to clipboard! Open it on your phone browser.";
                }
            };
            Controls.Add(buttonCopyUrl);

            buttonOpenUrl = new RButton
            {
                Text = "Open",
                Location = new Point(width - pad - S(64), y),
                Size = new Size(S(64), S(28)),
                BorderColor = colorStandard
            };
            buttonOpenUrl.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(textPhoneUrl.Text) && textPhoneUrl.Text.StartsWith("http"))
                {
                    try { Process.Start(new ProcessStartInfo(textPhoneUrl.Text) { UseShellExecute = true }); } catch { }
                }
            };
            Controls.Add(buttonOpenUrl);
            y += S(34);

            labelPhoneStatus = new Label
            {
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, S(20)),
                Text = "Server stopped (port 5000)."
            };
            Controls.Add(labelPhoneStatus);
            y += S(30);

            // 6. Footer Buttons
            var buttonReset = new RButton
            {
                Text = "Reset Defaults",
                Location = new Point(pad, y),
                Size = new Size(S(130), S(30)),
                BorderColor = colorStandard
            };
            buttonReset.Click += (s, e) => ResetDefaults();
            Controls.Add(buttonReset);

            var buttonClose = new RButton
            {
                Text = "Done",
                Location = new Point(width - pad - S(95), y),
                Size = new Size(S(95), S(30)),
                BorderColor = colorStandard
            };
            buttonClose.Click += (s, e) => Close();
            Controls.Add(buttonClose);

            ClientSize = new Size(width, y + S(44));
        }

        private (RTrackBar track, Label valLabel) AddSliderRow(
            string title, ref int y, int pad, int width, int min, int max, Func<int, string> onChange)
        {
            Controls.Add(new Label
            {
                Text = title,
                Location = new Point(pad, y + S(3)),
                Size = new Size(S(95), S(22))
            });

            var track = new RTrackBar
            {
                Location = new Point(pad + S(98), y),
                Size = new Size(width - pad * 2 - S(162), S(28)),
                Minimum = min,
                Maximum = max,
                TickStyle = TickStyle.None
            };

            var valLabel = new Label
            {
                Location = new Point(width - pad - S(58), y + S(3)),
                Size = new Size(S(58), S(22)),
                TextAlign = ContentAlignment.MiddleRight
            };

            track.Scroll += (s, e) =>
            {
                if (isUpdatingUi) return;
                valLabel.Text = onChange(track.Value);
            };

            Controls.Add(track);
            Controls.Add(valLabel);
            y += S(30);
            return (track, valLabel);
        }

        private void LoadValuesFromConfig()
        {
            isUpdatingUi = true;
            try
            {
                string mode = ScreenSyncEngine.ExtractionMode;
                comboMode.SelectedIndex = mode.Equals("vibrant", StringComparison.OrdinalIgnoreCase) ? 1
                    : mode.Equals("average", StringComparison.OrdinalIgnoreCase) ? 2 : 0;

                int mon = ScreenSyncEngine.MonitorIndex;
                comboMonitor.SelectedIndex = (mon >= 0 && mon < comboMonitor.Items.Count) ? mon : 0;

                trackFps.Value = ScreenSyncEngine.TargetFps;
                valFps.Text = $"{trackFps.Value} fps";

                int sm = Math.Clamp(AppConfig.Get("ambient_smoothing", 15), 5, 100);
                trackSmoothing.Value = sm;
                valSmoothing.Text = $"{sm / 100.0:0.00}";

                int sat = Math.Clamp(AppConfig.Get("ambient_saturation", 160), 50, 250);
                trackSaturation.Value = sat;
                valSaturation.Text = $"{sat / 100.0:0.00}x";

                int gain = Math.Clamp(AppConfig.Get("ambient_gain", 220), 50, 350);
                trackGain.Value = gain;
                valGain.Text = $"{gain / 100.0:0.00}x";

                int delta = ScreenSyncEngine.DeltaThreshold;
                trackDelta.Value = delta;
                valDelta.Text = $"{delta}";

                int dark = Math.Clamp(AppConfig.Get("ambient_dark_threshold", 12), 0, 40);
                trackDark.Value = dark;
                valDark.Text = $"{dark}";

                int crop = Math.Clamp(AppConfig.Get("ambient_crop", 15), 0, 30);
                trackCrop.Value = crop;
                valCrop.Text = $"{crop}%";

                checkNormalize.Checked = ScreenSyncEngine.NormalizeBrightness;
                checkBiosApply.Checked = AppConfig.Get("tuf_bios_apply", 0) == 1;
            }
            finally
            {
                isUpdatingUi = false;
            }
        }

        private void ResetDefaults()
        {
            AppConfig.Set("ambient_mode", "auto");
            AppConfig.Set("ambient_monitor", 0);
            AppConfig.Set("ambient_fps", 40);
            AppConfig.Set("ambient_smoothing", 15);
            AppConfig.Set("ambient_saturation", 160);
            AppConfig.Set("ambient_gain", 220);
            AppConfig.Set("ambient_gamma", 85);
            AppConfig.Set("ambient_dark_threshold", 12);
            AppConfig.Set("ambient_delta", 1);
            AppConfig.Set("ambient_crop", 15);
            AppConfig.Set("ambient_normalize", 0);
            AppConfig.Set("tuf_bios_apply", 0);
            ScreenSyncEngine.ResetState();
            LoadValuesFromConfig();
        }

        private void TogglePhoneServer()
        {
            if (PhoneSyncServer.IsRunning)
            {
                PhoneSyncServer.Stop();
                AppConfig.Set("ambient_phone_autostart", 0);
            }
            else
            {
                int port = Math.Clamp(AppConfig.Get("ambient_phone_port", 5000), 1024, 65535);
                if (PhoneSyncServer.Start(port))
                {
                    AppConfig.Set("ambient_phone_autostart", 1);
                }
                else
                {
                    MessageBox.Show($"Could not start Phone Sync Server on port {port}.\n{PhoneSyncServer.LastError}", "Phone Sync Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            RefreshPhoneUi();
        }

        private void RefreshPhoneUi()
        {
            if (PhoneSyncServer.IsRunning)
            {
                var urls = PhoneSyncServer.GetAvailableUrls();
                buttonPhoneToggle.Text = "Stop Server";
                textPhoneUrl.Text = urls[0];
                buttonCopyUrl.Enabled = true;
                buttonOpenUrl.Enabled = true;
                labelPhoneStatus.Text = $"Live on {urls.Count} address(es) | Connected devices: {PhoneSyncServer.ConnectedClients}";
            }
            else
            {
                buttonPhoneToggle.Text = "Start Server";
                textPhoneUrl.Text = "Stopped";
                buttonCopyUrl.Enabled = false;
                buttonOpenUrl.Enabled = false;
                labelPhoneStatus.Text = $"Server stopped (Port {AppConfig.Get("ambient_phone_port", 5000)}).";
            }
        }

        private void RefreshTelemetry()
        {
            Color col = ScreenSyncEngine.LastCapturedColor;
            liveSwatchPanel.BackColor = col;

            string cmdMode = AppConfig.Get("tuf_bios_apply", 0) == 1 ? "0xB4 (BIOS)" : "0xB3 (Volatile RAM)";
            labelTelemetry.Text = $"#{col.R:X2}{col.G:X2}{col.B:X2}  RGB({col.R,3}, {col.G,3}, {col.B,3})  |  {ScreenSyncEngine.MeasuredFps:0.0} fps  |  {ScreenSyncEngine.MeasuredWritesPerSec:0.0} writes/s  |  {cmdMode}";

            if (PhoneSyncServer.IsRunning)
            {
                int clients = PhoneSyncServer.ConnectedClients;
                var urls = PhoneSyncServer.GetAvailableUrls();
                labelPhoneStatus.Text = $"Live on {urls.Count} address(es) | Connected devices: {clients}";
            }
        }
    }
}
