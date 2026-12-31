using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using UnityEngine.UIElements;

namespace RiseOn.Platform {
    /// <summary>Material dialog geometry and interaction shared by Android pack UI and Editor stand-ins.</summary>
    public static class PlatformDialogStyle {
        public enum ButtonRole { Main, Other, Destructive, Text }
        public enum TextRole { Title, Body, Label }

        private static readonly Dictionary<string, FontAsset> fonts = new();

        /// <summary>Uses Android density so a UI Toolkit point equals one dp.</summary>
        public static void ScalePanel(PanelSettings panel) {
            if (Application.platform is not RuntimePlatform.Android) return;
            using var bridge = new AndroidJavaClass("com.riseon.platform.PlatformBridge");
            var metrics = bridge.CallStatic<float[]>("textMetrics", UnityEngine.Android.AndroidApplication.currentActivity, 14f, 20f);
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.scale = metrics[0];
        }

        public static void Card(VisualElement card, PlatformColors colors) {
            card.style.backgroundColor = colors.SurfaceContainerHigh;
            card.style.paddingLeft = card.style.paddingRight = card.style.paddingTop = card.style.paddingBottom = 24;
            card.style.flexShrink = 1;
            Round(card, 28);
        }

        public static void Title(TextElement text, PlatformColors colors) { Type(text, 24, 32, colors.OnSurface); }
        public static void Body(TextElement text, PlatformColors colors) { Type(text, 14, 20, colors.OnSurfaceVariant); }

        public static void Label(TextElement text, PlatformColors colors) { Type(text, 14, 20, colors.OnSurface, true); }

        public static void Text(TextElement text, TextRole role, PlatformColors colors) {
            switch (role) {
                case TextRole.Title: Title(text, colors); break;
                case TextRole.Body: Body(text, colors); break;
                case TextRole.Label: Label(text, colors); break;
                default: throw new ArgumentOutOfRangeException(nameof(role));
            }
        }

