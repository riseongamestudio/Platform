using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace RiseOn.Platform.Platforms.IOS {
    /// <summary>UIKit's alerts, Safari's page over the game and the App Store's.</summary>
    internal sealed class PlatformIOS : IPlatform {
        private delegate void Done(int request, int value, string error);
        private delegate void Visibility([MarshalAs(UnmanagedType.I1)] bool away, long milliseconds);

        private static readonly Dictionary<int, UniTaskCompletionSource<(int Value, string Error)>> requests = new();
        private static int last;
        private static Action<bool, long> notify;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install() {
            if (Application.platform is not RuntimePlatform.IPhonePlayer) return;
            PlatformSdk.Install(new PlatformIOS());
            ROPlatformClearReopen();
        }

        public bool IsIOS => true;
        public bool IsDark => ROPlatformIsDark();

        public async UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token) {
            var (id, chosen) = Begin();
            using var cancel = token.Register(() => {
                if (chosen.TrySetCanceled(token)) ROPlatformDismissAlert(id);
            });
            ROPlatformShowAlert(id, alert.Title, alert.Message, alert.Actions.Select(action => action.Label).ToArray(), alert.Actions.Select(action => (int) action.Style).ToArray()
                              , alert.Actions.Select(action => action.Enabled ? 1 : 0).ToArray(), alert.Actions.Count, OnDone);
            return (await chosen.Task).Value;
        }

        public UniTask<string> OpenWebPageAsync(string url) => Open(id => ROPlatformOpenWebPage(id, url, OnDone));
        public UniTask<string> OpenStorePageAsync() => Open(id => ROPlatformOpenStorePage(id, OnDone));

        public UniTask LeaveAsync(Action open) => Open(id => {
            ROPlatformWatchTrip(id, OnDone);
            open();
        });

        public void Restart(string reopen) {
            Run(reopen).Forget();

            static async UniTaskVoid Run(string reopen) {
                if (reopen != null) await Open(id => ROPlatformScheduleReopen(id, reopen, OnDone));
                Application.Quit();
            }
        }

        public void ObservePlayer(Action<bool, long> changed) {
            notify = changed;
            ROPlatformObservePlayer(OnVisibility);
        }

        private static async UniTask<string> Open(Action<int> open) {
            var (id, done) = Begin();
            open(id);
            return (await done.Task).Error;
        }

        private static (int Id, UniTaskCompletionSource<(int Value, string Error)> Done) Begin() {
            var done = new UniTaskCompletionSource<(int Value, string Error)>();
            requests[++last] = done;
            return (last, done);
        }

        [MonoPInvokeCallback(typeof(Done))]
        private static void OnDone(int request, int value, string error) {
            // What waits for the answer runs in Unity's loop, not inside UIKit's callback.
            UniTask.Post(() => {
                if (requests.Remove(request, out var done)) done.TrySetResult((value, error));
            });
        }

        [MonoPInvokeCallback(typeof(Visibility))]
        private static void OnVisibility(bool away, long milliseconds) { notify(away, milliseconds); }

        [DllImport("__Internal")]
        private static extern void ROPlatformShowAlert(int request, string title, string message, string[] labels, int[] styles, int[] enabled, int count, Done done);

        [DllImport("__Internal")]
        private static extern void ROPlatformDismissAlert(int request);

        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool ROPlatformIsDark();

        [DllImport("__Internal")]
        private static extern void ROPlatformScheduleReopen(int request, string text, Done done);

        [DllImport("__Internal")]
        private static extern void ROPlatformClearReopen();

        [DllImport("__Internal")]
        private static extern void ROPlatformOpenWebPage(int request, string url, Done done);

        [DllImport("__Internal")]
        private static extern void ROPlatformOpenStorePage(int request, Done done);

        [DllImport("__Internal")]
        private static extern void ROPlatformWatchTrip(int request, Done done);

        [DllImport("__Internal")]
        private static extern void ROPlatformObservePlayer(Visibility changed);
    }
}