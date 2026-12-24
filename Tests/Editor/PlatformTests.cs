using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using RiseOn.Core;
using RiseOn.Platform.Platforms.Editor;

namespace RiseOn.Platform.Tests {
    internal sealed class PlatformTests {
        private FakePlatform platform;
        private IPlatform before;

        [SetUp] public void SetUp() {
            before = PlatformSdk.Installed;
            PlatformSdk.Install(platform = new FakePlatform());
        }

        [TearDown] public void TearDown() { PlatformSdk.Install(before); }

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
        }

        [Test] public async Task AlertWaitsForAScreen() {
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

        private sealed class FakePlatform : IPlatform {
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