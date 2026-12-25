using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace RiseOn.Platform {
    internal interface IPlatform {
        bool IsIOS { get; }
        bool IsDark { get; }
        /// <summary>The chosen action, or -1 while there is no screen to show the alert on.</summary>
        UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token);
        /// <summary>Completes when the player is back: with null, or with why nothing opened.</summary>
        UniTask<string> OpenWebPageAsync(string url);
        /// <inheritdoc cref="OpenWebPageAsync"/>
        UniTask<string> OpenStorePageAsync();
        /// <summary>Starts watching, then calls <paramref name="open"/>. Completes when the player is back or did not leave.</summary>
        UniTask LeaveAsync(Action open);
        /// <summary>Ends the app, and opens it again where the device allows that.</summary>
        /// <param name="reopen">Where the device does not: the words of the notification that opens it. Null for none.</param>
        void Restart(string reopen);
        /// <summary>Called once, for the whole session.</summary>
        void ObservePlayer(Action<bool, long> changed);
    }
}