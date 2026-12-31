using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>Stands in for the device in Play mode. Batch mode has nobody to close a page, so pages count as closed at once.</summary>
    internal sealed class PlatformEditor : IPlatform {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install() { PlatformSdk.Install(new PlatformEditor()); }

        public bool IsIOS => PlatformLook.Current.IsIOS;
        public bool IsDark => EditorGUIUtility.isProSkin;

        public UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token) => new AlertStandIn(alert).AskAsync(token);

        public async UniTask<string> OpenWebPageAsync(string url) {
            if (!Application.isBatchMode) {
                var view = ComputerBrowser.Installed.Count > 0 ? new WebPageView(url) : null;
                await new WebPageStandIn(url, view).OpenAsync();
            }
            return null;
        }

        public async UniTask<string> OpenStorePageAsync() {
            if (!Application.isBatchMode) await new StorePageStandIn().ShowAsync();
            return null;
        }

        // The computer's browser or settings open beside the Editor, so the player never leaves the game.
        public UniTask LeaveAsync(Action open) {
            open();
            return UniTask.CompletedTask;
        }

        // As on the device: iOS only closes the app.
        public void Restart(string reopen) {
            if (!IsIOS) EditorApplication.playModeStateChanged += PlayAgain;
            EditorApplication.ExitPlaymode();

            static void PlayAgain(PlayModeStateChange state) {
                if (state is not PlayModeStateChange.EnteredEditMode) return;
                EditorApplication.playModeStateChanged -= PlayAgain;
                EditorApplication.EnterPlaymode();
            }
        }

        public void ObservePlayer(Action<bool, long> changed) { }
    }
}