using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Platform.Editor {
    [InitializeOnLoad]
    internal static class PlatformActionRegistration {
        static PlatformActionRegistration() {
            Revision.RegisterContext("platform.inline-install", () => InlineInstall.Game + InlineInstall.IsConfirmed);
            var actions = new List<ICoreAction>();
            ProviderRegistry.Register<InlineInstallInput>(new InlineInstallAction(), actions);
            ProviderRegistry.Register(new PlatformIssueProvider(), actions.ToArray());
        }
    }

    internal sealed class PlatformIssueProvider : IIssueProvider {
        public string Id => "platform";
        public string DisplayName => "RiseOn Platform";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) => SettingsIssueProjection.DescribeAll(Id, PlatformChecks.Issues());
    }

    [Serializable]
    internal sealed class InlineInstallInput {
        [JsonProperty(Required = Required.Always)] public bool on;
    }

    /// <summary>The settings page's checkbox, for the CLI.</summary>
    internal sealed class InlineInstallAction : ICoreAction {
        public ActionDescriptor Descriptor { get; } = new() {
            id = "platform.inline-install.confirm", headless = true, kind = ActionKind.Mutation,
            description = "Record that a developer turned Inline install on, or off, for this game in the Play Console. Only the developer can know it: ask, never assume",
            sideEffects = "Changes ProjectSettings/RiseOnPlatform.asset"
        };

        public ActionPlan Preview(string inputJson) {
            ActionInput.Parse<InlineInstallInput>(inputJson);
            return new ActionPlan { actionId = Descriptor.id, inputJson = inputJson, revision = Revision.Current() };
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan == null || plan.actionId != Descriptor.id || plan.revision != expectedRevision || plan.revision != Revision.Current()) return new ActionResult { status = "stalePlan", errorCode = "stalePlan" };

            var on = ActionInput.Parse<InlineInstallInput>(plan.inputJson).on;
            if (on == InlineInstall.IsConfirmed) return new ActionResult { status = "noOp" };

            IssueService.RequireMutation();
            InlineInstall.IsConfirmed = on;
            return new ActionResult { status = "applied", changed = true };
        }
    }
}