using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RiseOn.Platform.Editor {
    /// <summary>
    /// Whether a developer says that Google's Inline install is on for this game in the Play Console, as no API can tell.<br/>
    /// Kept in ProjectSettings by package name, so a game that starts as a copy of another one is reminded again.
    /// </summary>
    [FilePath("ProjectSettings/RiseOnPlatform.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class InlineInstall : ScriptableSingleton<InlineInstall> {
        /// <summary>Asks for the developer account and the game, then opens the tab that has the choice.</summary>
        internal const string ConsoleUrl = "https://play.google.com/console/developers/app/advanced-distribution?tab=inlineInstalls";

        [SerializeField] private List<string> confirmedGames = new();

        internal static string Game => PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);

        internal static bool IsConfirmed {
            get => instance.confirmedGames.Contains(Game);
            set {
                if (value == IsConfirmed) return;

                if (value) instance.confirmedGames.Add(Game);
                else instance.confirmedGames.Remove(Game);
                instance.Save(true);
            }
        }

        internal static void OpenConsole() { Application.OpenURL(ConsoleUrl); }
    }
}