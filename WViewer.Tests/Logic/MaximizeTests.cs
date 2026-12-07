using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class MaximizeTests
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [Fact]
        public void TheMaximizedWindowCoversTheWholeScreenOnlyWhenAskedTo()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                IntPtr info = Marshal.AllocHGlobal(40);
                try
                {
                    var layouts = new StreamLayoutService();
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts,
                        new PresetService(new InMemoryPresetRepository(), layouts),
                        StreamPreset.CreateEmptyStartupPreset(), new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        // The field, not the setting: a test must not change what the user has chosen.
                        var covers = type.GetField("maximizeCoversTaskbar", BindingFlags.Instance | BindingFlags.NonPublic);
                        covers.SetValue(form, true);
                        for (int offset = 0; offset < 40; offset += 4)
                            Marshal.WriteInt32(info, offset, 0);
                        SendMessage(form.Handle, 0x0024, IntPtr.Zero, info);

                        var screen = Screen.FromHandle(form.Handle).Bounds;
                        Assert.Equal(screen.Width, Marshal.ReadInt32(info, 8));
                        Assert.Equal(screen.Height, Marshal.ReadInt32(info, 12));
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { Marshal.FreeHGlobal(info); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
