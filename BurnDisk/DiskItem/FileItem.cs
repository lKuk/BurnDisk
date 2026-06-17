using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows.Forms;
using IMAPI2.Interop;
using System.Drawing;

namespace IMAPI2.DiskItem
{
    /// <summary>
    /// Файл для записи на диск
    /// </summary>
    class FileItem : IDiskItem
    {
        // Размер файла
        private Int64 m_fileLength = 0;
        // Размер сктора
        private const Int64 m_SectorSize = 2048;

        /// <summary>
        /// Конструктор
        /// </summary>
        public FileItem(string path)
        {
            // Проверяем путь к файлу
            if (!File.Exists(path))
                throw new FileNotFoundException("Добавляемый файл не найден.", path);

            // Определить файл
            m_path = path;
            FileInfo fileInfo = new FileInfo(path);
            m_displayName = fileInfo.Name;
            m_fileLength = fileInfo.Length;

            // Получить изображение файла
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
                if (m_fileLength > 0)
                {
                    return ((m_fileLength / m_SectorSize) + 1) * m_SectorSize;
                }
                return 0;
            }
        }

        /// <summary>
        /// Путь к файлу для записи на диск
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
        /// Иконка файла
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
            IStream stream = null;
            try
            {
                Win32.SHCreateStreamOnFile(m_path, Win32.STGM_READ | Win32.STGM_SHARE_DENY_WRITE, ref stream);

                if (stream != null)
                {
                    rootItem.AddFile(m_displayName, stream);
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка добавления файла", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (stream != null)
                    Marshal.FinalReleaseComObject(stream);
            }

            return false;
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
