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

        protected override Place Position => Look.IsIOS ? Place.Center : Place.Bottom;
        protected override float Width => Look.IsIOS ? 320 : 350;
        protected override float Dim => Look.IsIOS ? AlertStandIn.DimOf(Look) : .2f;
        protected override Color Background => Look.IsIOS ? AlertStandIn.CardOf(Look) : Color.clear;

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
            VisualElement icon = null;
            if (question.ShowsGameIcon) {
                icon = GameIcon(60, 14);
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
            }
            return IOSPrompt(question.IOSTitle, question.IOSMessage, new[] {
                Button(question.IOSDeny, 17, Look.Ink, IOSPill, 48, 24, () => Answer(false)),
                Button("Allow", 17, Look.Ink, IOSPill, 48, 24, () => Answer(true))
            }, icon: icon);
        }

        private VisualElement DrawAndroid() {
            var ink = Look.IsDark ? new Color(.82f, .82f, .82f) : new Color(.12f, .12f, .12f);
            var icon = new StandInIcon(question.AndroidIcon, 28, ink);
            var badge = Column(icon);
            badge.style.alignItems = Align.Center;
            badge.style.alignSelf = Align.Center;
            badge.style.width = badge.style.height = 32;
            badge.style.backgroundColor = Look.IsDark ? new Color(.26f, .26f, .26f) : new Color(.9f, .9f, .9f);
            Round(badge, 9, 9);
            var title = Text(question.AndroidTitle.Replace("<b>", "").Replace("</b>", ""), 21, ink, true);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginTop = 18;
            title.style.marginBottom = 32;
            var allow = Button("ALLOW", 20, Color.white, new Color(0, .48f, .87f), 52, 16, () => Answer(true));
            var deny = Button("DON’T ALLOW", 20, ink, Look.IsDark ? new Color(.27f, .27f, .27f) : new Color(.88f, .88f, .88f), 52, 16, () => Answer(false));
            deny.style.marginTop = 12;
            var card = Column(badge, title, allow, deny);
            Pad(card, 28, 28);
            card.style.backgroundColor = Look.IsDark ? new Color(.14f, .14f, .14f) : Color.white;
            card.style.marginLeft = card.style.marginRight = 12;
            card.style.marginBottom = 20;
            Round(card, 24, 24);
            return card;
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