using System.Threading;
using Cysharp.Threading.Tasks;
using RiseOn.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    internal sealed class FriendsPermissionStandIn : PlatformStandIn {
        private readonly PermissionQuestion question;
        private readonly UniTaskCompletionSource<bool?> answer = new();

        internal FriendsPermissionStandIn(PermissionQuestion question) { this.question = question; }

        protected override Place Position => Place.Center;
        protected override float Width => Look.IsIOS ? 320 : 430;
        protected override float CornerRadius => Look.IsIOS ? 36 : 8;
        protected override float Dim => AlertStandIn.DimOf(Look);
        protected override Color Background => !Look.IsIOS ? Color.white : AlertStandIn.CardOf(Look);

        internal async UniTask<bool?> AskAsync(CancellationToken token) {
            using var cancel = token.Register(() => {
                if (answer.TrySetCanceled(token)) Close();
            });
            var closed = ShowAsync();
            IEditorPauseHandler.Pause();
            try { await closed; }
            finally { IEditorPauseHandler.Resume(); }
            return await answer.Task;
        }

        protected override void Back() {
            if (!Look.IsIOS) Answer(null);
        }

        protected override VisualElement Draw() => Look.IsIOS ? IOS() : Android();

        private VisualElement IOS() => IOSPrompt(question.IOSTitle, question.IOSMessage, new[] {
            Button(question.IOSDeny, 17, Look.Ink, IOSPill, 48, 24, () => Answer(false)),
            Button("Allow", 17, Look.Ink, IOSPill, 48, 24, () => Answer(true))
        });

        private VisualElement Android() {
            var ink = (Color) new Color32(0x20, 0x21, 0x24, 255);
            var muted = (Color) new Color32(0x5F, 0x63, 0x68, 255);
            var avatar = Text(string.IsNullOrEmpty(question.PlayerName) ? "" : question.PlayerName[..1].ToUpperInvariant(), 16, Color.white);
            avatar.style.width = avatar.style.height = 24;
            avatar.style.unityTextAlign = TextAnchor.MiddleCenter;
            avatar.style.backgroundColor = (Color) new Color32(0x78, 0xE6, 0x92, 255);
            Round(avatar, 12, 12);
            var player = Text(question.PlayerName, 18, muted);
            player.style.marginLeft = 8;
            player.style.marginRight = 10;
            var chip = Row(avatar, player);
            chip.style.alignSelf = Align.Center;
            chip.style.marginTop = 24;
            Pad(chip, 4, 4);
            Border(chip, 1, (Color) new Color32(0xDA, 0xDC, 0xE0, 255));
            Round(chip, 18, 18);
            var title = Text(question.AndroidTitle, 28, ink);
            GoogleTypeface(title, true);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginTop = 28;
            var description = Text("View your gaming community list (people you follow who follow you back) and play this game with them. The game can see gamer names but not email addresses. Its use of this data must follow its privacy policy. You can change this choice in your gamer profile settings.", 18, muted);
            description.style.unityTextAlign = TextAnchor.MiddleCenter;
            description.style.marginTop = 24;
            var content = Column(chip, title, description);
            Pad(content, 36, 0);
            content.style.paddingBottom = 24;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.Add(content);
            var fade = new VisualElement { pickingMode = PickingMode.Ignore };
            fade.style.position = UnityEngine.UIElements.Position.Absolute;
            fade.style.left = fade.style.right = fade.style.bottom = 0;
            fade.style.height = 48;
            fade.generateVisualContent += context => {
                var mesh = context.Allocate(4, 6);
                var rect = fade.contentRect;
                var top = (Color) new Color32(255, 255, 255, 0);
                var bottom = (Color) new Color32(255, 255, 255, 255);
                mesh.SetNextVertex(new Vertex { position = new Vector3(0, 0, Vertex.nearZ), tint = top });
                mesh.SetNextVertex(new Vertex { position = new Vector3(rect.width, 0, Vertex.nearZ), tint = top });
                mesh.SetNextVertex(new Vertex { position = new Vector3(rect.width, rect.height, Vertex.nearZ), tint = bottom });
                mesh.SetNextVertex(new Vertex { position = new Vector3(0, rect.height, Vertex.nearZ), tint = bottom });
                foreach (var index in new ushort[] { 0, 1, 2, 2, 3, 0 }) mesh.SetNextIndex(index);
            };
            var viewport = Column(scroll, fade);
            scroll.verticalScroller.valueChanged += _ => UpdateFade();
            var allow = Choice("Allow", true);
            var deny = Choice("Deny", false);
            var rule = (Color) new Color32(0xDA, 0xDC, 0xE0, 255);
            var card = Column(viewport, Line(rule), allow, Line(rule), deny);
            GoogleTypeface(card);
            card.RegisterCallback<GeometryChangedEvent>(_ => {
                if (card.panel != null) scroll.style.maxHeight = Mathf.Max(120, card.panel.visualTree.layout.height - 162);
                UpdateFade();
            });
            return card;

            void UpdateFade() {
                fade.style.display = scroll.verticalScroller.highValue - scroll.verticalScroller.value > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Button Choice(string label, bool allowed) {
                var button = Button(label, 18, (Color) new Color32(0x00, 0x79, 0x5B, 255), Color.white, 48, 0, () => Answer(allowed));
                button.style.unityFontStyleAndWeight = FontStyle.Normal;
                button.style.letterSpacing = 0;
                GoogleTypeface(button, true);
                return button;
            }
        }

        private void Answer(bool? allowed) {
            if (answer.TrySetResult(allowed)) Close();
        }
    }
}