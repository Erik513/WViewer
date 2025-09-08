namespace WViewer
{
    partial class MainForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.contextMenuStrip1 = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.btnOpenStream = new System.Windows.Forms.Button();
            this.cmbLayout = new System.Windows.Forms.ComboBox();
            this.pnlLinks = new System.Windows.Forms.TableLayoutPanel();
            this.SuspendLayout();
            // 
            // contextMenuStrip1
            // 
            this.contextMenuStrip1.Name = "contextMenuStrip1";
            this.contextMenuStrip1.Size = new System.Drawing.Size(61, 4);
            // 
            // btnOpenStream
            // 
            this.btnOpenStream.Location = new System.Drawing.Point(631, 12);
            this.btnOpenStream.Name = "btnOpenStream";
            this.btnOpenStream.Size = new System.Drawing.Size(157, 45);
            this.btnOpenStream.TabIndex = 2;
            this.btnOpenStream.Text = "Open Stream";
            this.btnOpenStream.UseVisualStyleBackColor = true;
            // 
            // cmbLayout
            // 
            this.cmbLayout.FormattingEnabled = true;
            this.cmbLayout.Location = new System.Drawing.Point(12, 12);
            this.cmbLayout.Name = "cmbLayout";
            this.cmbLayout.Size = new System.Drawing.Size(191, 21);
            this.cmbLayout.TabIndex = 4;
            // 
            // pnlLinks
            // 
            this.pnlLinks.ColumnCount = 2;
            this.pnlLinks.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.pnlLinks.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.pnlLinks.Location = new System.Drawing.Point(12, 92);
            this.pnlLinks.Name = "pnlLinks";
            this.pnlLinks.RowCount = 2;
            this.pnlLinks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.pnlLinks.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.pnlLinks.Size = new System.Drawing.Size(776, 346);
            this.pnlLinks.TabIndex = 5;
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Controls.Add(this.pnlLinks);
            this.Controls.Add(this.cmbLayout);
            this.Controls.Add(this.btnOpenStream);
            this.Name = "MainForm";
            this.Text = "Form1";
            this.ResumeLayout(false);

        }

        #endregion
        private System.Windows.Forms.ContextMenuStrip contextMenuStrip1;
        private System.Windows.Forms.Button btnOpenStream;
        private System.Windows.Forms.ComboBox cmbLayout;
        private System.Windows.Forms.TableLayoutPanel pnlLinks;
    }
}

