using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>
    /// The game's page in the App Store's sheet over the game, or in Google Play's sheet over its own home screen.<br/>
    /// Closing Google Play's sheet leaves the player on that home screen, and Back from there returns to the game.
    /// </summary>
    internal sealed class StorePageStandIn : PlatformStandIn {
        private int stars;
        private bool atHome;

        protected override Place Position => atHome ? Place.Full : Place.Sheet;
        // The game does not show behind Google Play's sheet.
        protected override float Dim => Look.IsIOS ? base.Dim : 1;

        protected override void Back() {
            if (Look.IsIOS || atHome) {
                Close();
                return;
            }
            atHome = true;
            Redraw();
        }

        protected override VisualElement Draw() {
            if (atHome) return Home();
            var ios  = Look.IsIOS;
            var page = Column(ios ? Done() : Column(Bar()), Head(), Line(Look.Rule), Rate());
            Pad(page, ios ? 20 : 24, ios ? 8 : 24);
            page.style.flexGrow = 1;
            if (ios) return page;
            var scroll = ScrollContent();
            scroll.style.flexGrow = scroll.style.flexShrink = 1;
            scroll.Add(page);
            return scroll;

            VisualElement Home() {
                var home = Column(Row(IconAction(new StandInIcon(StandInIcon.Mark.Back, 22, Look.Ink), Back), new StandInIcon(StandInIcon.Mark.GooglePlay, 24)), Line(Look.Rule), Title("Google Play's home screen"), Body("The player presses Back again to return to the game."));
                Pad(home, 20, 8);
                home[2].style.marginTop = 20;
                home[3].style.marginTop = 8;
                return home;
            }

            VisualElement Done() {
                var done = Button("Done", 17, Look.Accent, Color.clear, 44, 0, Close);
                done.style.alignSelf = Align.FlexStart;
                return done;
            }

            VisualElement Bar() {
                var bar = Row(new StandInIcon(StandInIcon.Mark.GooglePlay, 24), Label("Google Play"), IconAction(new StandInIcon(StandInIcon.Mark.Close, 18, Look.Ink), Back));
                bar[1].style.marginLeft = 8;
                bar[1].style.flexGrow   = 1;
                return bar;
            }

            VisualElement Head() {
                var get   = ios ? Button("Open", 15, Look.OnAccent, Look.Accent, 36, 18, Close) : ActionButton("Open", PlatformDialogStyle.ButtonRole.Main, Close);
                var names = Column(ios ? Text(PlayerSettings.productName, 20, Look.Ink, true) : Title(PlayerSettings.productName), ios ? Text(PlayerSettings.companyName, 14, Look.Muted) : Body(PlayerSettings.companyName), get);
                if (!ios) names[1].style.marginTop = 16;
                names.style.marginLeft   = 16;
                names.style.flexShrink   = 1;
                get.style.marginTop      = 10;
                get.style.alignSelf      = Align.FlexStart;
                Pad(get, 24, 0);
                var head = Row(GameIcon(ios ? 110 : 84, ios ? 25 : 18), names);
                head.style.alignItems   = Align.FlexStart;
                head.style.marginTop    = 12;
                head.style.marginBottom = 20;
                return head;
            }

            VisualElement Rate() {
                var row = Row();
                for (var i = 1; i <= 5; i++) {
                    var star = i;
                    row.Add(IconAction(new StandInIcon(star <= stars ? StandInIcon.Mark.FilledStar : StandInIcon.Mark.Star, 28, star <= stars || ios ? Look.Accent : Look.Muted), () => {
                        stars = star;
                        Redraw();
                    }, 52));
                }
                var write = ios ? Button("Write a Review", 15, Look.Accent, Color.clear, 44, 0, () => { }) : ActionButton("Write a review", PlatformDialogStyle.ButtonRole.Other, () => { });
                write.style.alignSelf = Align.FlexStart;
                var rate = Column(ios ? Text("Ratings & Reviews", 20, Look.Ink, true) : Title("Rate this app"), ios ? Text("Tap to Rate", 15, Look.Muted) : Body("Tell others what you think"), row, write);
                if (!ios) rate[1].style.marginTop = 16;
                rate.style.marginTop = 20;
                row.style.marginLeft = -10;
                return rate;
            }
        }
    }
}