using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RiseOn.Platform.Editor {
    /// <summary>What an Android build reminds of. The settings page and the CLI show the same list.</summary>
    internal sealed class PlatformChecks : IPreprocessBuildWithReport {
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform is not BuildTarget.Android || InlineInstall.IsConfirmed) return;

            if (IsBuildPressed()) InlineInstallReminder.Ask();
            foreach (var issue in Issues()) Debug.LogWarning($"Platform: {issue.Message} From the CLI, confirm it with platform.inline-install.confirm {{\"on\":true}}. {InlineInstall.ConsoleUrl}");
        }

        // Only Unity's own Build buttons and menus come through this class. A window in any other build, such as one that the CLI or CI runs, would wait for a person who is not there.
        private static bool IsBuildPressed() =>
            !Application.isBatchMode && new StackTrace(false).GetFrames().Any(frame => frame.GetMethod()?.DeclaringType?.FullName?.StartsWith("UnityEditor.BuildPlayerWindow") is true);

        internal static IEnumerable<SettingsIssue> Issues() {
            if (InlineInstall.IsConfirmed) yield break;

            var message = $"Turn on Inline install for {InlineInstall.Game} in the Play Console, then tick it in Project Settings > RiseOn > Platform. While it is off, the game's Google Play page does not open right over the game.";
            yield return new SettingsIssue(BuildTarget.Android, false, message, "Open the Play Console", InlineInstall.OpenConsole).WithIdentity("inline-install.unconfirmed", "inline-install", message);
        }
    }
}