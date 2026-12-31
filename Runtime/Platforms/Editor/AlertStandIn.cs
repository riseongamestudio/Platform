using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>UIKit's alert, or the Material dialog that this pack draws on Android.</summary>
    internal sealed class AlertStandIn : PlatformStandIn {
        private readonly PlatformAlert alert;
        private readonly UniTaskCompletionSource<int> chosen = new();

        internal AlertStandIn(PlatformAlert alert) { this.alert = alert; }

        protected override Place Position => Place.Center;
        protected override float Width => Look.IsIOS ? 320 : 560;
        protected override float Dim => DimOf(Look);
        protected override Color Background => CardOf(Look);

        private protected override bool ScrollsToFit => !Look.IsIOS;

        internal static float DimOf(PlatformLook look) => !look.IsIOS ? .6f : look.IsDark ? .48f : .2f;
        internal static Color CardOf(PlatformLook look) => !look.IsIOS ? PlatformColors.Default(false, look.IsDark).SurfaceContainerHigh : look.IsDark ? new Color(.12f, .12f, .13f) : new Color(.97f, .97f, .98f);

        internal async UniTask<int> AskAsync(CancellationToken token) {
            using var cancel = token.Register(() => {
                if (chosen.TrySetCanceled(token)) Close();
            });
            ShowAsync().Forget();
            return await chosen.Task;
        }

        protected override VisualElement Draw() => Look.IsIOS ? DrawIOS() : DrawAndroid();

        private VisualElement DrawIOS() {
            var card = Column(Text(alert.Title, 17, Look.Ink, true), Text(alert.Message, 15, Look.Muted));
            var stacked = alert.IsList || alert.Actions.Count != 2;
            Pad(card, 16, 16);
            foreach (var text in card.Children()) text.style.marginLeft = text.style.marginRight = 14;
            card[0].style.marginTop = 8;
            card[1].style.marginTop = 6;
            card[1].style.display = alert.Message.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var actions = new VisualElement();
            actions.style.flexDirection = stacked ? FlexDirection.Column : FlexDirection.Row;
            actions.style.justifyContent = Justify.Center;
            actions.style.marginTop = 12;
            card.Add(actions);
            if (!stacked) StackWhenCramped(actions, FlexDirection.ColumnReverse);
            foreach (var index in Order(alert, true)) {
                var action = alert.Actions[index];
                var color = action.Style is PlatformAlertActionStyle.Destructive ? Look.Warning : Look.Ink;
                var button = Button(action.Label.Replace("\n", " · "), 17, color, Look.Button, 48, 24, () => {
                    if (chosen.TrySetResult(index)) Close();
                });
                button.SetEnabled(action.Enabled);
                button.style.opacity = action.Enabled ? 1 : .4f;
                button.style.marginTop = 8;
                if (!stacked) {
                    button.style.flexGrow = 1;
                    button.style.flexBasis = 0;
                    if (actions.childCount > 0) button.style.marginLeft = 8;
                }
                actions.Add(button);
            }
            return card;
        }

        private VisualElement DrawAndroid() {
            var colors = PlatformColors.Default(false, Look.IsDark);
            var title = new Label(alert.Title);
            PlatformDialogStyle.Title(title, colors);
            title.style.display = alert.Title.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var body = new Label(alert.Message);
            PlatformDialogStyle.Body(body, colors);
            body.style.marginTop = alert.Title.Length > 0 && alert.Message.Length > 0 ? 16 : 0;
            var scroll = PlatformDialogStyle.Scroll(title, body);
            var actions = Row();
            var mainIndex = alert.AndroidOrder[0];
            Button main = null;
            Button cancel = null;
            foreach (var index in Order(alert, false)) {
                var action = alert.Actions[index];
                var role = action.Style is PlatformAlertActionStyle.Destructive ? PlatformDialogStyle.ButtonRole.Destructive : index == mainIndex ? PlatformDialogStyle.ButtonRole.Main : PlatformDialogStyle.ButtonRole.Other;
                var button = PlatformDialogStyle.Button(action.Label, () => {
                    if (chosen.TrySetResult(index)) Close();
                }, colors, role);
                button.SetEnabled(action.Enabled);
                button.style.opacity = action.Enabled ? 1 : .38f;
                if (index == mainIndex) main = button;
                if (action.Style is PlatformAlertActionStyle.Cancel) cancel = button;
                actions.Add(button);
            }
            PlatformDialogStyle.Actions(actions, main, cancel, alert.IsList);
            var card = Column(scroll, actions);
            PlatformDialogStyle.Card(card, colors);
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