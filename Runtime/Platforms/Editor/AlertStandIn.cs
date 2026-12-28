using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>UIKit's alert, or Android's dialog.</summary>
    internal sealed class AlertStandIn : PlatformStandIn {
        private readonly PlatformAlert alert;
        private readonly UniTaskCompletionSource<int> chosen = new();

        internal AlertStandIn(PlatformAlert alert) { this.alert = alert; }

        protected override Place Position => Place.Center;
        protected override float Width => Look.IsIOS ? 320 : 350;
        protected override float Dim => DimOf(Look);
        protected override Color Background => CardOf(Look);

        internal static float DimOf(PlatformLook look) => !look.IsIOS ? .6f : look.IsDark ? .48f : .2f;
        internal static Color CardOf(PlatformLook look) => look.IsDark ? new Color(.12f, .12f, .13f) : new Color(.97f, .97f, .98f);

        internal async UniTask<int> AskAsync(CancellationToken token) {
            using var cancel = token.Register(() => {
                if (chosen.TrySetCanceled(token)) Close();
            });
            ShowAsync().Forget();
            return await chosen.Task;
        }

        protected override VisualElement Draw() {
            var ios     = Look.IsIOS;
            var card    = Column(Text(alert.Title, ios ? 17 : 20, Look.Ink, true), Text(alert.Message, ios ? 15 : 16, ios ? Look.Muted : Look.Ink));
            var inset   = ios ? 14 : 8;
            var stacked = alert.IsList || ios && alert.Actions.Count != 2;
            Pad(card, 16, ios ? 16 : 20);
            foreach (var text in card.Children()) text.style.marginLeft = text.style.marginRight = inset;
            card[0].style.marginTop = 8;
            card[1].style.marginTop = 6;
            card[1].style.display   = alert.Message.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var actions = new VisualElement();
            actions.style.flexDirection  = stacked ? FlexDirection.Column : FlexDirection.Row;
            actions.style.justifyContent = ios ? Justify.Center : Justify.FlexEnd;
            actions.style.marginTop      = 12;
            card.Add(actions);
            // Android puts the buttons one under another as soon as they do not fit side by side, with the main one on top.
            if (!ios && !stacked) actions.RegisterCallback<GeometryChangedEvent>(_ => {
                if (actions.Children().Sum(button => button.layout.width) <= actions.layout.width + 1) return;
                actions.style.flexDirection = FlexDirection.ColumnReverse;
                actions.style.alignItems    = Align.FlexEnd;
                foreach (var button in actions.Children()) button.style.marginRight = 0;
            });
            if (ios && !stacked) StackWhenCramped(actions, FlexDirection.ColumnReverse);
            foreach (var index in Order(alert, ios)) {
                var action = alert.Actions[index];
                var color  = action.Style is PlatformAlertActionStyle.Destructive ? Look.Warning : ios ? Look.Ink : Look.IsDark ? new Color(.71f, .77f, 1) : new Color(.29f, .36f, .55f);
                // As ROPlatform.mm does: UIKit gives an action one line.
                var label  = ios ? action.Label.Replace("\n", " · ") : action.Label;
                var button = Button(label, ios ? 17 : 14, color, ios ? Look.Button : Color.clear, 48, 24, () => {
                    if (chosen.TrySetResult(index)) Close();
                });
                button.SetEnabled(action.Enabled);
                button.style.opacity   = action.Enabled ? 1 : .4f;
                button.style.marginTop = ios ? 8 : 0;
                if (!ios) {
                    Pad(button, 8, 0);
                    button.style.flexShrink = 0;
                    // Of three, the last one stands apart at the start.
                    if (!stacked && alert.Actions.Count == 3 && actions.childCount == 0) button.style.marginRight = StyleKeyword.Auto;
                }
                // Android keeps the cancel action of a list in its usual corner.
                if (!ios && stacked && action.Style is PlatformAlertActionStyle.Cancel) button.style.alignSelf = Align.FlexEnd;
                if (ios && !stacked) {
                    button.style.flexGrow  = 1;
                    button.style.flexBasis = 0;
                    if (actions.childCount > 0) button.style.marginLeft = 8;
                }
                actions.Add(button);
            }
            return card;
        }

        /// <summary>iOS puts its two buttons one under another when a label does not fit in half the card.</summary>
        internal static void StackWhenCramped(VisualElement actions, FlexDirection direction) {
            actions.RegisterCallback<GeometryChangedEvent>(_ => {
                if (actions.style.flexDirection == direction) return;
                var buttons = actions.Children().Cast<Button>().ToArray();
                var room    = actions.layout.width / 2 - 20;
                if (buttons.All(button => button.MeasureTextSize(button.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x <= room)) return;
                actions.style.flexDirection = direction;
                actions.style.alignItems    = Align.Stretch;
                foreach (var button in buttons) {
                    button.style.flexBasis  = StyleKeyword.Auto;
                    button.style.marginLeft = 0;
                    button.style.marginTop  = button == buttons[direction is FlexDirection.Column ? 0 : ^1] ? 0 : 8;
                }
            });
        }

        /// <summary>Where each system puts the actions, first to last.</summary>
        internal static IReadOnlyList<int> Order(PlatformAlert alert, bool ios) {
            var all = Enumerable.Range(0, alert.Actions.Count).ToArray();
            if (alert.IsList || ios && all.Length != 2) return all.OrderBy(IsCancel).ToArray();
            if (ios) return all.OrderByDescending(IsCancel).ToArray();

            return alert.AndroidOrder.Reverse().ToArray();

            bool IsCancel(int index) => alert.Actions[index].Style is PlatformAlertActionStyle.Cancel;
        }
    }
}