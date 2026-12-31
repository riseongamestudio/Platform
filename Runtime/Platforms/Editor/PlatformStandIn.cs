using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>
    /// A screen of the system or of a store, drawn over the game in Play mode. A pack derives from it for each screen it opens on a device.<br/>
    /// The base opens, closes and places the screen, fits it into the Game view and its safe area, and draws it again when the build target or the Editor's theme changes.
    /// </summary>
    public abstract class PlatformStandIn {
        protected enum Place {
            /// <summary>A card in the middle.</summary>
            Center,
            /// <summary>From the bottom edge, as high as its content.</summary>
            Bottom,
            /// <summary>From the bottom edge up, with the game still showing above it: almost to the top on iOS, three quarters of the way on Android.</summary>
            Sheet,
            Full
        }

        // Above the game's own panels, as the system's screens are.
        private const int SortingOrder = 32000;
        private const float MotionTime = .22f;
        private const int LookPoll = 250;
        // Points across the short side of a phone. Sizes in a stand-in are the system's own points.
        private const int ScreenPoints = 402;

        private static UIDocument document;

        private readonly UniTaskCompletionSource closed = new();
        private readonly VisualElement root = new() { focusable = true };
        private readonly VisualElement scrim = new();
        private readonly VisualElement mover = new() { pickingMode = PickingMode.Ignore };
        private readonly VisualElement frame = new();
        private bool closing;

        protected PlatformLook Look { get; private set; }
        /// <summary>Where the screen sits in the current <see cref="Look"/>.</summary>
        protected abstract Place Position { get; }
        /// <summary>How dark the game behind gets, 0 to 1.</summary>
        protected virtual float Dim => Position is Place.Full ? 0 : Look.IsIOS ? .1f : .6f;
        /// <summary>Points, for <see cref="Place.Center"/>.</summary>
        protected virtual float Width => 320;
        protected virtual Color Background => Position is Place.Center ? Look.Card : Look.Page;

        /// <summary>The content in the current <see cref="Look"/>. Keep what the player chose in fields, as this runs again on every change.</summary>
        protected abstract VisualElement Draw();

        /// <summary>Android's Back, the Escape key, or a tap beside an Android sheet.</summary>
        protected virtual void Back() { }

        /// <summary>Completes when the screen is closed.</summary>
        public UniTask ShowAsync() {
            if (!Application.isPlaying) throw new InvalidOperationException("Stand-ins show in Play mode only.");
            Stretch(root);
            Stretch(scrim);
            Stretch(mover);
            root.Add(scrim);
            root.Add(mover);
            mover.Add(frame);
            scrim.RegisterCallback<ClickEvent>(_ => {
                if (!Look.IsIOS && Position is Place.Bottom or Place.Sheet) Back();
            });
            root.RegisterCallback<NavigationCancelEvent>(key => {
                key.StopPropagation();
                if (!closing) Back();
            });
            root.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            frame.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            Redraw();
            Host().Add(root);
            root.Focus();

            Move(false, false);
            // The first frame places the screen; the next ones move it in.
            root.schedule.Execute(() => Move(true, true)).ExecuteLater(30);
            root.schedule.Execute(() => {
                if (!Look.Equals(PlatformLook.Current)) Redraw();
            }).Every(LookPoll);
            return closed.Task;
        }

        protected void Redraw() {
            frame.Clear();
            frame.Add(Render(PlatformLook.Current));
            scrim.style.backgroundColor = Look.IsIOS ? PlatformLook.Clear(0, Dim, .5f) : new Color(Look.Colors.Scrim.r, Look.Colors.Scrim.g, Look.Colors.Scrim.b, Dim);
            frame.style.backgroundColor = Background;
            frame.style.color           = Look.Ink;
            frame.style.overflow        = Overflow.Hidden;

            var center = Position is Place.Center;
            var top    = center ? Look.IsIOS ? 36 : 28 : Position is Place.Sheet ? Look.IsIOS ? 12 : 28 : 0;
            Round(frame, top, center ? top : 0);
            Border(frame, center && Look.IsIOS ? 1 : 0, PlatformLook.Clear(1, Look.IsDark ? .12f : .5f, Look.IsDark ? .2f : .8f));
            mover.style.justifyContent = center ? Justify.Center : Justify.FlexEnd;
            mover.style.alignItems     = Align.Center;
            frame.style.width          = center ? Width : Length.Percent(100);
            frame.style.maxWidth       = Position is Place.Bottom ? 600 : StyleKeyword.None;
            frame.style.flexGrow       = Position is Place.Sheet or Place.Full ? 1 : 0;
            frame.style.flexShrink     = Position is Place.Sheet or Place.Full ? 1 : 0;
            Fit();
        }

        internal VisualElement Render(PlatformLook look) {
            Look = look;
            return Draw();
        }

        protected void Close() {
            if (closing) return;
            closing = true;
            root.pickingMode = PickingMode.Ignore;
            frame.SetEnabled(false);
            Move(false, true);
            root.schedule.Execute(() => {
                root.RemoveFromHierarchy();
                closed.TrySetResult();
            }).ExecuteLater((long) (MotionTime * 1000));
        }

        private void Move(bool open, bool animate) {
            foreach (var element in new[] { scrim, mover }) {
                element.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(animate ? MotionTime : 0) });
                element.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new("opacity"), new("translate"), new("scale") });
                element.style.transitionTimingFunction = new StyleList<EasingFunction>(new List<EasingFunction> { new EasingFunction(EasingMode.EaseOut) });
            }
            scrim.style.opacity = open ? 1 : 0;
            var center = Position is Place.Center;
            mover.style.opacity   = open || !center ? 1 : 0;
            mover.style.scale     = open || !center ? Vector2.one : Vector2.one * (Look.IsIOS ? 1.12f : .92f);
            mover.style.translate = new Translate(0, open || center ? 0 : Length.Percent(100));
        }

        // Keeps clear of the notch, and shrinks a card that is taller than the Game view.
        private void Fit() {
            var size = root.layout.size;
            if (!(size.y > 0) || Screen.height == 0) return;
            var points = size.y / Screen.height;
            var safe   = Screen.safeArea;
            var above  = (Screen.height - safe.yMax) * points;
            var below  = safe.yMin * points;
            mover.style.paddingTop    = Position is not Place.Sheet ? 0 : Look.IsIOS ? above + 10 : size.y * .23f;
            frame.style.paddingTop    = Position is Place.Full ? above : 0;
            frame.style.paddingBottom = Position is Place.Center ? 0 : below;
            if (!Look.IsIOS) {
                var centered = Position is Place.Center;
                frame.style.maxWidth = centered ? Mathf.Min(560, Mathf.Max(0, size.x - 48)) : Position is Place.Bottom ? 600 : StyleKeyword.None;
                if (centered) {
                    frame.style.width = Mathf.Min(560, Mathf.Max(0, size.x - 48));
                    frame.style.maxHeight = Mathf.Max(0, size.y - above - below - 48);
                    frame.style.flexShrink = 1;
                }
                frame.style.scale = Vector2.one;
                return;
            }
            var height = frame.layout.height;
            var scale  = Position is Place.Center or Place.Bottom && height > 0 ? Mathf.Min(1, (size.y - 16) / height) : 1;
            frame.style.scale           = Vector2.one * scale;
            frame.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(Position is Place.Bottom ? 100 : 50));
        }

        private static VisualElement Host() {
            if (document != null) return document.rootVisualElement;
            var host = new GameObject("RiseOn Platform Stand-ins");
            UnityEngine.Object.DontDestroyOnLoad(host);
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.hideFlags           = HideFlags.DontSave;
            panel.sortingOrder        = SortingOrder;
            panel.scaleMode           = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(ScreenPoints, ScreenPoints);
            panel.screenMatchMode     = PanelScreenMatchMode.Expand;
            panel.themeStyleSheet     = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Packages/com.riseon.platform/Runtime/Platforms/Editor/PlatformStandIn.tss");
            document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            return document.rootVisualElement;
        }

        #region Parts

        protected Label Title(string text) {
            var title = Text(text, 17, Look.Ink, true);
            if (!Look.IsIOS) PlatformDialogStyle.Title(title, Look.Colors);
            return title;
        }

        protected Label Body(string text) {
            var body = Text(text, 15, Look.Muted);
            if (!Look.IsIOS) PlatformDialogStyle.Body(body, Look.Colors);
            return body;
        }

        protected Label Label(string text) {
            var label = Text(text, 15, Look.Ink);
            if (!Look.IsIOS) PlatformDialogStyle.Label(label, Look.Colors);
            return label;
        }

        protected Button ActionButton(string text, PlatformDialogStyle.ButtonRole role, Action clicked) {
            if (!Look.IsIOS) return PlatformDialogStyle.Button(text, clicked, Look.Colors, role);
            var main = role is PlatformDialogStyle.ButtonRole.Main;
            var ink = role is PlatformDialogStyle.ButtonRole.Destructive ? Look.Warning : main ? Look.OnAccent : Look.Ink;
            return Button(text, 17, ink, main ? Look.Accent : Look.Button, 48, 24, clicked);
        }

        protected Button IconAction(StandInIcon icon, Action clicked, float width = 44) {
            var button = IconButton(icon, clicked, Look.IsIOS ? width : Mathf.Max(48, width));
            if (!Look.IsIOS) button.style.minHeight = 48;
            return button;
        }

        protected static ScrollView ScrollContent(params VisualElement[] children) => PlatformDialogStyle.Scroll(children);

        protected static Label Text(string text, float size, Color color, bool bold = false) {
            var label = new Label(text);
            Bare(label);
            label.style.fontSize                = size;
            label.style.color                   = color;
            label.style.whiteSpace              = WhiteSpace.Normal;
            if (bold) Bold(label);
            return label;
        }

        /// <summary>A button of the current look: filled with <paramref name="fill"/>, and outlined when <paramref name="outline"/> is set.</summary>
        protected static Button Button(string text, float size, Color color, Color fill, float height, float radius, Action clicked, Color outline = default) {
            var button = new Button(clicked) { text = text };
            Bare(button);
            button.style.fontSize                = size;
            button.style.color                   = color;
            button.style.backgroundColor         = fill;
            button.style.minHeight               = height;
            button.style.unityTextAlign          = TextAnchor.MiddleCenter;
            button.style.whiteSpace              = WhiteSpace.Normal;
            Bold(button);
            Round(button, radius, radius);
            Border(button, outline.a > 0 ? 1 : 0, outline);
            return button;
        }

        /// <summary>An icon that takes taps, at least 44 points wide and high as the systems ask.</summary>
        protected static Button IconButton(StandInIcon icon, Action clicked, float width = 44) {
            var button = Button("", 0, Color.clear, Color.clear, 44, 0, clicked);
            button.style.width          = width;
            button.style.alignItems     = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.Add(icon);
            return button;
        }

        // Unity spreads the letters of bold text by 7% of their size, which the systems do not. This style counts in percent, not in points.
        private static void Bold(TextElement text) {
            text.style.unityFontStyleAndWeight = FontStyle.Bold;
            text.style.letterSpacing           = -7;
        }

        protected static VisualElement Row(params VisualElement[] children) {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems    = Align.Center;
            foreach (var child in children) row.Add(child);
            return row;
        }

        protected static VisualElement Column(params VisualElement[] children) {
            var column = new VisualElement();
            foreach (var child in children) column.Add(child);
            return column;
        }

        protected static VisualElement Line(Color color) {
            var line = new VisualElement();
            line.style.height          = 1;
            line.style.flexShrink      = 0;
            line.style.backgroundColor = color;
            return line;
        }

        /// <summary>The icon the build gets for the active target, or a plain tile while the project has none.</summary>
        protected static VisualElement GameIcon(float size, float radius) {
            var icon = new VisualElement();
            icon.style.width      = icon.style.height = size;
            icon.style.flexShrink = 0;
            Round(icon, radius, radius);
            var picture = Find(NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup)) ?? Find(NamedBuildTarget.Unknown);
            if (picture != null) icon.style.backgroundImage = picture;
            else icon.style.backgroundColor = new Color(.55f, .6f, .68f);
            return icon;

            static Texture2D Find(NamedBuildTarget target) {
                Texture2D largest = null;
                foreach (var kind in new[] { IconKind.Store, IconKind.Application, IconKind.Any }) {
                    foreach (var texture in PlayerSettings.GetIcons(target, kind)) {
                        if (texture != null && (largest == null || texture.width > largest.width)) largest = texture;
                    }
                }
                return largest;
            }
        }

        protected static void Pad(VisualElement element, float horizontal, float vertical) {
            element.style.paddingLeft = element.style.paddingRight  = horizontal;
            element.style.paddingTop  = element.style.paddingBottom = vertical;
        }

        protected static void Round(VisualElement element, float top, float bottom) {
            element.style.borderTopLeftRadius    = element.style.borderTopRightRadius    = top;
            element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = bottom;
        }

        protected static void Border(VisualElement element, float width, Color color) {
            element.style.borderTopWidth = element.style.borderBottomWidth = element.style.borderLeftWidth = element.style.borderRightWidth = width;
            element.style.borderTopColor = element.style.borderBottomColor = element.style.borderLeftColor = element.style.borderRightColor = color;
        }

        // Without Unity's own look.
        private static void Bare(VisualElement element) {
            element.ClearClassList();
            element.style.marginLeft = element.style.marginRight = element.style.marginTop = element.style.marginBottom = 0;
            Pad(element, 0, 0);
        }

        private static void Stretch(VisualElement element) {
            element.style.position = UnityEngine.UIElements.Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0;
        }

        #endregion
    }
}