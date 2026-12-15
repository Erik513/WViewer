using System;
using System.Threading;
using System.Windows.Forms;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class WheelGuardTests
    {
        private const int WM_MOUSEWHEEL = 0x020A;

        [Fact]
        public void TheWheelDoesNotChooseAnotherEntryOfAClosedList() => OnForm((form, combo, box) =>
        {
            var message = Message.Create(combo.Handle, WM_MOUSEWHEEL, new IntPtr(-120 << 16), IntPtr.Zero);

            Assert.True(WheelGuard.PreFilter(ref message));
            Assert.Equal(0, combo.SelectedIndex);
        });

        [Fact]
        public void TheWheelOverOtherControlsIsLeftAlone() => OnForm((form, combo, box) =>
        {
            var message = Message.Create(box.Handle, WM_MOUSEWHEEL, new IntPtr(-120 << 16), IntPtr.Zero);

            Assert.False(WheelGuard.PreFilter(ref message));
        });

        private static void OnForm(Action<Form, ComboBox, TextBox> check)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    {
                        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                        combo.Items.AddRange(new object[] { "A", "B", "C" });
                        combo.SelectedIndex = 0;
                        var box = new TextBox();
                        form.Controls.Add(combo);
                        form.Controls.Add(box);
                        form.Show();
                        check(form, combo, box);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
