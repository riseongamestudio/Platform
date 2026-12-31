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

        protected override Place Position => atHome ? Place.Full : Look.IsIOS ? Place.Sheet : Place.Bottom;
        protected override float SheetWidth => Look.IsIOS ? 0 : 650;
        protected override Color Background => Look.IsIOS ? Look.Page : Look.IsDark ? new Color(.07f, .07f, .07f) : Color.white;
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
            var details = new ScrollView(ScrollViewMode.Vertical);
            details.style.flexShrink = 1;
            details.Add(Head());
            details.Add(Line(Look.Rule));
            details.Add(Rate());
            var page = Column(ios ? Done() : Column(Bar()), details);
            if (!ios) {
                GoogleTypeface(page);
                page.RegisterCallback<GeometryChangedEvent>(_ => {
                    var size = page.panel.visualTree.layout.size;
                    page.style.maxHeight = size.y * (size.x > size.y ? .55f : .77f);
                });
            }
            Pad(page, 20, 8);
            page.style.flexGrow = 1;
            return page;

            VisualElement Home() {
                var home = Column(Row(IconButton(new StandInIcon(StandInIcon.Mark.Back, 22, Look.Ink), Back), new StandInIcon(StandInIcon.Mark.GooglePlay, 24)), Line(Look.Rule), Text("Google Play's home screen", 20, Look.Ink, true), Text("The player presses Back again to return to the game.", 15, Look.Muted));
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
                var bar = Row(new StandInIcon(StandInIcon.Mark.GooglePlay, 24), Text("Google Play", 18, Look.Muted), IconButton(new StandInIcon(StandInIcon.Mark.Close, 18, Look.Ink), Back));
                bar[1].style.marginLeft = 8;
                bar[1].style.flexGrow   = 1;
                return bar;
            }

            VisualElement Head() {
                var get   = Button("Open", 15, Look.OnAccent, Look.Accent, 36, 18, Close);
                var names = Column(Text(PlayerSettings.productName, 20, Look.Ink, true), Text(PlayerSettings.companyName, 14, ios ? Look.Muted : Look.Accent), get);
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
                    row.Add(IconButton(new StandInIcon(star <= stars ? StandInIcon.Mark.FilledStar : StandInIcon.Mark.Star, 28, star <= stars || ios ? Look.Accent : Look.Muted), () => {
                        stars = star;
                        Redraw();
                    }, 52));
                }
                var write = Button(ios ? "Write a Review" : "Write a review", 15, Look.Accent, Color.clear, 44, 0, () => { });
                write.style.alignSelf = Align.FlexStart;
                var rate = Column(Text(ios ? "Ratings & Reviews" : "Rate this app", 20, Look.Ink, true), Text(ios ? "Tap to Rate" : "Tell others what you think", 15, Look.Muted), row, write);
                rate.style.marginTop = 20;
                row.style.marginLeft = -10;
                return rate;
            }
        }
    }
}