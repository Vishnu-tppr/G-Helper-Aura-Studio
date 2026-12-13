using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace GHelper.TUF
{
    /// <summary>
    /// Embedded HTTP + Server-Sent Events (SSE) server allowing any phone or tablet browser
    /// on the same Wi-Fi / LAN / USB tethering network to act as a synchronized ambient light.
    /// Implements the SyncRGB phone-screen-sync feature natively without Python/Flask.
    /// </summary>
    public static class PhoneSyncServer
    {
        private static readonly object _lock = new();
        private static TcpListener? _listener;
        private static CancellationTokenSource? _cts;
        private static volatile bool _running = false;
        private static int _port = 5000;
        private static int _connectedClients = 0;

        private static string _currentHex = "#000000";
        private static volatile bool _externalFeedActive = false;
        private static long _lastExternalUpdateTicks = 0;

        public static bool IsRunning => _running;
        public static int Port => _port;
        public static int ConnectedClients => Volatile.Read(ref _connectedClients);
        public static string? LastError { get; private set; }

        public static void UpdateColor(Color color)
        {
            _externalFeedActive = true;
            _lastExternalUpdateTicks = Environment.TickCount64;
            Volatile.Write(ref _currentHex, $"#{color.R:x2}{color.G:x2}{color.B:x2}");
        }

        public static bool Start(int port = 5000)
        {
            lock (_lock)
            {
                if (_running) return true;
                LastError = null;
                _port = Math.Clamp(port, 1024, 65535);

                try
                {
                    _listener = new TcpListener(IPAddress.Any, _port);
                    _listener.Start();
                    _cts = new CancellationTokenSource();
                    _running = true;

                    var token = _cts.Token;
                    Task.Run(() => AcceptLoop(token), token);
                    Task.Run(() => StandaloneCaptureLoop(token), token);

                    Logger.WriteLine($"[PhoneSyncServer] Started on port {_port}");
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Logger.WriteLine($"[PhoneSyncServer] Failed to start on port {_port}: {ex.Message}");
                    Stop();
                    return false;
                }
            }
        }

        public static void Stop()
        {
            lock (_lock)
            {
                if (!_running && _listener == null) return;
                _running = false;
                try { _cts?.Cancel(); } catch { }
                try { _listener?.Stop(); } catch { }
                try { _cts?.Dispose(); } catch { }
                _listener = null;
                _cts = null;
                Volatile.Write(ref _connectedClients, 0);
                Logger.WriteLine("[PhoneSyncServer] Stopped.");
            }
        }

        public static List<string> GetAvailableUrls()
        {
            var urls = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                        string url = $"http://{ip}:{_port}";
                        if (!urls.Contains(url)) urls.Add(url);
                    }
                }
            }
            catch { }

            urls.Sort((a, b) =>
            {
                bool aUsb = a.Contains("10.121.");
                bool bUsb = b.Contains("10.121.");
                if (aUsb != bUsb) return aUsb ? -1 : 1;
                return string.CompareOrdinal(a, b);
            });

            if (urls.Count == 0)
                urls.Add($"http://localhost:{_port}");

            return urls;
        }

        private static async Task StandaloneCaptureLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _running)
            {
                try
                {
                    // If TufLightingEngine isn't streaming screen colors right now, capture for phone sync directly
                    bool staleExternal = !_externalFeedActive || (Environment.TickCount64 - _lastExternalUpdateTicks) > 250;
                    if (staleExternal && ConnectedClients > 0)
                    {
                        Color col = ScreenSyncEngine.CaptureFrame(preferAverageMode: false, out _);
                        Volatile.Write(ref _currentHex, $"#{col.R:x2}{col.G:x2}{col.B:x2}");
                    }

                    int delayMs = Math.Clamp(1000 / ScreenSyncEngine.TargetFps, 16, 100);
                    await Task.Delay(delayMs, token);
                }
                catch (OperationCanceledException) { break; }
                catch { await Task.Delay(50, token); }
            }
        }

        private static async Task AcceptLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _running && _listener != null)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(token);
                    _ = Task.Run(() => HandleClient(client, token), token);
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                catch { await Task.Delay(50, token); }
            }
        }

        private static async Task HandleClient(TcpClient client, CancellationToken token)
        {
            using (client)
            {
                client.NoDelay = true;
                using var stream = client.GetStream();

                // Read HTTP request line safely with bounded buffer
                byte[] buf = new byte[2048];
                int read = 0;
                try
                {
                    using var readCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                    readCts.CancelAfter(3000);
                    read = await stream.ReadAsync(buf, 0, buf.Length, readCts.Token);
                }
                catch
                {
                    return;
                }

                if (read <= 0) return;

                string reqText = Encoding.ASCII.GetString(buf, 0, read);
                int lineEnd = reqText.IndexOf('\n');
                string firstLine = (lineEnd > 0 ? reqText[..lineEnd] : reqText).Trim();
                string[] parts = firstLine.Split(' ');
                string method = parts.Length > 0 ? parts[0] : "";
                string path = parts.Length > 1 ? parts[1].Split('?')[0] : "/";

                if (!method.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponse(stream, "405 Method Not Allowed", "text/plain", "Method Not Allowed", token);
                    return;
                }

                if (path == "/" || path == "/index.html")
                {
                    await WriteResponse(stream, "200 OK", "text/html; charset=utf-8", HtmlPage, token);
                    return;
                }

                if (path == "/stream")
                {
                    await StreamSse(stream, token);
                    return;
                }

                await WriteResponse(stream, "404 Not Found", "text/plain", "Not Found", token);
            }
        }

        private static async Task WriteResponse(NetworkStream stream, string status, string contentType, string body, CancellationToken token)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            string header =
                $"HTTP/1.1 {status}\r\n" +
                $"Content-Type: {contentType}\r\n" +
                $"Content-Length: {bodyBytes.Length}\r\n" +
                "Cache-Control: no-store\r\n" +
                "Connection: close\r\n\r\n";

            byte[] headerBytes = Encoding.ASCII.GetBytes(header);
            await stream.WriteAsync(headerBytes, token);
            await stream.WriteAsync(bodyBytes, token);
            await stream.FlushAsync(token);
        }

        private static async Task StreamSse(NetworkStream stream, CancellationToken token)
        {
            string header =
                "HTTP/1.1 200 OK\r\n" +
                "Content-Type: text/event-stream; charset=utf-8\r\n" +
                "Cache-Control: no-cache, no-store\r\n" +
                "Connection: keep-alive\r\n" +
                "Access-Control-Allow-Origin: *\r\n\r\n";

            byte[] headerBytes = Encoding.ASCII.GetBytes(header);
            await stream.WriteAsync(headerBytes, token);
            await stream.FlushAsync(token);

            Interlocked.Increment(ref _connectedClients);
            try
            {
                string lastSent = string.Empty;
                while (!token.IsCancellationRequested && _running)
                {
                    string hex = Volatile.Read(ref _currentHex);
                    if (hex != lastSent)
                    {
                        byte[] payload = Encoding.ASCII.GetBytes($"data: {hex}\n\n");
                        await stream.WriteAsync(payload, token);
                        await stream.FlushAsync(token);
                        lastSent = hex;
                    }
                    await Task.Delay(18, token);
                }
            }
            catch { }
            finally
            {
                Interlocked.Decrement(ref _connectedClients);
            }
        }

        private const string HtmlPage = """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>G-Helper Ambilight Sync</title>
    <style>
        body {
            margin: 0;
            padding: 0;
            width: 100vw;
            height: 100vh;
            background-color: #000000;
            transition: background-color 0.16s ease-out;
            display: flex;
            justify-content: center;
            align-items: center;
            overflow: hidden;
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Arial, sans-serif;
        }
        #controls {
            text-align: center;
            z-index: 10;
        }
        button {
            padding: 15px 30px;
            font-size: 1.15rem;
            background: rgba(255, 255, 255, 0.12);
            color: white;
            border: 1px solid rgba(255, 255, 255, 0.35);
            border-radius: 10px;
            cursor: pointer;
            backdrop-filter: blur(10px);
            transition: all 0.25s ease;
        }
        button:hover {
            background: rgba(255, 255, 255, 0.22);
            transform: scale(1.04);
        }
        .hidden {
            opacity: 0;
            pointer-events: none;
            transition: opacity 0.4s ease;
        }
    </style>
</head>
<body>
    <div id="controls">
        <button id="fullscreen-btn">Start Ambient Sync (Full Screen)</button>
    </div>
    <video id="nosleep-video" playsinline muted loop
        style="opacity: 0; pointer-events: none; position: absolute; width: 1px; height: 1px;">
        <source src="data:video/mp4;base64,AAAAHGZ0eXBNNEVAAAAAAAEAAQAAAAAAAAAAAAAAFgAAAAAAADwAAAB4AAAABAAAAAEAAAAAAA=="
            type="video/mp4">
    </video>
    <script>
        const btn = document.getElementById('fullscreen-btn');
        const controls = document.getElementById('controls');
        const video = document.getElementById('nosleep-video');
        let wakeLock = null;

        async function requestWakeLock() {
            try {
                if ('wakeLock' in navigator) {
                    wakeLock = await navigator.wakeLock.request('screen');
                }
            } catch (err) { }
        }

        document.addEventListener('visibilitychange', async () => {
            if (wakeLock !== null && document.visibilityState === 'visible') {
                await requestWakeLock();
            }
        });

        btn.addEventListener('click', async () => {
            if (document.documentElement.requestFullscreen) {
                document.documentElement.requestFullscreen().catch(() => {});
            }
            controls.classList.add('hidden');
            await requestWakeLock();
            try { video.play().catch(() => {}); } catch (e) { }
        });

        const evtSource = new EventSource('/stream');
        evtSource.onmessage = function (event) {
            document.body.style.backgroundColor = event.data;
        };

        document.body.addEventListener('click', (e) => {
            if (e.target !== btn) {
                controls.classList.toggle('hidden');
            }
        });
    </script>
</body>
</html>
""";
    }
}
