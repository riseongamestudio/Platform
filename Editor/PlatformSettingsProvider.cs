using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Platform.Editor {
    /// <summary>Project Settings > RiseOn > Platform.</summary>
    internal static class PlatformSettingsProvider {
        private const string PagePath = "Project/RiseOn/Platform";

        [MenuItem("RiseOn/Platform", priority = 1000)]
        private static void Open() { SettingsService.OpenProjectSettings(PagePath); }

        [SettingsProvider]
        internal static SettingsProvider Create() {
            return new(PagePath, SettingsScope.Project) {
                guiHandler = _ => {
                    using var page = SettingsPage.Begin();
                    SettingsIssue.Draw(PlatformChecks.Issues());
                    EditorGUI.BeginChangeCheck();
                    var on = EditorGUILayout.Toggle(new GUIContent("Inline install is on", $"Tick it once you turned it on for {InlineInstall.Game} in the Play Console. Google lets no tool check it, so Android builds remind you until then."), InlineInstall.IsConfirmed);
                    if (EditorGUI.EndChangeCheck()) InlineInstall.IsConfirmed = on;
                }
              , keywords = new[] { "platform", "inline", "install", "Google Play", "store", "console" }
            };
        }
    }
}