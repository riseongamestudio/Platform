using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>The game's page in the App Store's sheet, or in Google Play.</summary>
    internal sealed class StorePageStandIn : PlatformStandIn {
        private int stars;

        protected override Place Position => Look.IsIOS ? Place.Sheet : Place.Full;
        protected override void Back() { Close(); }

        protected override VisualElement Draw() {
            var ios  = Look.IsIOS;
            var page = Column(ios ? Done() : Column(Bar()), Head(), Line(Look.Rule), Rate());
            Pad(page, 20, 8);
            page.style.flexGrow = 1;
            return page;

            VisualElement Done() {
                var done = Button("Done", 17, Look.Accent, Color.clear, 44, 0, Close);
                done.style.alignSelf = Align.FlexStart;
                return done;
            }

            VisualElement Bar() {
                var bar = Row(new StandInIcon(StandInIcon.Mark.GooglePlay, 24), Text("Google Play", 18, Look.Muted), IconButton(new StandInIcon(StandInIcon.Mark.Close, 18, Look.Ink), Close));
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