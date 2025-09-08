using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using HtmlAgilityPack;
using System.Net.Http;

namespace WViewer
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
            cmbLayout.Items.AddRange(new string[] { "1", "1x2", "2x2" });
            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;
            btnOpenStream.Click += btnOpenStream_Click;
            GenerateLinkCells(1, 1);
        }
        private void btnOpenStream_Click(object sender, EventArgs e)
        {
            int rows = pnlLinks.RowCount;
            int cols = pnlLinks.ColumnCount;

            List<string> urls = new List<string>();
            foreach (Control ctrl in pnlLinks.Controls)
            {
                if (ctrl is TextBox txt && !string.IsNullOrWhiteSpace(txt.Text))
                    urls.Add(txt.Text.Trim());
            }

            if (urls.Count == 0)
            {
                MessageBox.Show("Bitte mindestens einen Link eintragen.");
                return;
            }

            var layoutForm = new LayoutForm(rows, cols, urls);
            layoutForm.Show();
        }
        private void CmbLayout_SelectedIndexChanged(object sender, EventArgs e)
        {
            int rows = 1, cols = 1;
            switch (cmbLayout.SelectedItem.ToString())
            {
                case "1x1": rows = 1; cols = 1; break;
                case "1x2": rows = 1; cols = 2; break;
                case "2x2": rows = 2; cols = 2; break;
            }
            GenerateLinkCells(rows, cols);
        }
        private void GenerateLinkCells(int rows, int cols)
        {
            pnlLinks.Controls.Clear();
            pnlLinks.RowStyles.Clear();
            pnlLinks.ColumnStyles.Clear();
            pnlLinks.RowCount = rows;
            pnlLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                pnlLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                pnlLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var txt = new TextBox
                    {
                        Dock = DockStyle.Fill,
                        Multiline = true,
                        Font = new Font("Segoe UI", 10)
                    };
                    pnlLinks.Controls.Add(txt, c, r);
                }
            }
        }
    }
}
