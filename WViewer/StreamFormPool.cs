using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace WViewer
{
    public class StreamFormPool
    {
        public static WViewerForm CreateStreamForm(string url)
        {
            var form = new WViewerForm(url);
            form.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    // Drag nur starten, wenn Maus auf Form gedrückt wird
                    form.DoDragDrop(form, DragDropEffects.Move);
                }
            };
            return form;
        }
    }
}
