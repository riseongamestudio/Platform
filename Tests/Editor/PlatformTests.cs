using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Core;
using RiseOn.Platform.Platforms.Editor;
using UnityEngine;
using UnityEngine.TestTools;

namespace RiseOn.Platform.Tests {
    internal sealed class PlatformTests {
        private FakePlatform platform;
        private IPlatform before;

        [SetUp] public void SetUp() {
            before = PlatformSdk.Installed;
            PlatformSdk.Install(platform = new FakePlatform());
        }

        [TearDown] public void TearDown() { PlatformSdk.Install(before); }

        [Test] public async Task ColorObserversReceiveChangesAndCanUnsubscribe() {
            var source = PlatformColors.Default(false, false);
            var beforeReader = PlatformSdk.ReadColors;
            var calls = 0;
            var observed = default(PlatformColors);
            void Changed(PlatformColors value) { calls++; observed = value; }
            PlatformSdk.ReadColors = () => source;
            PlatformSdk.ColorsChanged += Changed;
            try {
                source = PlatformColors.Default(false, true);
                for (var i = 0; i < 100 && calls == 0; i++) await Task.Delay(10);
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(observed.Equals(source), Is.True);
                PlatformSdk.ColorsChanged -= Changed;
                source = PlatformColors.Default(false, false);
                await Task.Delay(300);
                Assert.That(calls, Is.EqualTo(1));
            } finally {
                PlatformSdk.ColorsChanged -= Changed;
                PlatformSdk.ReadColors = beforeReader;
            }
        }

        [Test] public void AndroidDefaultsUseAospSemanticRoles() {
            var light = PlatformColors.Default(false, false);
            var dark = PlatformColors.Default(false, true);
            Assert.That(UnityEngine.ColorUtility.ToHtmlStringRGB(light.Primary), Is.EqualTo("445E91"));
            Assert.That(UnityEngine.ColorUtility.ToHtmlStringRGB(dark.Primary), Is.EqualTo("ADC6FF"));
            Assert.That(UnityEngine.ColorUtility.ToHtmlStringRGB(light.SurfaceContainerHigh), Is.EqualTo("E9E7EC"));
            Assert.That(UnityEngine.ColorUtility.ToHtmlStringRGB(dark.SurfaceContainerHigh), Is.EqualTo("292A2D"));
            Assert.That(light.Equals(PlatformColors.Default(false, false)), Is.True);
            Assert.That(light.Equals(dark), Is.False);
        }

        [Test] public void AndroidAlertKeepsActionsOutsideTheTextScroller() {
            var alert = new PlatformAlert("Title", new string('x', 10000), new[] { new PlatformAlertAction("Continue") });
            var tree = new AlertStandIn(alert).Render(new PlatformLook(false, false));
            var scroll = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.ScrollView>(tree);
            var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(tree);
            Assert.That(scroll, Is.Not.Null);
            Assert.That(scroll.Contains(button), Is.False);
        }

        [Test] public void MaterialActionsStackMainFirstAndCancelLast() {
            var colors = PlatformColors.Default(false, false);
            var cancel = PlatformDialogStyle.Button("Cancel", () => { }, colors);
            var other = PlatformDialogStyle.Button("Another choice", () => { }, colors);
            var main = PlatformDialogStyle.Button("Continue", () => { }, colors, PlatformDialogStyle.ButtonRole.Main);
            var row = new UnityEngine.UIElements.VisualElement();
            row.Add(cancel);
            row.Add(other);
            row.Add(main);
            PlatformDialogStyle.Actions(row, main, cancel, true);
            Assert.That(row[0], Is.SameAs(main));
            Assert.That(row[2], Is.SameAs(cancel));
            Assert.That(main.style.height.value.value, Is.EqualTo(48));
        }

        [Test] public void AlertsRefuseWhatADeviceCannotShow() {
            var cancel = new PlatformAlertAction("Later", PlatformAlertActionStyle.Cancel);
            Assert.Throws<ArgumentException>(() => new PlatformAlert("t", "m", new PlatformAlertAction[1]));
            Assert.Throws<ArgumentException>(() => new PlatformAlert("t", "m", new[] { cancel, cancel }));
            Assert.Throws<ArgumentException>(() => new PlatformAlert("t", "m", new[] { new PlatformAlertAction("1", enabled: false) }));
        }

