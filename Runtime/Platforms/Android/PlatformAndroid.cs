using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.Scripting;

namespace RiseOn.Platform.Platforms.Android {
    /// <summary>Android's dialogs, Custom Tabs and Google Play, through this package's own Java bridge.</summary>
    internal sealed class PlatformAndroid : IPlatform {
        private const string BridgeClass     = "com.riseon.platform.PlatformBridge";
        private const string VisibilityClass = "com.riseon.platform.PlayerVisibility";

        private int lastAlert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install() {
            if (Application.platform is RuntimePlatform.Android) {
                PlatformSdk.Install(new PlatformAndroid());
                PlatformSdk.ReadColors = ReadColors;
            }
        }

        private static PlatformColors ReadColors() {
            using var bridge = new AndroidJavaClass(BridgeClass);
            return new PlatformColors(bridge.CallStatic<int[]>("colors", AndroidApplication.currentActivity, PlatformColors.Default(false, false).ToArray(), PlatformColors.Default(false, true).ToArray()));
        }

        public bool IsIOS => false;

        public bool IsDark {
            get {
                using var bridge = new AndroidJavaClass(BridgeClass);
                return bridge.CallStatic<bool>("isDark", AndroidApplication.currentActivity);
            }
        }

        public async UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token) {
            var id     = ++lastAlert;
            var chosen = new UniTaskCompletionSource<(int Value, string Error)>();
            using var cancel = token.Register(() => {
                if (chosen.TrySetCanceled(token)) Call("dismissAlert", id);
            });
            Call("showAlert", id, alert.Title, alert.Message, alert.Actions.Select(action => action.Label).ToArray(), alert.Actions.Select(action => (int) action.Style).ToArray()
               , alert.Actions.Select(action => action.Enabled).ToArray(), alert.IsList ? null : alert.AndroidOrder, PlatformColors.Default(false, false).ToArray(), PlatformColors.Default(false, true).ToArray(), new Listener(chosen));
            var (value, _) = await chosen.Task;
            await UniTask.SwitchToMainThread();
            return value;
        }

        public UniTask<string> OpenWebPageAsync(string url) => Open(done => Call("openWebPage", url, done));
        public UniTask<string> OpenStorePageAsync() => Open(done => Call("openStorePage", done));

        public UniTask LeaveAsync(Action open) => Open(done => {
            Call("watchTrip", done);
            open();
        });

        public void Restart(string reopen) {
            PlayerPrefs.Save();
            Call("restart");
        }

        public void ObservePlayer(Action<bool, long> changed) {
            using var visibility = new AndroidJavaClass(VisibilityClass);
            visibility.CallStatic("install", AndroidApplication.currentActivity, new VisibilityListener(changed));
        }

        private static async UniTask<string> Open(Action<Listener> open) {
            var done = new UniTaskCompletionSource<(int Value, string Error)>();
            open(new Listener(done));
            return (await done.Task).Error;
        }

        private static void Call(string method, params object[] arguments) {
            using var bridge = new AndroidJavaClass(BridgeClass);
            bridge.CallStatic(method, arguments.Prepend(AndroidApplication.currentActivity).ToArray());
        }

        // Java calls both listeners by name.
        [Preserve]
        private sealed class Listener : AndroidJavaProxy {
            private readonly UniTaskCompletionSource<(int Value, string Error)> done;

            public Listener(UniTaskCompletionSource<(int Value, string Error)> done) : base(BridgeClass + "$Listener") { this.done = done; }

            [Preserve]
            public void onDone(int value, string error) { done.TrySetResult((value, error)); }
        }

        [Preserve]
        private sealed class VisibilityListener : AndroidJavaProxy {
            private readonly Action<bool, long> notify;

            public VisibilityListener(Action<bool, long> notify) : base(VisibilityClass + "$Listener") { this.notify = notify; }

            [Preserve]
            public void changed(bool away, long milliseconds) { notify(away, milliseconds); }
        }
    }
}