using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers;
using WViewer.Helpers.UI;

namespace WViewer
{
    public partial class ManualUrlDialog : Form
    {
        private TextBox txtUrl;
        private Button btnOk;
        private Button btnCancel;
        private Label lblHint;

        public string EnteredUrl => txtUrl.Text.Trim();

        public ManualUrlDialog(string currentUrl = "")
        {
            InitializeComponents();
            if (!string.IsNullOrEmpty(currentUrl))
                txtUrl.Text = currentUrl;

            this.AcceptButton = btnOk;
            this.CancelButton = btnCancel;
            ValidateUrl(); // Initiale Validierung
        }

        private void InitializeComponents()
        {
            this.Text = "Enter URL";
            this.Size = new Size(450, 180);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            // Dark Theme für das ganze Form
            this.BackColor = UIStyles.Colors.BackgroundDark;
            this.ForeColor = UIStyles.Colors.TextPrimary;

            // URL Label
            var lblUrl = UIStyles.Labels.CreateNormal("URL:");
            lblUrl.Location = new Point(10, 15);
            lblUrl.Size = new Size(80, 20);

            // TextBox für URL
            txtUrl = UIStyles.TextBoxes.CreateStandard("","example.com or https://...");
            txtUrl.Location = new Point(95, 12);
            txtUrl.Size = new Size(320, 25);
            txtUrl.TextChanged += (s, e) => ValidateUrl();

            // Hint Label
            lblHint = UIStyles.Labels.CreateMuted("");
            lblHint.Location = new Point(95, 45);
            lblHint.Size = new Size(320, 20);
            lblHint.Visible = false;

            // OK Button (Primary)
            btnOk = UIStyles.Buttons.CreatePrimary("OK");
            btnOk.DialogResult = DialogResult.OK;
            btnOk.Location = new Point(240, 90);
            btnOk.Size = new Size(80, 30);

            // Cancel Button (Standard)
            btnCancel = UIStyles.Buttons.CreateStandard("Cancel");
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(330, 90);
            btnCancel.Size = new Size(80, 30);

            this.Controls.AddRange(new Control[] 
            {
                lblUrl, txtUrl, lblHint, btnOk, btnCancel
            });

            // Enter-Taste in TextBox
            txtUrl.KeyPress += (s, e) =>
            {
                if (e.KeyChar == (char)Keys.Enter && btnOk.Enabled)
                {
                    e.Handled = true;
                    btnOk.PerformClick();
                }
            };
        }

        private void ValidateUrl()
        {
            string url = txtUrl.Text.Trim();

            // Leere Eingabe
            if (string.IsNullOrEmpty(url))
            {
                lblHint.Visible = false;
                btnOk.Enabled = false;
                btnOk.BackColor = Color.Gray;
                return;
            }

            // Validiere URL
            var result = UrlValidator.ValidateAndRepairUrl(url);

            if (result.IsValid)
            {
                btnOk.Enabled = true;
                btnOk.BackColor = Color.FromArgb(0, 120, 215);

                // Zeige Hinweis wenn URL repariert wurde
                if (result.RepairedUrl != url)
                {
                    lblHint.Text = $"✓ Will use: {result.RepairedUrl}";
                    lblHint.ForeColor = Color.DarkGreen;
                    lblHint.Visible = true;
                }
                else
                {
                    lblHint.Visible = false;
                }
            }
            else
            {
                lblHint.Visible = false;
                btnOk.Enabled = false;
                btnOk.BackColor = Color.Gray;
            }
        }
    }
}
