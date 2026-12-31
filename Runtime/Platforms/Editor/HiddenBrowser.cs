using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>A browser of the computer without a window, as a phone's browser: it draws pages into pictures and takes touches, over the DevTools protocol of Chromium browsers.<br/>
    /// It has a new, empty profile each time, so it knows none of the person's sign-ins.</summary>
    internal sealed class HiddenBrowser : IDisposable {
        private const string Profiles = "Library/RiseOnPlatformBrowser";
        private const string Owner = "riseon-process";
        private const float StartLimit = 10;

        private readonly CancellationTokenSource lifetime = new();
        private readonly ClientWebSocket socket = new();
        private readonly BlockingCollection<string> outgoing = new();
        private readonly string profile = Path.GetFullPath($"{Profiles}/{Guid.NewGuid():N}");
        private Process process;
        private byte[] frame;
        private int last;
        private int metricsId;

        /// <summary>The address the page is at now, after redirects and links.</summary>
        internal string Url { get; private set; }
        internal bool CanGoBack { get; private set; }
        /// <summary>True when the browser did not start or stopped answering.</summary>
        internal bool Failed { get; private set; }

        internal HiddenBrowser(string url, Vector2Int size, bool dark) {
            Url = url;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            EditorApplication.quitting += Dispose;
            Resize(size);
            SetDark(dark);
            Task.Run(() => RunAsync(url));
        }

        /// <summary>The newest picture of the page, once.</summary>
        internal bool TryTakeFrame(out byte[] jpeg) {
            jpeg = Interlocked.Exchange(ref frame, null);
            return jpeg != null;
        }

        internal void Resize(Vector2Int size) {
            lock (lifetime) {
                Send("Page.stopScreencast");
                metricsId = Send("Emulation.setDeviceMetricsOverride", $"\"width\":{size.x},\"height\":{size.y},\"deviceScaleFactor\":0,\"mobile\":true");
            }
        }

        internal void SetDark(bool dark) => Send("Emulation.setEmulatedMedia", $"\"features\":[{{\"name\":\"prefers-color-scheme\",\"value\":\"{(dark ? "dark" : "light")}\"}}]");
        internal void Reload() => Send("Page.reload");
        internal void GoBack() => Send("Runtime.evaluate", "\"expression\":\"history.back()\"");

        /// <param name="type">touchStart, touchMove or touchEnd.</param>
        internal void Touch(string type, Vector2 at) => Send("Input.dispatchTouchEvent", $"\"type\":\"{type}\",\"touchPoints\":[{(type == "touchEnd" ? "" : $"{{{Point(at)}}}")}]");
        internal void Scroll(Vector2 at, Vector2 delta) => Send("Input.dispatchMouseEvent", FormattableString.Invariant($"\"type\":\"mouseWheel\",{Point(at)},\"deltaX\":{delta.x},\"deltaY\":{delta.y}"));
        internal void Type(char character) => Send("Input.insertText", $"\"text\":{Quote(character.ToString())}");

        /// <param name="key">A name of the web's KeyboardEvent.key.</param>
        internal void Press(string key, int code) {
            var text = key == "Enter" ? ",\"text\":\"\\r\"" : "";
            Send("Input.dispatchKeyEvent", $"\"type\":\"keyDown\",\"key\":\"{key}\",\"windowsVirtualKeyCode\":{code}{text}");
            Send("Input.dispatchKeyEvent", $"\"type\":\"keyUp\",\"key\":\"{key}\",\"windowsVirtualKeyCode\":{code}");
        }

        public void Dispose() {
            if (lifetime.IsCancellationRequested) return;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            EditorApplication.quitting -= Dispose;
            lifetime.Cancel();
            Stop();
        }

        private static string Point(Vector2 at) => FormattableString.Invariant($"\"x\":{at.x},\"y\":{at.y}");
        private static string Quote(string text) => $"\"{HttpUtility.JavaScriptStringEncode(text)}\"";

        private int Send(string method, string parameters = "") {
            if (lifetime.IsCancellationRequested) return 0;
            var id = Interlocked.Increment(ref last);
            outgoing.Add($"{{\"id\":{id},\"method\":\"{method}\",\"params\":{{{parameters}}}}}");
            return id;
        }

        private async Task RunAsync(string url) {
            var token = lifetime.Token;
            try {
                await socket.ConnectAsync(new Uri(await StartAnyAsync(token)), token);
                Send("Page.enable");
                Send("Emulation.setTouchEmulationEnabled", "\"enabled\":true");
                Send("Page.navigate", $"\"url\":{Quote(url)}");
                _ = Task.Run(() => WriteAsync(token), token);
                await ReadAsync(token);
                Failed = !token.IsCancellationRequested;
            } catch (Exception error) when (!token.IsCancellationRequested) {
                Failed = true;
                Debug.LogWarning($"The Editor could not show {url} in the Game view: {error.Message}");
            } catch {
                // Closed by the player.
            }
        }

        private async Task<string> StartAnyAsync(CancellationToken token) {
            for (var i = 0;; i++) {
                try {
                    return await StartAsync(ComputerBrowser.Installed[i], token);
                } catch (Exception error) when (i + 1 < ComputerBrowser.Installed.Count && !token.IsCancellationRequested && error is TimeoutException or System.ComponentModel.Win32Exception) {
                    // This one does not run without a window; the next may.
                    End();
                }
            }
        }

        private async Task<string> StartAsync(string executable, CancellationToken token) {
            Directory.CreateDirectory(profile);
            lock (lifetime) {
                token.ThrowIfCancellationRequested();
                process = Process.Start(new ProcessStartInfo(executable
                  , $"--headless=new --remote-debugging-port=0 --user-data-dir=\"{profile}\" --force-device-scale-factor=2 --no-first-run --no-default-browser-check --disable-extensions --block-new-web-contents --mute-audio about:blank") {
                    UseShellExecute = false, CreateNoWindow = true
                });
            }
            File.WriteAllText(Path.Combine(profile, Owner), $"{process.Id} {process.StartTime.Ticks}");

            using var http = new HttpClient();
            var watch = Stopwatch.StartNew();
            while (true) {
                try {
                    // The browser writes the port it chose here once it listens.
                    var port = File.ReadAllLines(Path.Combine(profile, "DevToolsActivePort"))[0];
                    var tabs = JsonUtility.FromJson<Tabs>($"{{\"items\":{await http.GetStringAsync($"http://127.0.0.1:{port}/json/list")}}}").items;
                    if (tabs.FirstOrDefault(tab => tab.type == "page") is { } page) return page.webSocketDebuggerUrl;
                } catch (Exception error) when (error is IOException or IndexOutOfRangeException or HttpRequestException) {
                    // Still starting.
                }
                if (watch.Elapsed.TotalSeconds > StartLimit) throw new TimeoutException($"{Path.GetFileName(executable)} did not start.");
                await Task.Delay(50, token);
            }
        }

        private async Task WriteAsync(CancellationToken token) {
            try {
                foreach (var message in outgoing.GetConsumingEnumerable(token)) {
                    await socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, token);
                }
            } catch (Exception error) when (error is OperationCanceledException or WebSocketException or ObjectDisposedException) {
                // The reader reports a lost browser.
            }
        }

        private async Task ReadAsync(CancellationToken token) {
            var buffer = new byte[1 << 16];
            using var message = new MemoryStream();
            while (socket.State is WebSocketState.Open) {
                var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                message.Write(buffer, 0, part.Count);
                if (!part.EndOfMessage) continue;
                Handle(JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int) message.Length)));
                message.SetLength(0);
            }
        }

        private void Handle(Message message) {
            lock (lifetime) {
                if (metricsId != 0 && message.id == metricsId) {
                    metricsId = 0;
                    if (message.error is { code: not 0 }) throw new InvalidOperationException(message.error.message);
                    Send("Page.startScreencast", "\"format\":\"jpeg\",\"quality\":85");
                }
            }
            switch (message.method) {
                case "Page.screencastFrame":
                    Interlocked.Exchange(ref frame, Convert.FromBase64String(message.@params.data));
                    Send("Page.screencastFrameAck", $"\"sessionId\":{message.@params.sessionId}");
                    break;
                case "Page.windowOpen":
                    // A page over the game has no second window, so the link opens in this one.
                    Send("Page.navigate", $"\"url\":{Quote(message.@params.url)}");
                    break;
                case "Page.frameNavigated":
                case "Page.navigatedWithinDocument":
                    Send("Page.getNavigationHistory");
                    break;
                case null or "" when message.result?.entries is { Length: > 0 } entries:
                    // The first entry is the blank page the browser starts with.
                    CanGoBack = message.result.currentIndex > 1;
                    if (message.result.currentIndex > 0) Url = entries[message.result.currentIndex].url;
                    break;
            }
        }

        private void Stop() {
            End();
            socket.Dispose();
            // The browser's last files come free a moment after it ends.
            Task.Run(async () => {
                for (var i = 0; i < 20 && Directory.Exists(profile); i++) {
                    try {
                        Directory.Delete(profile, true);
                    } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                        await Task.Delay(250);
                    }
                }
            });
        }

        private void End() {
            lock (lifetime) {
                if (process is { HasExited: false }) process.Kill();
            }
        }

        // An Editor that crashed leaves its browser running.
        [InitializeOnLoadMethod]
        private static void CleanUp() {
            if (!Directory.Exists(Profiles)) return;
            foreach (var folder in Directory.GetDirectories(Profiles)) {
                try {
                    var owner = Path.Combine(folder, Owner);
                    if (File.Exists(owner)) {
                        var parts = File.ReadAllText(owner).Split(' ');
                        using var left = Process.GetProcesses().FirstOrDefault(other => other.Id.ToString() == parts[0]);
                        // The system reuses numbers, so the start time has to match too.
                        if (left != null && left.StartTime.Ticks.ToString() == parts[1]) {
                            left.Kill();
                            left.WaitForExit(2000);
                        }
                    }
                    Directory.Delete(folder, true);
                } catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException) {
                    // Tried again the next time.
                }
            }
        }

#pragma warning disable 0649
        [Serializable]
        private sealed class Tabs { public Tab[] items; }

        [Serializable]
        private sealed class Tab {
            public string type;
            public string webSocketDebuggerUrl;
        }

        [Serializable]
        private sealed class Message {
            public int id;
            public ProtocolError error;
            public string method;
            public Parameters @params;
            public History result;
        }

        [Serializable]
        private sealed class ProtocolError { public int code; public string message; }

        [Serializable]
        private sealed class Parameters {
            public string data;
            public string url;
            public int sessionId;
        }

        [Serializable]
        private sealed class History {
            public int currentIndex;
            public Entry[] entries;
        }

        [Serializable]
        private sealed class Entry { public string url; }
#pragma warning restore 0649
    }
}