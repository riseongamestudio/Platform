using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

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
            Full,
            Top
        }

        // Above the game's own panels, as the system's screens are.
        private const int SortingOrder = 32000;
        private const float MotionTime = .22f;
        private const int LookPoll = 250;
        private const int CardMargin = 24;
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
        protected virtual float SheetWidth => 0;
        protected virtual Color Background => Position is Place.Center ? Look.Card : Look.Page;
        protected virtual float CornerRadius => Position is Place.Center ? Look.IsIOS ? 36 : 28 : Position is Place.Sheet ? Look.IsIOS ? 12 : 28 : 0;
        // A dialog of ours scrolls its text to stay on the screen. The system's own shrink instead.
        protected virtual bool ScrollsToFit => false;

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
            if (Position is Place.Top) root.pickingMode = scrim.pickingMode = frame.pickingMode = PickingMode.Ignore;
            root.focusable = Position is not Place.Top;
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
            if (Position is not Place.Top) root.Focus();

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
            foreach (var scroll in frame.Query<ScrollView>().ToList()) {
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                EnableMouseScrolling(scroll);
            }
            scrim.style.backgroundColor = PlatformLook.Clear(0, Dim, .5f);
            frame.style.backgroundColor = Background;
            frame.style.color           = Look.Ink;
            frame.style.overflow        = Overflow.Hidden;

            var center = Position is Place.Center;
            var top    = CornerRadius;
            Round(frame, top, center ? top : 0);
            Border(frame, center && Look.IsIOS ? 1 : 0, PlatformLook.Clear(1, Look.IsDark ? .12f : .5f, Look.IsDark ? .2f : .8f));
            mover.style.justifyContent = center ? Justify.Center : Position is Place.Top ? Justify.FlexStart : Justify.FlexEnd;
            mover.style.alignItems     = Align.Center;
            frame.style.width          = center || Position is Place.Top ? Width : Length.Percent(100);
            frame.style.maxWidth       = center || Position is Place.Top ? Length.Percent(96) : SheetWidth > 0 ? SheetWidth : Position is Place.Bottom ? 600 : StyleKeyword.None;
            frame.style.flexGrow       = Position is Place.Sheet or Place.Full ? 1 : 0;
            frame.style.flexShrink     = Position is Place.Sheet or Place.Full ? 1 : 0;
            if (Position is Place.Top) {
                frame.style.transitionProperty = new StyleList<StylePropertyName>(new List<StylePropertyName> { new("width") });
                frame.style.transitionDuration = new StyleList<TimeValue>(new List<TimeValue> { new TimeValue(MotionTime) });
            }
            Fit();
        }

        protected static void EnableMouseScrolling(ScrollView scroll) {
            scroll.RegisterCallback<WheelEvent>(e => {
                var delta = e.delta * scroll.mouseWheelScrollSize;
                if (scroll.mode is ScrollViewMode.Horizontal) scroll.horizontalScroller.value += delta.x != 0 ? delta.x : delta.y;
                else {
                    scroll.verticalScroller.value += delta.y;
                    if (scroll.mode is ScrollViewMode.VerticalAndHorizontal) scroll.horizontalScroller.value += delta.x;
                }
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            var viewport = scroll.contentViewport;
            var pointer = -1;
            var origin = Vector2.zero;
            var offset = Vector2.zero;
            viewport.RegisterCallback<PointerDownEvent>(e => {
                if (e.pointerType != UnityEngine.UIElements.PointerType.mouse || e.button != 0) return;
                for (var target = e.target as VisualElement; target != null && target != viewport; target = target.parent) {
                    if (target is UnityEngine.UIElements.Button or TextField or Toggle or DropdownField) return;
                }
                pointer = e.pointerId;
                origin = e.position;
                offset = scroll.scrollOffset;
                viewport.CapturePointer(pointer);
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            viewport.RegisterCallback<PointerMoveEvent>(e => {
                if (e.pointerId == pointer && viewport.HasPointerCapture(pointer)) {
                    scroll.scrollOffset = offset + origin - (Vector2) e.position;
                    e.StopImmediatePropagation();
                }
            });
            viewport.RegisterCallback<PointerUpEvent>(e => {
                if (e.pointerId == pointer) viewport.ReleasePointer(pointer);
            });
            viewport.RegisterCallback<PointerCaptureOutEvent>(_ => pointer = -1);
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
            mover.style.translate = new Translate(0, open || center ? 0 : Length.Percent(Position is Place.Top ? -100 : 100));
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
            if (Position is Place.Top) mover.style.paddingTop = Mathf.Max(above, Look.IsIOS && size.y > size.x ? 59 : 0) + (Look.IsIOS ? 16 : 20);
            frame.style.paddingTop    = Position is Place.Full ? above : 0;
            frame.style.paddingBottom = Position is Place.Center ? 0 : below;
            frame.style.maxHeight     = ScrollsToFit ? Mathf.Max(0, size.y - above - below - 2 * CardMargin) : StyleKeyword.None;
            if (ScrollsToFit) {
                frame.style.width      = Mathf.Min(Width, Mathf.Max(0, size.x - 2 * CardMargin));
                frame.style.flexShrink = 1;
                frame.style.scale      = Vector2.one;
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
            document.rootVisualElement.pickingMode = PickingMode.Ignore;
            return document.rootVisualElement;
        }

        #region Parts

        private static readonly Dictionary<bool, FontAsset> googleFonts = new();

        protected VisualElement GameCenterHeading(string title, Action back) {
            var close = IconButton(new StandInIcon(StandInIcon.Mark.Back, 22, Color.white), back, 48);
            close.style.height = 48;
            close.style.alignSelf = Align.FlexStart;
            close.style.backgroundColor = PlatformLook.Clear(1, .12f, .3f);
            Round(close, 24, 24);
            var game = Text(PlayerSettings.productName, 16, new Color(.78f, .83f, 1), true);
            game.style.marginTop = 18;
            var heading = Text(title, 34, Color.white, true);
            heading.style.marginTop = 2;
            var header = Column(close, game, heading);
            header.style.flexShrink = 0;
            Pad(header, 20, 20);
            return header;
        }

        protected static VisualElement PlayerAvatar(string name, float size) {
            var avatar = Text(string.IsNullOrEmpty(name) ? "" : name[..1].ToUpperInvariant(), size * .46f, Color.white);
            avatar.style.width = avatar.style.height = size;
            avatar.style.flexShrink = 0;
            avatar.style.backgroundColor = (Color) new Color32(0x78, 0xE6, 0x92, 255);
            avatar.style.unityTextAlign = TextAnchor.MiddleCenter;
            Round(avatar, size / 2, size / 2);
            return avatar;
        }

        protected Color IOSPill => Look.IsDark ? PlatformLook.Clear(1, .1f, .12f) : PlatformLook.Clear(0, .14f, .77f);

        protected VisualElement IOSPrompt(string title, string message, IReadOnlyList<Button> buttons, bool stacked = false, VisualElement icon = null) {
            var card = new VisualElement();
            Pad(card, 16, 16);
            if (icon != null) card.Add(icon);
            var heading = Text(title, 17, Look.Ink, true);
            var body = Text(message, 15, Look.Muted);
            foreach (var text in new[] { heading, body }) text.style.marginLeft = text.style.marginRight = 14;
            heading.style.marginTop = 8;
            heading.style.display = title.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            body.style.marginTop = 6;
            body.style.display = message.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            card.Add(heading);
            card.Add(body);
            var actions = new VisualElement();
            actions.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
            actions.style.justifyContent = Justify.Center;
            actions.style.marginTop = 12;
            foreach (var button in buttons) {
                button.style.backgroundColor = IOSPill;
                button.style.marginTop = 8;
                if (!stacked) {
                    button.style.flexGrow = 1;
                    button.style.flexBasis = 0;
                    if (actions.childCount > 0) button.style.marginLeft = 8;
                }
                actions.Add(button);
            }
            if (!stacked) AlertStandIn.StackWhenCramped(actions, FlexDirection.ColumnReverse);
            card.Add(actions);
            return card;
        }

        /// <summary>Google's typeface for captured Play Games screens.</summary>
        protected static void GoogleTypeface(VisualElement element, bool medium = false) {
            var path = "Packages/com.riseon.platform/Runtime/Platforms/Editor/Fonts/GoogleSans-" + (medium ? "Medium" : "Regular") + ".ttf";
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font == null) throw new InvalidOperationException("Missing stand-in font: " + path);
            // Leaving Play mode destroys the font with its atlas and material, while this cache survives without a domain reload.
            if (!googleFonts.TryGetValue(medium, out var asset) || asset == null) {
                asset = FontAsset.CreateFontAsset(font);
                asset.fallbackFontAssetTable = new List<FontAsset> { FontAsset.CreateFontAsset(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")) };
                googleFonts[medium] = asset;
            }
            element.style.unityFontStyleAndWeight = FontStyle.Normal;
            element.style.letterSpacing = 0;
            element.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
        }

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
            element.style.unityFontStyleAndWeight = FontStyle.Normal;
            element.style.letterSpacing = 0;
        }

        private static void Stretch(VisualElement element) {
            element.style.position = UnityEngine.UIElements.Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0;
        }

        #endregion
    }
}