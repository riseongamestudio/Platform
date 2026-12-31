using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>Safari's page over the game, or an Android browser's Custom Tab, with the real page in it.<br/>
    /// Where the computer has no Chromium browser, it shows the address, with a button that opens it in the computer's browser.</summary>
    internal sealed class WebPageStandIn : PlatformStandIn {
        private readonly string url;
        private readonly WebPageView view;
        private Label host;
        private VisualElement back;

        internal WebPageStandIn(string url, WebPageView view) {
            this.url = url;
            this.view = view;
            if (view == null) return;
            view.Changed += () => {
                host.text = new Uri(view.Url).Host;
                if (back != null) back.style.opacity = view.CanGoBack ? 1 : .3f;
                if (view.Failed) Redraw();
            };
        }

        protected override Place Position => Place.Full;

        internal async UniTask OpenAsync() {
            try {
                await ShowAsync();
            } finally {
                view?.Dispose();
            }
        }

        protected override void Back() {
            // Android's Back goes through the pages first.
            if (Look.IsIOS || view == null || !view.GoBack()) Close();
        }

        protected override VisualElement Draw() {
            host = Look.IsIOS ? Text(new Uri(view?.Url ?? url).Host, 15, Look.Ink) : Label(new Uri(view?.Url ?? url).Host);
            host.style.marginLeft = 6;
            var close = IconAction(new StandInIcon(StandInIcon.Mark.Close, 18, Look.Ink), Close, 44);
            view?.SetDark(Look.IsDark);
            var body = view is { Failed: false } ? view : Address();
            var page = Look.IsIOS ? Safari() : CustomTab();
            page.style.flexGrow = 1;
            return page;

            VisualElement CustomTab() {
                var bar = Row(close, new StandInIcon(StandInIcon.Mark.Lock, 12, Look.Muted), host);
                Pad(bar, 8, 4);
                return Column(bar, Line(Look.Rule), body);
            }

            // Safari's buttons float over the page. Of its lower ones, those that mean something here.
            VisualElement Safari() {
                host.style.flexGrow       = 1;
                host.style.marginRight    = 50;
                host.style.unityTextAlign = TextAnchor.MiddleCenter;
                var bar = Row(Float(close), host);
                Pad(bar, 16, 6);
                if (body != view) return Column(bar, body);

                back = IconButton(new StandInIcon(StandInIcon.Mark.Back, 20, Look.Ink), () => view.GoBack());
                back.style.opacity = view.CanGoBack ? 1 : .3f;
                var lower = Row(Float(back), Float(IconButton(new StandInIcon(StandInIcon.Mark.Reload, 20, Look.Ink), view.Reload),
                    IconButton(new StandInIcon(StandInIcon.Mark.Compass, 20, Look.Ink), () => Application.OpenURL(view.Url))));
                lower.pickingMode          = PickingMode.Ignore;
                lower.style.justifyContent = Justify.SpaceBetween;
                lower.style.position       = UnityEngine.UIElements.Position.Absolute;
                lower.style.left           = lower.style.right = 24;
                lower.style.bottom         = 20;
                return Column(bar, body, lower);
            }

            VisualElement Float(params VisualElement[] buttons) {
                var group = Row(buttons);
                group.style.backgroundColor = Look.Page;
                Round(group, 23, 23);
                Border(group, 1, Look.Rule);
                return group;
            }

            VisualElement Address() {
                var address = Look.IsIOS ? Text(url, 15, Look.Muted) : Body(url);
                address.style.unityTextAlign = TextAnchor.MiddleCenter;
                var open = Look.IsIOS ? Button("Open in browser", 15, Look.Accent, Color.clear, 44, 22, () => Application.OpenURL(url), Look.Rule) : ActionButton("Open in browser", PlatformDialogStyle.ButtonRole.Main, () => Application.OpenURL(url));
                open.style.marginTop = 16;
                Pad(open, 20, 0);
                if (Look.IsIOS) {
                    var apple = Column(address, open);
                    Pad(apple, 24, 24);
                    apple.style.flexGrow = 1;
                    apple.style.alignItems = Align.Center;
                    apple.style.justifyContent = Justify.Center;
                    return apple;
                }
                var scroll = ScrollContent(address);
                scroll.style.width = Length.Percent(100);
                open.style.marginTop = 24;
                var body = Column(scroll, open);
                Pad(body, 24, 24);
                body.style.flexGrow = body.style.flexShrink = 1;
                body.style.alignItems = Align.Center;
                body.style.justifyContent = Justify.Center;
                return body;
            }
        }
    }
}