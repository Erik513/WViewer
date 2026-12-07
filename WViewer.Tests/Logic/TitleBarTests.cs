using System;
using System.IO;
using WViewer.Data.Repositories;
using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class TitleBarTests
    {
        [Fact]
        public void TheTopEdgeBringsTheBarAndItStaysWhileThePointerIsOnIt()
        {
            var bar = new TitleBarAutoHide();
            Assert.False(bar.Update(20, 32, 0));
            // Only passing the edge does nothing, resting there does.
            Assert.False(bar.Update(2, 32, 100));
            Assert.True(bar.Update(2, 32, 100 + TitleBarAutoHide.RevealDelayMs));
            Assert.True(bar.Update(25, 32, 5000));
            Assert.True(bar.Update(200, 32, 5100));
            Assert.False(bar.Update(null, 32, 5000 + TitleBarAutoHide.HideDelayMs));
        }

        [Fact]
        public void BothViewSettingsAreRememberedIndependently()
        {
            string path = Path.Combine(Path.GetTempPath(), "wviewer-" + Guid.NewGuid() + ".txt");
            try
            {
                var store = new ViewSettingsStore(path);
                store.SaveHideTitleBar(true);
                store.SaveFullscreenTarget(FullscreenTarget.Window);
                Assert.True(store.LoadHideTitleBar());
                Assert.Equal(FullscreenTarget.Window, store.LoadFullscreenTarget());
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