        public static ScrollView Scroll(params VisualElement[] children) {
            var scroll = new ScrollView(ScrollViewMode.Vertical) {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            scroll.style.flexShrink = 1;
            foreach (var child in children) scroll.Add(child);
            return scroll;
        }

        private static void Type(TextElement text, int size, int lineHeight, Color color, bool medium = false) {
            var actualSize = (float) size;
            var actualLine = (float) lineHeight;
            if (Application.platform is RuntimePlatform.Android) {
                using var bridge = new AndroidJavaClass("com.riseon.platform.PlatformBridge");
                var metrics = bridge.CallStatic<float[]>("textMetrics", UnityEngine.Android.AndroidApplication.currentActivity, (float) size, (float) lineHeight);
                actualSize = metrics[1];
                actualLine = metrics[2];
            }
            text.style.fontSize = actualSize;
            text.style.color = color;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.unityFontStyleAndWeight = FontStyle.Normal;
            text.style.letterSpacing = 0;
            var rtl = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
            text.languageDirection = rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
            text.style.unityTextAlign = rtl ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            text.style.paddingLeft = text.style.paddingRight = text.style.paddingTop = text.style.paddingBottom = 0;
            var key = $"{actualSize}/{actualLine}/{medium}";
            if (!fonts.TryGetValue(key, out var font)) {
                if (Application.platform is RuntimePlatform.Android) {
                    using var bridge = new AndroidJavaClass("com.riseon.platform.PlatformBridge");
                    var source = bridge.CallStatic<string[]>("systemFont", medium);
                    font = source.Length == 0
                        ? FontAsset.CreateFontAsset("sans-serif", medium ? "Medium" : "Regular")
                        : FontAsset.CreateFontAsset(source[0], int.Parse(source[1], CultureInfo.InvariantCulture), 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                } else {
                    font = FontAsset.CreateFontAsset("Arial", "Regular");
                }
                if (font == null) throw new InvalidOperationException("The system sans-serif font could not be loaded.");
                font.hideFlags = HideFlags.DontSave;
                var face = font.faceInfo;
                face.lineHeight = face.pointSize * actualLine / actualSize;
                font.faceInfo = face;
                fonts.Add(key, font);
            }
            text.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
        }

        /// <summary>A 40-point pill within a 48-point keyboard and pointer target.</summary>
        public static Button Button(string label, Action clicked, PlatformColors colors, ButtonRole role = ButtonRole.Other) {
            var button = new Button(clicked) { text = label };
            StyleButton(button, colors, role);
            return button;
        }

        /// <summary>Styles an existing button without replacing its click handler.</summary>
        public static void StyleButton(Button button, PlatformColors colors, ButtonRole role = ButtonRole.Other) {
            var fill = role is ButtonRole.Destructive ? colors.Error : role is ButtonRole.Main ? colors.Primary : role is ButtonRole.Text ? Color.clear : colors.SecondaryContainer;
            var ink = role is ButtonRole.Destructive ? colors.OnError : role is ButtonRole.Main ? colors.OnPrimary : role is ButtonRole.Text ? colors.Primary : colors.OnSecondaryContainer;
            var pill = button.Q<Pill>();
            var configure = !button.ClassListContains("riseon-material-button");
            if (pill == null) {
                var label = button.text;
                button.AddToClassList("riseon-material-button");
                pill = new Pill(label);
                button.Add(pill);
                var current = pill;
                button.RegisterCallback<AttachToPanelEvent>(_ => Fit());
                button.RegisterCallback<GeometryChangedEvent>(_ => Fit());
                void Fit() {
                    if (button.ClassListContains("riseon-material-action") || button.panel == null || button.parent == null || button.parent.ClassListContains("riseon-material-actions") || !(button.parent.layout.width > 0)) return;
                    var preferred = Mathf.Max(48, current.Label.MeasureTextSize(current.Label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x + 48);
                    button.style.width = Mathf.Min(preferred, button.parent.layout.width);
                }
                button.RegisterCallback<FocusInEvent>(_ => {
                    current.style.borderLeftWidth = current.style.borderRightWidth = current.style.borderTopWidth = current.style.borderBottomWidth = 2;
                });
                button.RegisterCallback<FocusOutEvent>(_ => {
                    current.style.borderLeftWidth = current.style.borderRightWidth = current.style.borderTopWidth = current.style.borderBottomWidth = 0;
                });
                button.RegisterCallback<PointerDownEvent>(e => {
                    if (e.button == 0 && button.enabledInHierarchy) current.Press(e.localPosition, true);
                });
                button.RegisterCallback<PointerUpEvent>(_ => current.Press(Vector2.zero, false));
                button.RegisterCallback<PointerCancelEvent>(_ => current.Press(Vector2.zero, false));
                button.RegisterCallback<PointerCaptureOutEvent>(_ => current.Press(Vector2.zero, false));
                button.RegisterCallback<NavigationSubmitEvent>(_ => {
                    current.Press(current.layout.size / 2, true);
                    current.schedule.Execute(() => current.Press(Vector2.zero, false)).ExecuteLater(120);
                });
            }
            button.AddToClassList("riseon-material-button");
            pill.style.display = DisplayStyle.Flex;
            pill.Label.text = button.text;
            button.style.color = Color.clear;
            button.tooltip = pill.Label.text;
            if (configure) {
            button.style.height = button.style.minHeight = 48;
            button.style.minWidth = 48;
            button.style.flexShrink = 0;
            button.style.backgroundColor = Color.clear;
            button.style.borderLeftWidth = button.style.borderRightWidth = button.style.borderTopWidth = button.style.borderBottomWidth = 0;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = 0;
            button.style.paddingLeft = button.style.paddingRight = 24;
            button.style.paddingTop = button.style.paddingBottom = 4;
            button.style.fontSize = 14;
            button.style.justifyContent = Justify.Center;
            }
            Type(pill.Label, 14, 20, ink, true);
            button.style.unityFontDefinition = pill.Label.style.unityFontDefinition;
            button.style.fontSize = pill.Label.style.fontSize;
            pill.Label.style.unityTextAlign = TextAnchor.MiddleCenter;
            pill.Label.style.whiteSpace = WhiteSpace.NoWrap;
            pill.style.backgroundColor = fill;
            pill.style.borderLeftColor = pill.style.borderRightColor = pill.style.borderTopColor = pill.style.borderBottomColor = ink;
            pill.RippleColor = new Color(ink.r, ink.g, ink.b, .12f);
            button.style.opacity = button.enabledSelf ? 1 : .38f;
        }

        /// <summary>Returns a previously styled button to its stylesheet when the Editor changes to iOS.</summary>
        public static void RestoreButton(Button button) {
            if (button.Q<Pill>() is { } pill) pill.style.display = DisplayStyle.None;
            button.RemoveFromClassList("riseon-material-button");
            button.RemoveFromClassList("riseon-material-action");
            button.style.color = button.style.backgroundColor = StyleKeyword.Null;
            button.style.unityFontDefinition = StyleKeyword.Null;
            button.style.fontSize = StyleKeyword.Null;
            button.style.width = button.style.height = button.style.minHeight = button.style.minWidth = StyleKeyword.Null;
            button.style.borderLeftWidth = button.style.borderRightWidth = button.style.borderTopWidth = button.style.borderBottomWidth = StyleKeyword.Null;
            button.style.marginLeft = button.style.marginRight = button.style.marginTop = button.style.marginBottom = StyleKeyword.Null;
            button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = button.style.paddingBottom = StyleKeyword.Null;
            button.style.alignSelf = StyleKeyword.Null;
            button.style.flexGrow = button.style.flexShrink = StyleKeyword.Null;
            button.style.flexBasis = StyleKeyword.Null;
            button.style.justifyContent = StyleKeyword.Null;
            button.style.opacity = StyleKeyword.Null;
        }

        /// <summary>Trailing row, mirrored for RTL; cramped rows stack with main first and cancel last.</summary>
        public static void Actions(VisualElement row, Button main, Button cancel = null, bool forceStack = false) {
            var buttons = row.Children().OfType<Button>().ToArray();
            foreach (var button in buttons) button.AddToClassList("riseon-material-action");
            row.AddToClassList("riseon-material-actions");
            row.style.flexShrink = 0;
            row.style.marginTop = 24;
            row.style.justifyContent = Justify.FlexEnd;
            if (buttons.Length > 3) {
                row.style.flexDirection = FlexDirection.Column;
                row.style.alignItems = Align.Stretch;
                var ordered = buttons.OrderBy(button => button == main ? 0 : button == cancel ? 2 : 1).ToArray();
                row.Clear();
                var middle = ordered.Where(button => button != main && button != cancel).ToArray();
                var choices = Scroll(middle);
                choices.contentContainer.AddToClassList("riseon-material-actions");
                choices.style.width = Length.Percent(100);
                if (main != null) row.Add(main);
                row.Add(choices);
                if (cancel != null && cancel != main) row.Add(cancel);
                choices.style.marginTop = main != null ? 8 : 0;
                foreach (var button in ordered) {
                    button.style.width = Length.Percent(100);
                    button.style.alignSelf = Align.Stretch;
                    button.style.marginTop = button == cancel || Array.IndexOf(middle, button) > 0 ? 8 : 0;
                    button.style.flexGrow = 0;
                    button.style.flexBasis = StyleKeyword.Auto;
                }
                row.RegisterCallback<AttachToPanelEvent>(_ => FitChoices());
                row.RegisterCallback<GeometryChangedEvent>(_ => FitChoices());
                FitChoices();
                return;

                void FitChoices() {
                    var viewport = row.panel?.visualTree.layout.height ?? 800;
                    var fixedCount = (main != null ? 1 : 0) + (cancel != null && cancel != main ? 1 : 0);
                    choices.style.height = Mathf.Min(middle.Length * 56 - 8, Mathf.Max(48, viewport - 188 - fixedCount * 56));
                }
            }
            row.RegisterCallback<AttachToPanelEvent>(_ => Layout());
            row.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            foreach (var button in buttons) button.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            Layout();

            void Layout() {
                if (buttons.All(button => !button.ClassListContains("riseon-material-button"))) return;
                var visible = buttons.Where(button => button.resolvedStyle.display is not DisplayStyle.None).ToArray();
                if (!forceStack && row.panel == null) return;
                var widths = visible.ToDictionary(button => button, button => {
                    if (forceStack && row.panel == null) return 48f;
                    var label = button.Q<Pill>()?.Label;
                    return Mathf.Max(48, ((TextElement) label ?? button).MeasureTextSize(label?.text ?? button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x + 48);
                });
                var needed = forceStack ? 0 : visible.Sum(button => {
                    var label = button.Q<Pill>()?.Label;
                    return Mathf.Max(48, ((TextElement) label ?? button).MeasureTextSize(label?.text ?? button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x + 48);
                }) + Mathf.Max(0, visible.Length - 1) * 8;
                var stack = forceStack || visible.Length > 3 || row.layout.width > 0 && needed > row.layout.width;
                var rtl = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
                row.style.flexDirection = stack ? FlexDirection.Column : rtl ? FlexDirection.RowReverse : FlexDirection.Row;
                row.style.alignItems = stack ? Align.Stretch : Align.Center;
                var ordered = stack ? visible.OrderBy(button => button == main ? 0 : button == cancel ? 2 : 1).ToArray() : visible.OrderBy(button => button == main ? 1 : 0).ToArray();
                for (var i = 0; i < ordered.Length; i++) {
                    var button = ordered[i];
                    if (row.IndexOf(button) != i) row.Insert(i, button);
                    button.style.width = stack ? StyleKeyword.Auto : widths[button];
                    button.style.alignSelf = stack ? Align.Stretch : Align.Auto;
                    button.style.marginTop = stack && i > 0 ? 8 : 0;
                    button.style.marginLeft = !stack && !rtl && i > 0 ? 8 : 0;
                    button.style.marginRight = !stack && rtl && i > 0 ? 8 : 0;
                    button.style.flexGrow = 0;
                    button.style.flexBasis = StyleKeyword.Auto;
                }
            }
        }

        private static void Round(VisualElement element, float radius) {
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius = element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = radius;
        }

        private sealed class Pill : VisualElement {
            internal readonly Label Label;
            internal Color RippleColor;
            private readonly VisualElement ripple = new() { pickingMode = PickingMode.Ignore };
            private long began;
            private bool pressed;
            private float radius = 20;
            private float from = 20;
            private readonly IVisualElementScheduledItem motion;

            internal Pill(string label) {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = style.right = 0;
                style.top = style.bottom = 4;
                style.overflow = Overflow.Hidden;
                style.alignItems = Align.Center;
                style.justifyContent = Justify.Center;
                Round(this, 20);
                Add(ripple);
                Label = new Label(label) { pickingMode = PickingMode.Ignore };
                Label.style.marginLeft = Label.style.marginRight = 24;
                Label.style.flexShrink = 1;
                Label.style.maxWidth = Length.Percent(100);
                Add(Label);
                motion = schedule.Execute(Animate).Every(16);
                motion.Pause();
            }

            internal void Press(Vector2 at, bool down) {
                pressed = down;
                from = radius;
                began = DateTime.UtcNow.Ticks;
                if (down) {
                    ripple.style.position = Position.Absolute;
                    ripple.style.left = at.x;
                    ripple.style.top = at.y - 4;
                    ripple.style.backgroundColor = RippleColor;
                    ripple.style.opacity = 1;
                    Round(ripple, 1000);
                }
                motion.Resume();
            }

            private void Animate() {
                var t = Mathf.Clamp01((DateTime.UtcNow.Ticks - began) / (float) TimeSpan.TicksPerMillisecond / 120);
                var eased = 1 - Mathf.Pow(1 - t, 3);
                radius = Mathf.Lerp(from, pressed ? 8 : 20, eased);
                Round(this, radius);
                var reach = Mathf.Max(layout.width, layout.height) * 2 * eased;
                ripple.style.width = ripple.style.height = reach;
                ripple.style.translate = new Translate(-reach / 2, -reach / 2);
                if (!pressed) ripple.style.opacity = 1 - t;
                if (t >= 1) motion.Pause();
            }
        }
    }
}