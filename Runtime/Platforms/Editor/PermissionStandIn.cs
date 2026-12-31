using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>
    /// The system's question whether the game may do something, such as send notifications. The game stops behind it, as on a device.
    /// </summary>
    public sealed class PermissionStandIn : PlatformStandIn {
        private readonly PermissionQuestion question;
        private readonly UniTaskCompletionSource<bool?> answer = new();

        private PermissionStandIn(PermissionQuestion question) { this.question = question; }

        protected override Place Position => Place.Center;
        protected override float Width => Look.IsIOS ? 320 : 350;
        protected override float Dim => AlertStandIn.DimOf(Look);
        protected override Color Background => Look.IsIOS ? AlertStandIn.CardOf(Look) : Look.IsDark ? new Color32(0x3C, 0x40, 0x43, 255) : new Color32(0xEE, 0xED, 0xF4, 255);

        /// <returns>Null when the player leaves the question unanswered with Android's Back. iOS always wants an answer.</returns>
        public static async UniTask<bool?> AskAsync(PermissionQuestion question, CancellationToken token = default) {
            if (question.Screen is PermissionQuestion.Form.Friends) return await new FriendsPermissionStandIn(question).AskAsync(token);
            var screen = new PermissionStandIn(question);
            using var cancel = token.Register(() => {
                if (screen.answer.TrySetCanceled(token)) screen.Close();
            });
            var closed = screen.ShowAsync();
            IEditorPauseHandler.Pause();
            try {
                await closed;
            } finally {
                IEditorPauseHandler.Resume();
            }
            return await screen.answer.Task;
        }

        protected override void Back() {
            if (!Look.IsIOS) Answer(null);
        }

        protected override VisualElement Draw() => Look.IsIOS ? DrawIOS() : DrawAndroid();

        private VisualElement DrawIOS() {
            var card = new VisualElement();
            Pad(card, 16, 16);
            if (question.ShowsGameIcon) {
                var icon = GameIcon(60, 14);
                icon.style.marginLeft   = 10;
                icon.style.marginBottom = 14;
                // The hand that iOS puts on the icon.
                var badge = new VisualElement();
                badge.style.position        = UnityEngine.UIElements.Position.Absolute;
                badge.style.right           = badge.style.bottom = -5;
                badge.style.width           = badge.style.height = 28;
                badge.style.backgroundColor = (Color) new Color32(0x00, 0x88, 0xFF, 255);
                badge.style.alignItems      = Align.Center;
                badge.style.justifyContent  = Justify.Center;
                Round(badge, 8, 8);
                badge.Add(new StandInIcon(StandInIcon.Mark.Hand, 20, Color.white));
                icon.Add(badge);
                card.Add(icon);
            }
            card.Add(Text(question.IOSTitle, 17, Look.Ink, true));
            card.Add(Text(question.IOSMessage, 15, Look.Muted));
            foreach (var text in card.Children().OfType<Label>()) {
                text.style.marginLeft = text.style.marginRight = 14;
                text.style.marginTop  = 6;
            }

            var deny    = Choice(question.IOSDeny, false);
            var allow   = Choice("Allow", true);
            var actions = Row(deny, allow);
            actions.style.marginTop = 16;
            allow.style.marginLeft  = 8;
            foreach (var button in new[] { deny, allow }) {
                button.style.flexGrow  = 1;
                button.style.flexBasis = 0;
            }
            AlertStandIn.StackWhenCramped(actions, FlexDirection.Column);
            card.Add(actions);
            return card;

            Button Choice(string label, bool allowed) => Button(label, 17, Look.Ink, Look.Button, 48, 24, () => Answer(allowed));
        }

        private VisualElement DrawAndroid() {
            var icon = new StandInIcon(question.AndroidIcon, 28, Look.IsDark ? new Color32(0x94, 0xAA, 0xE4, 255) : new Color32(0x47, 0x5D, 0x92, 255));
            icon.style.alignSelf = Align.Center;
            // Unity spreads bold letters, which Android does not.
            var title = Text(question.AndroidTitle.Replace("<b>", "<b><cspace=-0.07em>").Replace("</b>", "</cspace></b>"), 19, Look.Ink);
            title.enableRichText          = true;
            title.style.unityTextAlign    = TextAnchor.MiddleCenter;
            title.style.marginTop         = 18;
            title.style.marginBottom      = 24;
            title.style.marginLeft        = title.style.marginRight = 16;
            var allow = Choice("Allow", 12, 4, true);
            var deny  = Choice("Don’t allow", 4, 12, false);
            deny.style.marginTop = 4;
            var card = Column(icon, title, allow, deny);
            Pad(card, 23, 24);
            return card;

            // The same light blue in both themes.
            Button Choice(string label, float top, float bottom, bool allowed) {
                var button = Button(label, 14, new Color32(0x1A, 0x1B, 0x20, 255), new Color32(0xD9, 0xE2, 0xFF, 255), 55, 0, () => Answer(allowed));
                Round(button, top, bottom);
                return button;
            }
        }

        private void Answer(bool? allowed) {
            if (answer.TrySetResult(allowed)) Close();
        }
    }

    /// <summary>The words of a system question. Each system has its own; the Editor asks in English.</summary>
    public sealed class PermissionQuestion {
        public enum Form { System, Friends }
        public Form Screen { get; set; }
        public string PlayerName { get; set; } = "";
        public string IOSTitle { get; set; } = "";
        public string IOSMessage { get; set; } = "";
        public string IOSDeny { get; set; } = "Don’t Allow";
        /// <summary>iOS shows the game's icon in some questions, such as the one about tracking.</summary>
        public bool ShowsGameIcon { get; set; }
        /// <summary>Android shows the game's name in bold, between &lt;b&gt; tags.</summary>
        public string AndroidTitle { get; set; } = "";
        public StandInIcon.Mark AndroidIcon { get; set; }
    }
}