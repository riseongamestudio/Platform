using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>The marks of the systems' own screens, drawn so that they stay sharp at any size.</summary>
    public sealed class StandInIcon : VisualElement {
        public enum Mark { Star, FilledStar, Close, Down, Back, Reload, Compass, Lock, Bell, Hand, GooglePlay }

        private readonly Mark mark;
        private readonly Color color;

        /// <param name="color">Google Play's mark has its own colors.</param>
        public StandInIcon(Mark mark, float size, Color color = default) {
            this.mark  = mark;
            this.color = color;
            pickingMode     = PickingMode.Ignore;
            style.width     = style.height = size;
            style.flexShrink = 0;
            generateVisualContent += Draw;
        }

        // Every mark lives in a square of 24 units.
        private void Draw(MeshGenerationContext context) {
            var painter = context.painter2D;
            var unit    = contentRect.width / 24;
            painter.strokeColor = painter.fillColor = color;
            painter.lineWidth   = 2 * unit;
            painter.lineCap     = LineCap.Round;
            painter.lineJoin    = LineJoin.Round;
            switch (mark) {
                case Mark.Star:
                case Mark.FilledStar:
                    painter.BeginPath();
                    var filled = mark is Mark.FilledStar;
                    for (var i = 0; i < 10; i++) {
                        var angle  = Mathf.PI * (i / 5f - .5f);
                        var radius = (filled ? 1 : .9f) * (i % 2 == 0 ? 12 : 5.2f);
                        var corner = At(12 + Mathf.Cos(angle) * radius, 12.8f + Mathf.Sin(angle) * radius);
                        if (i == 0) painter.MoveTo(corner);
                        else painter.LineTo(corner);
                    }
                    painter.ClosePath();
                    if (filled) painter.Fill();
                    else painter.Stroke();
                    break;
                case Mark.Close:
                    Line((5, 5), (19, 19));
                    Line((19, 5), (5, 19));
                    break;
                case Mark.Down:
                    Line((5, 9), (12, 16), (19, 9));
                    break;
                case Mark.Back:
                    Line((15, 4), (7, 12), (15, 20));
                    break;
                case Mark.Reload:
                    painter.BeginPath();
                    painter.Arc(At(12, 13), 8 * unit, -60, 240);
                    painter.Stroke();
                    Line((12.5f, 1.5f), (16.5f, 6), (11.5f, 9.5f));
                    break;
                case Mark.Compass:
                    painter.BeginPath();
                    painter.Arc(At(12, 12), 10 * unit, 0, 360);
                    painter.Stroke();
                    Shape(color, (16.5f, 7.5f), (13.6f, 13.6f), (7.5f, 16.5f), (10.4f, 10.4f));
                    break;
                case Mark.Lock:
                    Shape(color, (5, 11), (19, 11), (19, 21), (5, 21));
                    painter.BeginPath();
                    painter.MoveTo(At(8, 11));
                    painter.LineTo(At(8, 7));
                    painter.BezierCurveTo(At(8, 1.6f), At(16, 1.6f), At(16, 7));
                    painter.LineTo(At(16, 11));
                    painter.Stroke();
                    break;
                case Mark.Bell:
                    painter.BeginPath();
                    painter.MoveTo(At(4, 19));
                    painter.LineTo(At(4, 17));
                    painter.LineTo(At(6, 17));
                    painter.LineTo(At(6, 10));
                    painter.BezierCurveTo(At(6, 7.2f), At(7.8f, 5), At(10.5f, 4.3f));
                    painter.LineTo(At(10.5f, 3.6f));
                    painter.Arc(At(12, 3.6f), 1.5f * unit, 180, 360);
                    painter.LineTo(At(13.5f, 4.3f));
                    painter.BezierCurveTo(At(16.2f, 5), At(18, 7.2f), At(18, 10));
                    painter.LineTo(At(18, 17));
                    painter.LineTo(At(20, 17));
                    painter.LineTo(At(20, 19));
                    painter.ClosePath();
                    painter.Fill();
                    painter.BeginPath();
                    painter.Arc(At(12, 20), 2 * unit, 0, 180);
                    painter.ClosePath();
                    painter.Fill();
                    // It rings.
                    painter.lineCap = LineCap.Butt;
                    foreach (var side in new[] { -1, 1 }) {
                        painter.BeginPath();
                        painter.MoveTo(At(12 + side * 9, 10));
                        painter.BezierCurveTo(At(12 + side * 9, 7), At(12 + side * 7.8f, 4.6f), At(12 + side * 5.6f, 2.8f));
                        painter.Stroke();
                    }
                    break;
                case Mark.Hand:
                    painter.lineWidth = 2.6f * unit;
                    Line((8.4f, 13), (8.4f, 5.6f));
                    Line((11.4f, 12), (11.4f, 3.4f));
                    Line((14.4f, 12), (14.4f, 4.4f));
                    Line((17.4f, 13), (17.4f, 7));
                    Line((4.6f, 12.6f), (8.6f, 17.6f));
                    Shape(color, (7.1f, 11.5f), (18.7f, 11.5f), (18.7f, 16), (17, 20), (14, 21.6f), (11, 21.4f), (8.4f, 19.4f), (7.1f, 16.5f));
                    break;
                case Mark.GooglePlay:
                    Shape(new Color32(0x42, 0x85, 0xF4, 255), (4, 2), (13, 12), (4, 22));
                    Shape(new Color32(0x34, 0xA8, 0x53, 255), (4, 2), (17, 9), (13, 12));
                    Shape(new Color32(0xFB, 0xBC, 0x04, 255), (17, 9), (22, 12), (17, 15), (13, 12));
                    Shape(new Color32(0xEA, 0x43, 0x35, 255), (4, 22), (13, 12), (17, 15));
                    break;
            }

            Vector2 At(float x, float y) => new Vector2(x, y) * unit;

            void Line(params (float X, float Y)[] points) {
                Path(points);
                painter.Stroke();
            }

            void Shape(Color fill, params (float X, float Y)[] points) {
                painter.fillColor = fill;
                Path(points);
                painter.ClosePath();
                painter.Fill();
            }

            void Path((float X, float Y)[] points) {
                painter.BeginPath();
                painter.MoveTo(At(points[0].X, points[0].Y));
                for (var i = 1; i < points.Length; i++) painter.LineTo(At(points[i].X, points[i].Y));
            }
        }
    }
}