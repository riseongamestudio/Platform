using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Core;
using UnityEngine;

namespace RiseOn.Platform {
    /// <summary>What packs and games need from the device itself: its dialogs, pages over the game, and when the player leaves and returns.<br/>
    /// In the Editor, stand-ins look and answer as the build target does, in the Editor's light or dark theme.</summary>
    public static class PlatformSdk {
        private const int NoScreenRetry = 250;

        private static readonly object gate = new();
        private static Action<bool, long> observers;
        private static bool observing;
        private static UniTaskCompletionSource<Result<PlatformCode>> page;

        /// <summary>Null where the package has no platform.</summary>
        internal static IPlatform Installed { get; private set; }

        internal static void Install(IPlatform platform) { Installed = platform; }

        /// <summary>True on iOS, and in the Editor while its stand-ins look like iOS: for every build target but Android.</summary>
        public static bool IsIOS => Installed is { IsIOS: true };

        /// <summary>Whether the player's device uses its dark theme.</summary>
        public static bool IsDark => Installed is { IsDark: true };

        internal static Func<PlatformColors> ReadColors;
        private static Action<PlatformColors> colorsChanged;
        private static bool watchingColors;
        private static int colorGeneration;

        /// <summary>Wallpaper colors on Android; the platform defaults in the Editor and on iOS.</summary>
        public static PlatformColors Colors => ReadColors?.Invoke() ?? PlatformColors.Default(IsIOS, IsDark);

        /// <summary>Runs on Unity's main thread when colors or the light/dark appearance changes.</summary>
        public static event Action<PlatformColors> ColorsChanged {
            add {
                colorsChanged += value;
                if (!watchingColors) WatchColors().Forget();
            }
            remove { colorsChanged -= value; }
        }

        private static async UniTaskVoid WatchColors() {
            watchingColors = true;
            var generation = colorGeneration;
            var previous = Colors;
            var dark = IsDark;
            while (colorsChanged != null && generation == colorGeneration) {
                await UniTask.Delay(250, DelayType.Realtime);
                if (generation != colorGeneration) return;
                var current = Colors;
                if (previous.Equals(current) && dark == IsDark) continue;
                previous = current;
                dark = IsDark;
                var handlers = colorsChanged;
                if (handlers == null) continue;
                foreach (Action<PlatformColors> handler in handlers.GetInvocationList()) {
                    try { handler(current); }
                    catch (Exception error) { Debug.LogException(error); }
                }
            }
            watchingColors = false;
        }

        /// <summary>Shows the device's dialog at once, over anything already on the screen, and returns the index of the chosen action.<br/>
        /// Canceling the token closes the dialog. While the app has no screen to show it on, it waits for one.</summary>
        /// <exception cref="PlatformNotSupportedException">Not on Android, iOS or in the Editor.</exception>
        public static async UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token = default) {
            if (alert == null) throw new ArgumentNullException(nameof(alert));
            token.ThrowIfCancellationRequested();
            if (Installed == null) throw new PlatformNotSupportedException(Unsupported);

            while (true) {
                var chosen = await Installed.ShowAlertAsync(alert, token);
                if (chosen >= 0) return chosen;
                await UniTask.Delay(NoScreenRetry, DelayType.Realtime, cancellationToken: token);
            }
        }

        /// <summary>For a change the running game cannot follow, such as another player's save. Shows the device's dialog with a single button, so the player cannot go on without it.<br/>
        /// On Android the button starts the app again from the beginning. iOS lets no app do that, so there it closes the app and the player opens it again: choose the words by <see cref="IsIOS"/>.<br/>
        /// Never completes. The game still runs behind the dialog, so save the player's progress in <paramref name="beforeRestart"/>.</summary>
        /// <param name="beforeRestart">Runs once the player has pressed the button. The app restarts even when it throws.</param>
        /// <param name="reopen">On iOS, the words of a notification that comes right after and opens the app when tapped. Only players who already allowed notifications see it; nobody is asked. Null for none.</param>
        /// <exception cref="PlatformNotSupportedException">Not on Android, iOS or in the Editor.</exception>
        public static async UniTask RestartAppAsync(string title, string message, string button, Func<UniTask> beforeRestart = null, string reopen = null) {
            await ShowAlertAsync(new PlatformAlert(title, message, new[] { new PlatformAlertAction(button) }));
            if (beforeRestart != null) {
                try {
                    await beforeRestart();
                } catch (Exception error) {
                    Debug.LogException(error);
                }
                await UniTask.SwitchToMainThread();
            }
            Installed.Restart(string.IsNullOrWhiteSpace(reopen) ? null : reopen);
            await UniTask.Never(CancellationToken.None);
        }

