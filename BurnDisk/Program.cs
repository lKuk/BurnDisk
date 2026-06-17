using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace BurnDisk
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // запуск приложения
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new BurnDiskForm());
        }
    }
}