        [Test] public void ActionsStandWhereEachSystemPutsThem() {
            var row = new PlatformAlert("t", "m", new[] { new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel), new PlatformAlertAction("Delete", PlatformAlertActionStyle.Destructive), new PlatformAlertAction("Continue") });
            CollectionAssert.AreEqual(new[] { 1, 2, 0 }, AlertStandIn.Order(row, true));
            CollectionAssert.AreEqual(new[] { 1, 0, 2 }, AlertStandIn.Order(row, false));
            var pair = new PlatformAlert("t", "m", new[] { new PlatformAlertAction("Update"), new PlatformAlertAction("Later", PlatformAlertActionStyle.Cancel) });
            CollectionAssert.AreEqual(new[] { 1, 0 }, AlertStandIn.Order(pair, true));
            CollectionAssert.AreEqual(new[] { 1, 0 }, AlertStandIn.Order(pair, false));
            var loss = new PlatformAlert("t", "m", new[] { new PlatformAlertAction("Delete", PlatformAlertActionStyle.Destructive), new PlatformAlertAction("Cancel", PlatformAlertActionStyle.Cancel) });
            CollectionAssert.AreEqual(new[] { 1, 0 }, AlertStandIn.Order(loss, false));
        }

        [Test] public async Task AlertWaitsForAScreen() {
            AssumeTimePasses();
            platform.Answers.Enqueue(-1);
            platform.Answers.Enqueue(1);
            Assert.That(await PlatformSdk.ShowAlertAsync(new PlatformAlert("t", "m", new[] { new PlatformAlertAction("1"), new PlatformAlertAction("2") })), Is.EqualTo(1));
        }

        [Test] public async Task SecondCallWaitsForTheOpenPage() {
            var first  = PlatformSdk.OpenWebPageAsync("https://example.com").AsTask();
            var second = PlatformSdk.OpenStorePageAsync().AsTask();
            Assert.That(platform.Opened, Is.EqualTo(1));
            Assert.That(PlannedLeave.IsActive, Is.True);
            platform.Page.TrySetResult(null);
            Assert.That((await first).Code, Is.EqualTo(PlatformCode.Closed));
            Assert.That((await second).Code, Is.EqualTo(PlatformCode.Closed));
            Assert.That(PlannedLeave.IsActive, Is.False);
        }

        [Test] public async Task CancelingLeavesThePageOpenAndMarked() {
            using var cancel = new CancellationTokenSource();
            var page = PlatformSdk.OpenWebPageAsync("https://example.com", cancel.Token).AsTask();
            cancel.Cancel();
            try {
                await page;
                Assert.Fail("A canceled wait must throw.");
            } catch (OperationCanceledException) { }
            Assert.That(PlannedLeave.IsActive, Is.True);
            platform.Page.TrySetResult("No browser.");
            Assert.That(PlannedLeave.IsActive, Is.False);
        }

        [Test] public void LeavesAreMarkedBeforeTheScreenOpens() {
            var marked = false;
            PlatformSdk.LeaveAsync(() => marked = PlannedLeave.IsActive).Forget();
            Assert.That(marked, Is.True);
            Assert.Throws<ArgumentException>(() => PlatformSdk.OpenWebPageAsync("mailto:a@example.com").Forget());
        }

        [Test] public async Task RestartWaitsForThePlayer() {
            AssumeTimePasses();
            platform.Answers.Enqueue(-1);
            var saves   = 0;
            var restart = PlatformSdk.RestartAppAsync("t", "m", "Restart", () => {
                ++saves;
                throw new InvalidOperationException("The disk is full.");
            }).AsTask();
            LogAssert.Expect(LogType.Exception, new Regex("The disk is full."));
            Assert.That(saves, Is.Zero, "Progress saved behind the dialog must still count.");
            Assert.That(platform.Restarts, Is.Zero);
            platform.Answers.Enqueue(0);
            for (var i = 0; i < 200 && platform.Restarts == 0; i++) await Task.Delay(10);
            Assert.That(platform.Restarts, Is.EqualTo(1), "A failed save must not leave the player in the dialog.");
            Assert.That(saves, Is.EqualTo(1));
            Assert.That(restart.IsCompleted, Is.False);
        }

        // UniTask's clock stands still in Edit mode while scripts wait to compile, as after a test that wrote some.
        private static void AssumeTimePasses() { Assume.That(UnityEditor.EditorApplication.isCompiling, Is.False); }

        private sealed class FakePlatform : IPlatform {
            internal int Restarts;
            public void Restart(string reopen) { ++Restarts; }
            internal readonly Queue<int> Answers = new();
            internal readonly UniTaskCompletionSource<string> Page = new();
            internal int Opened;

            public bool IsIOS => false;
            public bool IsDark => false;
            public UniTask<int> ShowAlertAsync(PlatformAlert alert, CancellationToken token) => UniTask.FromResult(Answers.Dequeue());
            public UniTask<string> OpenWebPageAsync(string url) {
                Opened++;
                return Page.Task;
            }
            public UniTask<string> OpenStorePageAsync() => OpenWebPageAsync(null);
            public UniTask LeaveAsync(Action open) {
                open();
                return UniTask.CompletedTask;
            }
            public void ObservePlayer(Action<bool, long> changed) { }
        }
    }
}