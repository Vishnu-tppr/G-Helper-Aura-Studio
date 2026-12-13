using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace GHelper.Helpers
{
    public class AudioVisualizer : IMMNotificationClient
    {
        public static readonly AudioVisualizer Shared = new();

        private readonly HashSet<Action<double[]>> subscribers = new();
        private volatile Action<double[]>[] subscriberSnapshot = Array.Empty<Action<double[]>>();

        private double[]? audioValues;
        private WasapiCapture? capture;
        private string? captureDeviceId;
        private MMDevice? activeDevice;
        private MMDeviceEnumerator? enumerator;

        private readonly object _lock = new();
        private volatile bool _running;
        private volatile bool _stopping;

        public bool IsRunning => _running;

        public bool Subscribe(Action<double[]> handler)
        {
            lock (_lock)
            {
                if (subscribers.Contains(handler)) return true;
                if (subscribers.Count == 0 && !StartCapture()) return false;
                subscribers.Add(handler);
                subscriberSnapshot = subscribers.ToArray();
                return true;
            }
        }

        public void Unsubscribe(Action<double[]> handler)
        {
            lock (_lock)
            {
                if (!subscribers.Remove(handler)) return;
                subscriberSnapshot = subscribers.ToArray();
                if (subscribers.Count == 0) StopCapture();
            }
        }

        private bool StartCapture()
        {
            if (_running) return true;
            _stopping = false;

            try
            {
                enumerator = new MMDeviceEnumerator();
                enumerator.RegisterEndpointNotificationCallback(this);

                // Prioritize Multimedia role (where music/games play) over Console/Communications (AI Noise-Canceling Speaker)
                MMDevice? device = null;
                try
                {
                    device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("AudioVisualizer: GetDefaultAudioEndpoint(Multimedia) failed: " + ex.Message);
                }

                if (device == null)
                {
                    try
                    {
                        device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
                    }
                    catch (Exception ex)
                    {
                        Logger.WriteLine("AudioVisualizer: GetDefaultAudioEndpoint(Console) failed: " + ex.Message);
                    }
                }

                if (device == null)
                {
                    Logger.WriteLine("AudioVisualizer: no default render audio endpoint found.");
                    Cleanup();
                    return false;
                }

                activeDevice = device;
                captureDeviceId = device.ID;

                try
                {
                    capture = new WasapiLoopbackCapture(activeDevice);
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("AudioVisualizer: WasapiLoopbackCapture(activeDevice) failed: " + ex.Message + ", falling back to default loopback");
                    capture = new WasapiLoopbackCapture();
                }

                var fmt = capture.WaveFormat;
                Logger.WriteLine($"AudioVisualizer: capture started on [{device.FriendlyName}] ({fmt.Encoding}, {fmt.BitsPerSample}-bit, {fmt.Channels}ch, {fmt.SampleRate}Hz)");

                capture.DataAvailable += Capture_DataAvailable;
                capture.RecordingStopped += Capture_RecordingStopped;
                capture.StartRecording();

                _running = true;
                return true;
            }
            catch (Exception ex)
            {
                Logger.WriteLine("AudioVisualizer: StartCapture error: " + ex);
                Cleanup();
                return false;
            }
        }

        private void Capture_RecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (!_running || _stopping) return;
            Logger.WriteLine("AudioVisualizer: recording stopped" + (e.Exception != null ? $": {e.Exception.Message}" : ""));
            Task.Delay(300).ContinueWith(_ =>
            {
                lock (_lock)
                {
                    if (!_running || _stopping || subscribers.Count == 0) return;
                    StopCapture();
                    StartCapture();
                }
            });
        }

        private void StopCapture()
        {
            _stopping = true;
            _running = false;
            Cleanup();
            _stopping = false;
        }

        private void Cleanup()
        {
            if (enumerator is not null)
            {
                try { enumerator.UnregisterEndpointNotificationCallback(this); }
                catch (Exception ex) { Logger.WriteLine("AudioVisualizer: unregister failed: " + ex); }
            }

            if (capture is not null)
            {
                try
                {
                    capture.DataAvailable -= Capture_DataAvailable;
                    capture.RecordingStopped -= Capture_RecordingStopped;
                    capture.StopRecording();
                    capture.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("AudioVisualizer: dispose failed: " + ex);
                }
                capture = null;
            }

            if (activeDevice is not null)
            {
                try { activeDevice.Dispose(); } catch { /* ignore */ }
                activeDevice = null;
            }

            captureDeviceId = null;

            if (enumerator is not null)
            {
                try { enumerator.Dispose(); } catch { /* ignore */ }
                enumerator = null;
            }
        }

        private static readonly Guid SubtypeIeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");
        private static readonly Guid SubtypePcm = new("00000001-0000-0010-8000-00aa00389b71");

        private void Capture_DataAvailable(object? sender, WaveInEventArgs e)
        {
            if (capture is null || e.Buffer == null || e.BytesRecorded <= 0) return;

            try
            {
                var fmt = capture.WaveFormat;
                int channels = fmt.Channels;
                int bitsPerSample = fmt.BitsPerSample;
                int bytesPerSamplePerChannel = bitsPerSample / 8;
                int bytesPerFrame = bytesPerSamplePerChannel * channels;
                if (bytesPerFrame <= 0 || channels <= 0) return;

                int totalFrames = e.BytesRecorded / bytesPerFrame;
                if (totalFrames <= 0) return;

                // Process up to 2048 frames (the most recent frames in buffer to ensure real-time visualizer response)
                int processFrames = Math.Min(totalFrames, 2048);
                int frameStartOffset = (totalFrames - processFrames) * bytesPerFrame;

                if (audioValues == null || audioValues.Length != processFrames)
                {
                    audioValues = new double[processFrames];
                }

                bool isFloat = fmt.Encoding == WaveFormatEncoding.IeeeFloat ||
                               (fmt is WaveFormatExtensible extFloat && extFloat.SubFormat == SubtypeIeeeFloat);
                bool isPcm = fmt.Encoding == WaveFormatEncoding.Pcm ||
                             (fmt is WaveFormatExtensible extPcm && extPcm.SubFormat == SubtypePcm);

                // WASAPI loopback on 32-bit default output is typically IEEE Float
                if (!isFloat && !isPcm && bytesPerSamplePerChannel == 4)
                {
                    isFloat = true;
                }

                if (bytesPerSamplePerChannel == 4 && isFloat)
                {
                    for (int i = 0; i < processFrames; i++)
                    {
                        int frameOffset = frameStartOffset + i * bytesPerFrame;
                        double sum = 0.0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            float val = BitConverter.ToSingle(e.Buffer, frameOffset + ch * 4);
                            if (!float.IsNaN(val) && !float.IsInfinity(val))
                                sum += val;
                        }
                        audioValues[i] = sum / channels;
                    }
                }
                else if (bytesPerSamplePerChannel == 3) // 24-bit PCM (Realtek HD Audio default on ASUS TUF F15!)
                {
                    for (int i = 0; i < processFrames; i++)
                    {
                        int frameOffset = frameStartOffset + i * bytesPerFrame;
                        double sum = 0.0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            int offset = frameOffset + ch * 3;
                            int raw = e.Buffer[offset] | (e.Buffer[offset + 1] << 8) | (e.Buffer[offset + 2] << 16);
                            if ((raw & 0x800000) != 0)
                                raw |= unchecked((int)0xFF000000);
                            sum += raw / 8388608.0;
                        }
                        audioValues[i] = sum / channels;
                    }
                }
                else if (bytesPerSamplePerChannel == 2) // 16-bit PCM
                {
                    for (int i = 0; i < processFrames; i++)
                    {
                        int frameOffset = frameStartOffset + i * bytesPerFrame;
                        double sum = 0.0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            short val = BitConverter.ToInt16(e.Buffer, frameOffset + ch * 2);
                            sum += val / 32768.0;
                        }
                        audioValues[i] = sum / channels;
                    }
                }
                else if (bytesPerSamplePerChannel == 4 && isPcm) // 32-bit PCM
                {
                    for (int i = 0; i < processFrames; i++)
                    {
                        int frameOffset = frameStartOffset + i * bytesPerFrame;
                        double sum = 0.0;
                        for (int ch = 0; ch < channels; ch++)
                        {
                            int val = BitConverter.ToInt32(e.Buffer, frameOffset + ch * 4);
                            sum += val / 2147483648.0;
                        }
                        audioValues[i] = sum / channels;
                    }
                }
                else
                {
                    Array.Clear(audioValues, 0, audioValues.Length);
                }

                double[] padded = FftSharp.Pad.ZeroPad(audioValues);
                var fft = FftSharp.FFT.Forward(padded);
                double[] mag = FftSharp.FFT.Magnitude(fft);

                var subs = subscriberSnapshot;
                for (int s = 0; s < subs.Length; s++)
                {
                    try { subs[s].Invoke(mag); }
                    catch (Exception ex) { Logger.WriteLine("AudioVisualizer: subscriber threw: " + ex.Message); }
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine("AudioVisualizer: Capture_DataAvailable error: " + ex.Message);
            }
        }

        public void OnDeviceStateChanged(string deviceId, DeviceState newState)
        {
            if (!_running || _stopping) return;
            if (deviceId == captureDeviceId && newState != DeviceState.Active)
            {
                Logger.WriteLine($"AudioVisualizer: active device state changed to {newState}, restarting capture");
                Task.Delay(200).ContinueWith(_ =>
                {
                    lock (_lock)
                    {
                        if (subscribers.Count == 0) return;
                        StopCapture();
                        StartCapture();
                    }
                });
            }
        }

        public void OnDeviceAdded(string pwstrDeviceId) { }
        public void OnDeviceRemoved(string deviceId) { }
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (!_running || _stopping) return;
            if (flow != DataFlow.Render || (role != Role.Multimedia && role != Role.Console)) return;

            var current = captureDeviceId;
            if (!string.IsNullOrEmpty(current) && current == defaultDeviceId) return;

            Logger.WriteLine($"AudioVisualizer: default output changed (role={role}) -> {defaultDeviceId}");
            captureDeviceId = defaultDeviceId;

            Task.Delay(100).ContinueWith(_ =>
            {
                lock (_lock)
                {
                    if (subscribers.Count == 0) return;
                    StopCapture();
                    StartCapture();
                }
            });
        }
    }
}