        /// <summary>Shows a web page over the game, in the device's own browser, and completes when the player is back.<br/>
        /// Succeeds with <see cref="PlatformCode.Closed"/>. Canceling the token ends only this wait. While a page is open, a second call waits for that page.</summary>
        /// <param name="url">An http or https address.</param>
        public static UniTask<Result<PlatformCode>> OpenWebPageAsync(string url, CancellationToken token = default) {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp) {
                throw new ArgumentException($"\"{url}\" is not an http or https address.", nameof(url));
            }
            return OpenAsync(nameof(OpenWebPageAsync), platform => platform.OpenWebPageAsync(address.AbsoluteUri), token);
        }

        /// <summary>Opens the game's page in the App Store or Google Play, where the player can rate or update it, and completes when the player is back.<br/>
        /// Succeeds with <see cref="PlatformCode.Closed"/>. Canceling the token ends only this wait. While a page is open, a second call waits for that page.</summary>
        public static UniTask<Result<PlatformCode>> OpenStorePageAsync(CancellationToken token = default) =>
            OpenAsync(nameof(OpenStorePageAsync), platform => platform.OpenStorePageAsync(), token);

        /// <summary>For a screen that other code opens and that does not tell when it closed, such as <c>Application.OpenURL</c> to another app or the system settings.<br/>
        /// Calls <paramref name="open"/> and completes when the player is back, or after five seconds when they did not leave. Coming back shows no App Open ad.<br/>
        /// Canceling the token ends only this wait.</summary>
        public static UniTask LeaveAsync(Action open, CancellationToken token = default) {
            if (open == null) throw new ArgumentNullException(nameof(open));
            token.ThrowIfCancellationRequested();
            return Run(open).AttachExternalCancellation(token);

            static async UniTask Run(Action open) {
                if (Installed == null) {
                    open();
                    return;
                }
                using var leave = PlannedLeave.Begin();
                await Installed.LeaveAsync(open);
                await UniTask.SwitchToMainThread();
            }
        }

        /// <summary>Tells when the player really leaves the game for the home screen or another app, and when they return. Dispose the result to stop.<br/>
        /// A screen over the game is not a leave: a payment sheet, a permission prompt, a web page of this package. Unity's pause and focus cannot tell the two apart.<br/>
        /// The Editor reports nothing.</summary>
        /// <param name="changed">True for a leave, with the device's clock in milliseconds, which goes on while the device sleeps.
        /// It runs on the device's own thread, at that moment, even while Unity stands still.</param>
        public static IDisposable ObservePlayer(Action<bool, long> changed) {
            if (changed == null) throw new ArgumentNullException(nameof(changed));
            lock (gate) observers += changed;
            if (!observing) {
                observing = true;
                Installed?.ObservePlayer(Notify);
            }
            return new Subscription(changed);

            static void Notify(bool away, long milliseconds) {
                Action<bool, long> current;
                lock (gate) current = observers;
                if (current == null) return;
                foreach (var observer in current.GetInvocationList()) {
                    // The caller is native code, which an exception must not reach.
                    try {
                        ((Action<bool, long>) observer)(away, milliseconds);
                    } catch (Exception error) {
                        Debug.LogException(error);
                    }
                }
            }
        }

        private static string Unsupported => $"Only Android, iOS and the Editor have this, not {Application.platform}.";

        private static async UniTask<Result<PlatformCode>> OpenAsync(string operation, Func<IPlatform, UniTask<string>> open, CancellationToken token) {
            token.ThrowIfCancellationRequested();
            if (Installed == null) return Failure(operation, PlatformCode.Unsupported, Unsupported);
            // Kept, as a page that closes at once clears the field before this returns.
            var opened = page;
            if (opened == null) {
                opened = page = new UniTaskCompletionSource<Result<PlatformCode>>();
                Run(operation, open, opened).Forget();
            }
            return await opened.Task.AttachExternalCancellation(token);

            // Goes on when the caller stops waiting, as the page stays open.
            static async UniTaskVoid Run(string operation, Func<IPlatform, UniTask<string>> open, UniTaskCompletionSource<Result<PlatformCode>> done) {
                Result<PlatformCode> result;
                using (PlannedLeave.Begin()) {
                    try {
                        var error = await open(Installed);
                        result = error == null ? Result<PlatformCode>.Success(PlatformCode.Closed) : Failure(operation, PlatformCode.Unavailable, error);
                    } catch (Exception error) {
                        result = Failure(operation, PlatformCode.Unavailable, "The page could not open.", error);
                    }
                    await UniTask.SwitchToMainThread();
                }
                if (page == done) page = null;
                done.TrySetResult(result);
            }

            static Result<PlatformCode> Failure(string operation, PlatformCode code, string message, Exception error = null) =>
                Result<PlatformCode>.Failure(code, new ResultError(operation, message, exception: error));
        }

        private sealed class Subscription : IDisposable {
            private Action<bool, long> changed;

            internal Subscription(Action<bool, long> changed) { this.changed = changed; }

            public void Dispose() {
                lock (gate) observers -= changed;
                changed = null;
            }
        }

        // Static state outlives a play session when the Editor skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            observers = null;
            observing = false;
            page      = null;
            ++colorGeneration;
            colorsChanged = null;
            watchingColors = false;
        }
    }
}