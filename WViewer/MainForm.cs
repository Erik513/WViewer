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
using FolderSync;

namespace WViewer
{
    public partial class MainForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        private List<string> streamUrls = new List<string>();
        public MainForm()
        {
            InitializeComponent();
            this.CenterToScreen();
            cmbLayout.Items.AddRange(new string[]
            {
                "1x1", "1x2", "2x1", "2x2", "2x3", "3x2",
                "3x3", "1x3", "3x1", "4x1", "1x4", "4x2",
                "2x4", "4x3", "3x4", "4x4"
            });
            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;
            btnOpenStream.Click += btnOpenStream_Click;
            btnClose.Click += (s, e) => this.Close();
            draggableControl = new DraggableControl(lblTitle);
            btnRight.Click += btnRotateClockwise_Click;
            btnLeft.Click += btnRotateCounterClockwise_Click;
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
                case "2x1": rows = 2; cols = 1; break;
                case "2x2": rows = 2; cols = 2; break;
                case "2x3": rows = 2; cols = 3; break;
                case "3x2": rows = 3; cols = 2; break;
                case "3x3": rows = 3; cols = 3; break;
                case "1x3": rows = 1; cols = 3; break;
                case "3x1": rows = 3; cols = 1; break;
                case "4x1": rows = 4; cols = 1; break;
                case "1x4": rows = 1; cols = 4; break;
                case "4x2": rows = 4; cols = 2; break;
                case "2x4": rows = 2; cols = 4; break;
                case "4x3": rows = 4; cols = 3; break;
                case "3x4": rows = 3; cols = 4; break;
                case "4x4": rows = 4; cols = 4; break;
            }
            GenerateLinkCells(rows, cols);
        }
        private void GenerateLinkCells(int rows, int cols)
        {
            // 1️⃣ Vorherige Werte sichern
            string[,] previousValues = new string[pnlLinks.RowCount, pnlLinks.ColumnCount];
            for (int i = 0; i < pnlLinks.Controls.Count; i++)
            {
                var txtBox = pnlLinks.Controls[i] as TextBox;
                if (txtBox != null)
                {
                    int col = pnlLinks.GetColumn(txtBox);
                    int row = pnlLinks.GetRow(txtBox);
                    previousValues[row, col] = txtBox.Text;
                }
            }

            // 2️⃣ Alte Controls entfernen
            pnlLinks.Controls.Clear();
            pnlLinks.RowStyles.Clear();
            pnlLinks.ColumnStyles.Clear();
            pnlLinks.RowCount = rows;
            pnlLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                pnlLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                pnlLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            // 3️⃣ Neue TextBoxen erstellen und alte Werte wieder einsetzen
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

                    // Alten Wert wieder einfügen, falls vorhanden
                    if (r < previousValues.GetLength(0) && c < previousValues.GetLength(1))
                    {
                        txt.Text = previousValues[r, c] ?? "";
                    }

                    pnlLinks.Controls.Add(txt, c, r);
                }
            }
        }
        private void btnRotateClockwise_Click(object sender, EventArgs e)
        {
            RotateLinksLinear(true); // im Uhrzeigersinn
        }

        private void btnRotateCounterClockwise_Click(object sender, EventArgs e)
        {
            RotateLinksLinear(false); // gegen den Uhrzeigersinn
        }

        private void RotateLinksLinear(bool clockwise)
        {
            int count = pnlLinks.Controls.Count;
            if (count == 0) return;

            // Werte sammeln
            List<string> values = new List<string>();
            foreach (Control ctrl in pnlLinks.Controls)
            {
                if (ctrl is TextBox txt)
                    values.Add(txt.Text);
            }

            // Rotation
            if (clockwise)
            {
                // letztes nach vorne
                var last = values[count - 1];
                values.RemoveAt(count - 1);
                values.Insert(0, last);
            }
            else
            {
                // erstes nach hinten
                var first = values[0];
                values.RemoveAt(0);
                values.Add(first);
            }

            // wieder zuweisen
            int i = 0;
            foreach (Control ctrl in pnlLinks.Controls)
            {
                if (ctrl is TextBox txt)
                {
                    txt.Text = values[i];
                    i++;
                }
            }
        }
    }
}
