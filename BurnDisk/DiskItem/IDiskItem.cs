using System;
using IMAPI2.Interop;
using System.Drawing;

namespace IMAPI2.DiskItem
{
    /// <summary>
    /// Интерфейс данных записываемых на диск
    /// </summary>
    interface IDiskItem
    {
        /// <summary>
        /// Полный путь файла или директории
        /// </summary>
        string Path { get; }

        /// <summary>
        /// Размер на диске файла или директории
        /// </summary>
        Int64 SizeOnDisc { get; }

        /// <summary> 
        /// Иконка файла или директории
        /// </summary>
        Image ImageIcon { get; }

        // Добавление файла или директории в корневую директорию
        void AddToFileSystem(IFsiDirectoryItem rootItem);
    }
}
