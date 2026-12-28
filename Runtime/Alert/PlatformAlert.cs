using System;
using System.Collections.Generic;
using System.Linq;

namespace RiseOn.Platform {
    public enum PlatformAlertActionStyle { Default, Cancel, Destructive }

    public readonly struct PlatformAlertAction {
        public readonly string Label;
        public readonly PlatformAlertActionStyle Style;
        /// <summary>False shows the action without letting the player choose it.</summary>
        public readonly bool Enabled;

        public PlatformAlertAction(string label, PlatformAlertActionStyle style = PlatformAlertActionStyle.Default, bool enabled = true) {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("An alert action needs a label.", nameof(label));
            if (!Enum.IsDefined(typeof(PlatformAlertActionStyle), style)) throw new ArgumentException($"Undefined action style {style}.", nameof(style));
            Label   = label;
            Style   = style;
            Enabled = enabled;
        }
    }

    /// <summary>What a dialog of the device asks.</summary>
    public sealed class PlatformAlert {
        public string Title { get; }
        public string Message { get; }
        public IReadOnlyList<PlatformAlertAction> Actions { get; }

        /// <summary>More than three actions, or a label with a second line, go one under another instead of side by side.</summary>
        internal bool IsList => Actions.Count > 3 || Actions.Any(action => action.Label.Contains('\n'));

        /// <summary>The actions of an Android dialog, from its end to its start: the main one, the cancel one, the one that is left.</summary>
        internal int[] AndroidOrder {
            get {
                var main = Enumerable.Range(0, Actions.Count).OrderBy(i => Actions[i].Style switch {
                    PlatformAlertActionStyle.Default     => 0,
                    PlatformAlertActionStyle.Destructive => 1,
                    _                                    => 2
                }).First();
                return Enumerable.Range(0, Actions.Count).OrderBy(i => i == main ? 0 : Actions[i].Style is PlatformAlertActionStyle.Cancel ? 1 : 2).ToArray();
            }
        }

        public PlatformAlert(string title, string message, IReadOnlyList<PlatformAlertAction> actions) {
            if (actions == null || actions.Count == 0) throw new ArgumentException("An alert needs an action.", nameof(actions));
            var copy = actions.ToArray();
            // A default struct skips the constructor's checks.
            if (copy.Any(action => action.Label == null)) throw new ArgumentException("An alert action needs a label.", nameof(actions));
            if (copy.Count(action => action.Style is PlatformAlertActionStyle.Cancel) > 1) throw new ArgumentException("The devices' dialogs take at most one cancel action.", nameof(actions));
            // Without an enabled action the player could never leave the alert.
            if (!copy.Any(action => action.Enabled)) throw new ArgumentException("An alert needs an enabled action.", nameof(actions));
            Title   = title ?? "";
            Message = message ?? "";
            Actions = Array.AsReadOnly(copy);
        }
    }
}