using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>A real web page inside the Game view: drag to scroll, tap links and fields, type.</summary>
    internal sealed class WebPageView : VisualElement, IDisposable {
        private const int FramePoll = 16;

        private readonly string start;
        private HiddenBrowser browser;
        private Texture2D picture;
        private bool dark;
        private int finger = -1;

        /// <summary>The computer's browser did not start, or ended.</summary>
        internal bool Failed => browser is { Failed: true };
        internal string Url => browser?.Url ?? start;
        /// <summary>A new picture, or <see cref="Failed"/>.</summary>
        internal event Action Changed;

        internal WebPageView(string url) {
            start     = url;
            focusable = true;
            style.flexGrow = 1;
            style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            RegisterCallback<GeometryChangedEvent>(_ => Resize());
            RegisterCallback<PointerDownEvent>(e => {
                if (finger >= 0) return;
                finger = e.pointerId;
                this.CapturePointer(finger);
                Focus();
                browser?.Touch("touchStart", e.localPosition);
            });
            RegisterCallback<PointerMoveEvent>(e => {
                if (e.pointerId == finger) browser?.Touch("touchMove", e.localPosition);
            });
            RegisterCallback<PointerUpEvent>(e => {
                if (e.pointerId == finger) this.ReleasePointer(finger);
            });
            RegisterCallback<PointerCaptureOutEvent>(_ => {
                finger = -1;
                browser?.Touch("touchEnd", default);
            });
            RegisterCallback<WheelEvent>(e => {
                // A wheel notch is 3 in UI Toolkit and 100 in a browser.
                browser?.Scroll(e.localMousePosition, e.delta * 33);
                e.StopPropagation();
            });
            RegisterCallback<KeyDownEvent>(Type);
            schedule.Execute(Poll).Every(FramePoll).Until(() => Failed);
        }

        internal void SetDark(bool value) {
            if (dark == value) return;
            dark = value;
            browser?.SetDark(value);
        }

        /// <summary>To the page before this one; false on the first.</summary>
        internal bool CanGoBack => browser is { CanGoBack: true };

        internal void Reload() => browser?.Reload();

        internal bool GoBack() {
            if (browser is not { CanGoBack: true }) return false;
            browser.GoBack();
            return true;
        }

        public void Dispose() {
            browser?.Dispose();
            browser = null;
            if (picture != null) Object.Destroy(picture);
            picture = null;
        }

        private void Resize() {
            var size = Vector2Int.RoundToInt(contentRect.size);
            if (size.x <= 0 || size.y <= 0) return;
            if (browser == null) browser = new HiddenBrowser(start, size, dark);
            else browser.Resize(size);
        }

        private void Poll() {
            if (Failed) Changed?.Invoke();
            if (browser == null || !browser.TryTakeFrame(out var jpeg)) return;
            if (picture == null) picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
            picture.LoadImage(jpeg);
            style.backgroundImage = picture;
            MarkDirtyRepaint();
            Changed?.Invoke();
        }

        private void Type(KeyDownEvent e) {
            if (browser == null || e.keyCode is KeyCode.Escape) return;
            var (key, code) = e.keyCode switch {
                KeyCode.Backspace                     => ("Backspace", 8)
              , KeyCode.Return or KeyCode.KeypadEnter => ("Enter", 13)
              , KeyCode.Delete                        => ("Delete", 46)
              , KeyCode.LeftArrow                     => ("ArrowLeft", 37)
              , KeyCode.UpArrow                       => ("ArrowUp", 38)
              , KeyCode.RightArrow                    => ("ArrowRight", 39)
              , KeyCode.DownArrow                     => ("ArrowDown", 40)
              , _                                     => (null, 0)
            };
            if (key != null) browser.Press(key, code);
            else if (e.character >= ' ') browser.Type(e.character);
            // Keeps the arrows and Enter from moving the focus.
            focusController?.IgnoreEvent(e);
            e.StopPropagation();
        }
    }
}