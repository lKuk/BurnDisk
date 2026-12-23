namespace BurnDisk
{
    partial class BurnDiskForm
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(BurnDiskForm));
            this.burnDiskUC1 = new BurnDisk.BurnDiskUC();
            this.SuspendLayout();
            // 
            // burnDiskUC1
            // 
            this.burnDiskUC1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.burnDiskUC1.Location = new System.Drawing.Point(0, 0);
            this.burnDiskUC1.MinimumSize = new System.Drawing.Size(0, 0);
            this.burnDiskUC1.Name = "burnDiskUC1";
            this.burnDiskUC1.Size = new System.Drawing.Size(1030, 660);
            this.burnDiskUC1.TabIndex = 0;
            this.burnDiskUC1.Load += new System.EventHandler(this.burnDiskUC1_Load);
            // 
            // BurnDiskForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 18F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Font = new System.Drawing.Font("Segoe UI", 10.5F);
            this.ClientSize = new System.Drawing.Size(1030, 660);
            this.Controls.Add(this.burnDiskUC1);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MinimumSize = new System.Drawing.Size(840, 570);
            this.Name = "BurnDiskForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "BurnDisk";
            this.ResumeLayout(false);

        }

        #endregion

        private BurnDiskUC burnDiskUC1;


    }
}