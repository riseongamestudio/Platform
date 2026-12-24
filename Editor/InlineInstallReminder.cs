using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Editor {
    /// <summary>Asks about Inline install when a developer presses Build. The build goes on whatever they choose; closing the window skips this time.</summary>
    internal sealed class InlineInstallReminder : EditorWindow {
        private static readonly Vector2 size = new(480, 150);

        /// <summary>Returns once the developer has chosen.</summary>
        internal static void Ask() {
            var window = CreateInstance<InlineInstallReminder>();
            var main   = EditorGUIUtility.GetMainWindowPosition();
            window.titleContent = new GUIContent("Google Play over the game");
            window.minSize      = window.maxSize = size;
            window.position     = new Rect(main.center - size / 2, size);
            window.ShowModalUtility();
        }

        private void CreateGUI() {
            rootVisualElement.style.paddingLeft = rootVisualElement.style.paddingRight = rootVisualElement.style.paddingTop = rootVisualElement.style.paddingBottom = 12;

            var question = new Label($"Is Inline install on for {InlineInstall.Game} in the Play Console?");
            question.style.unityFontStyleAndWeight = FontStyle.Bold;
            question.style.whiteSpace              = WhiteSpace.Normal;
            question.style.marginBottom            = 6;
            rootVisualElement.Add(question);

            var reason = new Label("While it is off, the game's Google Play page does not open right over the game. Google lets no tool check it, so Android builds ask until you say that it is on.");
            reason.style.whiteSpace = WhiteSpace.Normal;
            reason.style.flexGrow   = 1;
            rootVisualElement.Add(reason);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            // Leaves the window open: the developer comes back to say that it is on.
            var open = new Button(InlineInstall.OpenConsole) { text = "Open Play Console" };
            open.style.marginRight = StyleKeyword.Auto;
            buttons.Add(open);
            buttons.Add(new Button(Close) { text = "Skip This Time" });
            buttons.Add(new Button(() => {
                InlineInstall.IsConfirmed = true;
                Close();
            }) { text = "It Is On" });
            rootVisualElement.Add(buttons);
        }
    }
}