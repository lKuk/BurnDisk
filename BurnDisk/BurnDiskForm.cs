using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace BurnDisk
{
    public partial class BurnDiskForm : Form
    {
        /// <summary>
        /// Конструктор формы
        /// </summary>
        public BurnDiskForm()
        {
            InitializeComponent();
        }

        /// <summary>
        ///  Добавить файл для записи на диск
        /// </summary>
        public void AddFileBurn(string directoryPath)
        {
            burnDiskUC1.AddFileBurn(directoryPath);
        }

        /// <summary>
        ///  Добавить директорию для записи на диск
        /// </summary>
        public void AddDirectoryBurn(string directoryPath)
        {
            burnDiskUC1.AddDirectoryBurn(directoryPath);
        }

        private void burnDiskUC1_Load(object sender, EventArgs e)
        {

        }
       
    }
}
