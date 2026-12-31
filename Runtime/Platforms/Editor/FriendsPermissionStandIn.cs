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
        protected override float Width => Look.IsIOS ? 252 : 430;
        protected override float CornerRadius => Look.IsIOS ? 14 : 8;
        protected override float Dim => Look.IsIOS ? Look.IsDark ? .48f : .2f : .6f;
        protected override Color Background => !Look.IsIOS ? Color.white : Look.IsDark ? new Color(.14f, .14f, .15f, .94f) : PlatformLook.Clear(1, .76f, .5f);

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

        private VisualElement IOS() {
            var body = Column(Text(question.IOSTitle, 16.5f, Look.Ink, true), Text(question.IOSMessage, 13, Look.Ink));
            foreach (var text in body.Children()) text.style.unityTextAlign = TextAnchor.MiddleCenter;
            body[1].style.marginTop = 3;
            Pad(body, 16, 18);
            var rule = Look.IsDark ? new Color(1, 1, 1, .12f) : new Color(0, 0, 0, .1f);
            var deny = Choice(question.IOSDeny, false);
            var allow = Choice("Allow", true);
            var divider = Line(rule);
            divider.style.height = StyleKeyword.Auto;
            divider.style.width = 1;
            divider.style.alignSelf = Align.Stretch;
            var actions = Row(deny, divider, allow);
            return Column(body, Line(rule), actions);

            Button Choice(string label, bool allowed) {
                var button = Button(label, 17, Look.IsDark ? new Color32(0x0A, 0x84, 0xFF, 255) : new Color32(0x00, 0x7A, 0xFF, 255), Color.clear, 44, 0, () => Answer(allowed));
                button.style.unityFontStyleAndWeight = FontStyle.Normal;
                button.style.letterSpacing = 0;
                button.style.flexGrow = 1;
                button.style.flexBasis = 0;
                return button;
            }
        }

        private VisualElement Android() {
            var ink = new Color32(0x20, 0x21, 0x24, 255);
            var muted = new Color32(0x5F, 0x63, 0x68, 255);
            var avatar = Text(string.IsNullOrEmpty(question.PlayerName) ? "" : question.PlayerName[..1].ToUpperInvariant(), 16, Color.white);
            avatar.style.width = avatar.style.height = 24;
            avatar.style.unityTextAlign = TextAnchor.MiddleCenter;
            avatar.style.backgroundColor = new Color32(0x78, 0xE6, 0x92, 255);
            Round(avatar, 12, 12);
            var player = Text(question.PlayerName, 18, muted);
            player.style.marginLeft = 8;
            player.style.marginRight = 10;
            var chip = Row(avatar, player);
            chip.style.alignSelf = Align.Center;
            chip.style.marginTop = 24;
            Pad(chip, 4, 4);
            Border(chip, 1, new Color32(0xDA, 0xDC, 0xE0, 255));
            Round(chip, 18, 18);
            var title = Text(question.AndroidTitle, 28, ink);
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
                var top = new Color32(255, 255, 255, 0);
                var bottom = new Color32(255, 255, 255, 255);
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
            var rule = new Color32(0xDA, 0xDC, 0xE0, 255);
            var card = Column(viewport, Line(rule), allow, Line(rule), deny);
            card.RegisterCallback<GeometryChangedEvent>(_ => {
                if (card.panel != null) scroll.style.maxHeight = Mathf.Max(120, card.panel.visualTree.layout.height - 162);
                UpdateFade();
            });
            return card;

            void UpdateFade() {
                fade.style.display = scroll.verticalScroller.highValue - scroll.verticalScroller.value > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            Button Choice(string label, bool allowed) {
                var button = Button(label, 18, new Color32(0x00, 0x79, 0x5B, 255), Color.white, 48, 0, () => Answer(allowed));
                button.style.unityFontStyleAndWeight = FontStyle.Normal;
                button.style.letterSpacing = 0;
                return button;
            }
        }

        private void Answer(bool? allowed) {
            if (answer.TrySetResult(allowed)) Close();
        }
    }
}