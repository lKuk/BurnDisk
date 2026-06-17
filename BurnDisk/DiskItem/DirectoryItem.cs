using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using IMAPI2.Interop;
using System.Drawing;

namespace IMAPI2.DiskItem
{
    /// <summary>
    /// Каталог для записи на диск
    /// </summary>
    class DirectoryItem : IDiskItem
    {
        // список добавляемых элементов
        private List<IDiskItem> m_diskItems = new List<IDiskItem>();

        /// <summary>
        /// Конструктор
        /// </summary>
        public DirectoryItem(string path)
        {
            // Проверяем путь к каталогу
            if (!Directory.Exists(path))
                throw new FileNotFoundException("Добавляемая папка не найдена.", path);

            // Определить директорию
            m_path = path;
            DirectoryInfo directoryInfo = new DirectoryInfo(m_path);
            m_displayName = directoryInfo.Name;

            // Получить все файлы в директории
            string[] files = Directory.GetFiles(m_path);
            for (int i = 0; i < files.Length; i++)
                m_diskItems.Add(new FileItem(files[i]));

            // Получить все директории в директории
            string[] directories = Directory.GetDirectories(m_path);
            for (int i = 0; i < directories.Length; i++)
                m_diskItems.Add(new DirectoryItem(directories[i]));

            // Получить изображение директории
            SHFILEINFO shinfo = new SHFILEINFO();
            IntPtr hImg = Win32.SHGetFileInfo(m_path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), Win32.SHGFI_ICON | Win32.SHGFI_SMALLICON);

            if (shinfo.hIcon != null)
            {
                // Получить иконку из структуры shinfo
                IconConverter imageConverter = new IconConverter();
                Icon icon = Icon.FromHandle(shinfo.hIcon);
                try
                {
                    m_imageIcon = (Image)imageConverter.ConvertTo(icon, typeof(Image));
                }
                catch (Exception)
                {
                }
                Win32.DestroyIcon(shinfo.hIcon);
            }
        }

        /// <summary>
        /// Размер на диске
        /// </summary>
        public Int64 SizeOnDisc
        {
            get
            {
                Int64 totalSize = 0;
                for (int i = 0; i < m_diskItems.Count; i++)
                    totalSize += m_diskItems[i].SizeOnDisc;
                return totalSize;
            }
        }

        /// <summary>
        /// Путь к директории для записи на диск
        /// </summary>
        public string Path
        {
            get
            {
                return m_path;
            }
        }
        private string m_path;

        /// <summary>
        /// Иконка директории
        /// </summary>
        public Image ImageIcon
        {
            get
            {
                return m_imageIcon;
            }
        }
        private Image m_imageIcon = null;

        /// <summary>
        /// Отображаемое имя
        /// </summary>
        public string DisplayName
        {
            get
            {
                return m_displayName;
            }
        }
        private string m_displayName;

        /// <summary>
        /// Добавление в корневую директорию для записи
        /// </summary>
        public bool AddToFileSystem(IFsiDirectoryItem rootItem)
        {
            try
            {
                rootItem.AddTree(m_path, true);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка добавления папки", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        /// <summary>
        /// Преобразовать к строке
        /// </summary>
        public override string ToString()
        {
            return m_displayName;
        }
    }
}
