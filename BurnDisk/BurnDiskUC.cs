using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;
using IMAPI2.Interop;
using IMAPI2.DiskItem;


namespace BurnDisk
{

    public partial class BurnDiskUC : UserControl
    {
        // Название 
        private const string ClientName = "BurnMedia";

        // Размер диска
        private Int64 m_totalDiscSize;

        // Процесс записи
        private bool m_isBurning;
        // Процесс форматирования
        private bool m_isFormatting;
        // Закрыть сессию
        private bool m_closeMedia;
        // Извлечь устройство
        private bool m_ejectMedia;

        // IMAPI2.Interop данные для записи
        private BurnData m_burnData = new BurnData();
        // IMAPI2.Interop уровень проверки данных после прожига
        private IMAPI_BURN_VERIFICATION_LEVEL m_verificationLevel = IMAPI_BURN_VERIFICATION_LEVEL.IMAPI_BURN_VERIFICATION_NONE;

        // Конструктор
        public BurnDiskUC()
        {
            InitializeComponent();
        }
        // Очистить используемые ресурсы
        protected override void Dispose(bool disposing)
        {
            // Освободить диск
            for (int i = 0; i < devicesComboBox.Items.Count; i++)
                if (devicesComboBox.Items[i] != null)
                    Marshal.ReleaseComObject(devicesComboBox.Items[i]);

            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }
        // Загрузка конпонента
        private void BurnDiskUC_Load(object sender, EventArgs e)
        {
            // Устройства записи
            MsftDiscMaster2 discMaster = null;
            try
            {
                // Определить устройства записи
                discMaster = new MsftDiscMaster2();
                if (discMaster.IsSupportedEnvironment == false)
                    return;

                // Заполнить выпадающий список устройств записи диска
                for (int i = 0; i < discMaster.Count; i++)
                {
                    MsftDiscRecorder2 discRecorder2 = new MsftDiscRecorder2();
                    discRecorder2.InitializeDiscRecorder(discMaster[i]);
                    devicesComboBox.Items.Add(discRecorder2);
                }

                // выбрать первое устройство записи
                if (devicesComboBox.Items.Count > 0)
                    devicesComboBox.SelectedIndex = 0;
            }
            catch (COMException ex)
            {
                MessageBox.Show(ex.Message, "Ошибка: " + ex.ErrorCode + " - Необходимо установить IMAPI2", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return;
            }
            finally
            {
                if (discMaster != null)
                    Marshal.ReleaseComObject(discMaster);
            }

            // Метка тома по умолчанию
            DateTime now = DateTime.Now;
            textBoxLabel.Text = now.ToShortDateString().Replace(".", "_");

            // Сброс label с сообщениями
            labelStatusText.Text = string.Empty;
            labelFormatStatusText.Text = string.Empty;

            // Уровень проверки данных по умолчанию
            if (comboBoxVerification.Items.Count > 0)
                comboBoxVerification.SelectedIndex = 0;

            UpdateCapacity();
        }

        // Внешние функции
        #region
        /// <summary>
        /// Добавление файла для записи на диск
        /// </summary>
        public void AddFileBurn(string fileName)
        {
            FileItem fileItem = new FileItem(fileName);

            for (int i = 0; i < listBoxFiles.Items.Count; i++)
            {
                IDiskItem item = (IDiskItem)listBoxFiles.Items[i];
                if (item.Path == fileName)
                    return;
            }

            listBoxFiles.Items.Add(fileItem);

            UpdateCapacity();
            EnableBurnButton();
        }
        /// <summary>
        /// Добавление директории для записи на диск
        /// </summary>
        public void AddDirectoryBurn(string directoryPath)
        {
            DirectoryItem directoryItem = new DirectoryItem(directoryPath);

            for (int i = 0; i < listBoxFiles.Items.Count; i++)
            {
                IDiskItem item = (IDiskItem)listBoxFiles.Items[i];
                if (item.Path == directoryPath)
                    return;
            }

            listBoxFiles.Items.Add(directoryItem);

            UpdateCapacity();
            EnableBurnButton();
        }
        #endregion

        // Выпадающий список устройств
        #region
        // Событие выбора нового устройства
        private void devicesComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (devicesComboBox.SelectedIndex < 0)
                return;

            IDiscRecorder2 discRecorder = (IDiscRecorder2)devicesComboBox.Items[devicesComboBox.SelectedIndex];
            supportedMediaLabel.Text = "";

            // Проверка возможности записи на диск
            IDiscFormat2Data discFormatData = null;
            try
            {
                discFormatData = new MsftDiscFormat2Data();
                if (discFormatData.IsRecorderSupported(discRecorder) == false)
                {
                    MessageBox.Show("Запись диска не поддерживается", "Запись на диск", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                StringBuilder supportedMediaTypes = new StringBuilder();
                for (int i = 0; i < discRecorder.SupportedProfiles.Length; i++)
                {
                    string profileName = GetProfileTypeString((IMAPI_PROFILE_TYPE)discRecorder.SupportedProfiles[i]);
                    if (string.IsNullOrEmpty(profileName))
                        continue;
                    if (supportedMediaTypes.Length > 0)
                        supportedMediaTypes.Append(", ");
                    supportedMediaTypes.Append(profileName);
                }
                supportedMediaLabel.Text = supportedMediaTypes.ToString();
            }
            catch (COMException)
            {
                supportedMediaLabel.Text = "Ошибка определения поддерживаемых типов дисков.";
            }
            finally
            {
                if (discFormatData != null)
                    Marshal.ReleaseComObject(discFormatData);
            }
        }
        // Формат устройства
        private void devicesComboBox_Format(object sender, ListControlConvertEventArgs e)
        {
            IDiscRecorder2 discRecorder2 = (IDiscRecorder2)e.ListItem;
            string devicePaths = "";
            string volumePath = discRecorder2.VolumePathNames.GetValue(0).ToString();
            for (int i = 0; i < discRecorder2.VolumePathNames.Length; i++)
            {
                if (string.IsNullOrEmpty(devicePaths) == false)
                    devicePaths += ",";
                devicePaths += volumePath;
            }

            e.Value = devicePaths + "[" + discRecorder2.ProductId + "]";
        }
        // Тип физического устройства
        private static string GetMediaTypeString(IMAPI_MEDIA_PHYSICAL_TYPE mediaType)
        {
            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_UNKNOWN)
                return "Неизвестное устройство";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_CDROM)
                return "CD-ROM";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_CDR)
                return "CD-R";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_CDRW)
                return "CD-RW";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDROM)
                return "DVD ROM";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDRAM)
                return "DVD-RAM";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDPLUSR)
                return "DVD+R";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDPLUSRW)
                return "DVD+RW";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDPLUSR_DUALLAYER)
                return "DVD+R Dual Layer";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDDASHR)
                return "DVD-R";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDDASHRW)
                return "DVD-RW";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDDASHR_DUALLAYER)
                return "DVD-R Dual Layer";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DISK)
                return "random-access writes";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_DVDPLUSRW_DUALLAYER)
                return "DVD+RW DL";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_HDDVDROM)
                return "HD DVD-ROM";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_HDDVDR)
                return "HD DVD-R";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_HDDVDRAM)
                return "HD DVD-RAM";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_BDROM)
                return "Blu-ray DVD (BD-ROM)";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_BDR)
                return "Blu-ray media";

            if (mediaType == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_BDRE)
                return "Blu-ray Rewritable media";

            return "Неизвестное устройство";
        }
        // Тип профиля
        private static string GetProfileTypeString(IMAPI_PROFILE_TYPE profileType)
        {
            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_CD_RECORDABLE)
                return "CD-R";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_CD_REWRITABLE)
                return "CD-RW";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVDROM)
                return "DVD ROM";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_DASH_RECORDABLE)
                return "DVD-R";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_RAM)
                return "DVD-RAM";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_PLUS_R)
                return "DVD+R";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_PLUS_RW)
                return "DVD+RW";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_PLUS_R_DUAL)
                return "DVD+R Dual Layer";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_DASH_REWRITABLE)
                return "DVD-RW";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_DASH_RW_SEQUENTIAL)
                return "DVD-RW Sequential";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_DASH_R_DUAL_SEQUENTIAL)
                return "DVD-R DL Sequential";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_DASH_R_DUAL_LAYER_JUMP)
                return "DVD-R Dual Layer";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_DVD_PLUS_RW_DUAL)
                return "DVD+RW DL";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_HD_DVD_ROM)
                return "HD DVD-ROM";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_HD_DVD_RECORDABLE)
                return "HD DVD-R";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_HD_DVD_RAM)
                return "HD DVD-RAM";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_BD_ROM)
                return "Blu-ray DVD (BD-ROM)";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_BD_R_SEQUENTIAL)
                return "Blu-ray media Sequential";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_BD_R_RANDOM_RECORDING)
                return "Blu-ray media";

            if (profileType == IMAPI_PROFILE_TYPE.IMAPI_PROFILE_TYPE_BD_REWRITABLE)
                return "Blu-ray Rewritable media";

            return string.Empty;
        }
        #endregion
        // Файловая система
        #region 
        // Создать файловую систему на устройстве
        private bool CreateMediaFileSystem(IDiscRecorder2 discRecorder, object[] multisessionInterfaces, out IStream dataStream)
        {
            MsftFileSystemImage fileSystemImage = null;
            try
            {
                fileSystemImage = new MsftFileSystemImage();
                fileSystemImage.ChooseImageDefaults(discRecorder);
                fileSystemImage.FileSystemsToCreate = FsiFileSystems.FsiFileSystemJoliet | FsiFileSystems.FsiFileSystemISO9660;
                fileSystemImage.VolumeName = textBoxLabel.Text;

                // подписаться на событие
                fileSystemImage.Update += fileSystemImage_Update;

                // мультисессия
                if (multisessionInterfaces != null)
                {
                    fileSystemImage.MultisessionInterfaces = multisessionInterfaces;
                    fileSystemImage.ImportFileSystem();
                }

                // получить изображение корневой директории
                IFsiDirectoryItem rootItem = fileSystemImage.Root;

                // Добавить файлы и директории
                for (int i = 0; i < listBoxFiles.Items.Count; i++)
                {
                    if (backgroundBurnWorker.CancellationPending)
                        break;
                    IDiskItem diskItem = (IDiskItem)listBoxFiles.Items[i];
                    diskItem.AddToFileSystem(rootItem);
                }

                // отписаться от события
                fileSystemImage.Update -= fileSystemImage_Update;

                // проверка завершения
                if (backgroundBurnWorker.CancellationPending)
                {
                    dataStream = null;
                    return false;
                }

                dataStream = fileSystemImage.CreateResultImage().ImageStream;
            }
            catch (COMException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка создания файловой системы", MessageBoxButtons.OK, MessageBoxIcon.Error);
                dataStream = null;
                return false;
            }
            finally
            {
                if (fileSystemImage != null)
                    Marshal.ReleaseComObject(fileSystemImage);
            }
            return true;
        }
        // Событие обновления файловой системы на устройстве 
        private void fileSystemImage_Update([In, MarshalAs(UnmanagedType.IDispatch)] object sender, [In, MarshalAs(UnmanagedType.BStr)]string currentFile, [In] int copiedSectors, [In] int totalSectors)
        {
            int percentProgress = 0;
            if (copiedSectors > 0 && totalSectors > 0)
                percentProgress = (copiedSectors * 100) / totalSectors;

            if (currentFile != null && currentFile!= "")
            {
                // подготовить сообщение
                FileInfo fileInfo = new FileInfo(currentFile);
                m_burnData.statusMessage = "Добавление \"" + fileInfo.Name + "\"...";
                // сообщить обратно о прогрессе
                m_burnData.task = BURN_MEDIA_TASK.BURN_MEDIA_TASK_FILE_SYSTEM;
                backgroundBurnWorker.ReportProgress(percentProgress, m_burnData);
            }

        }
        #endregion
        // Кнопки добавление файлов и директорий
        #region
        // Событие нажатия на кнопку добавления файла
        private void buttonAddFile_Click(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog(this) != DialogResult.OK)
                return;

            FileItem fileItem = new FileItem(openFileDialog.FileName);
            listBoxFiles.Items.Add(fileItem);

            UpdateCapacity();
            EnableBurnButton();
        }        
        // Событие нажатия на кнопку добавления директории
        private void buttonAddDirectory_Click(object sender, EventArgs e)
        {
            if (folderBrowserDialog.ShowDialog(this) != DialogResult.OK)
                return;

            DirectoryItem directoryItem = new DirectoryItem(folderBrowserDialog.SelectedPath);
            listBoxFiles.Items.Add(directoryItem);

            UpdateCapacity();
            EnableBurnButton();
        }        
        // Событие нажатия на кнопку удаления директории или файла
        private void buttonRemove_Click(object sender, EventArgs e)
        {
            if (listBoxFiles.SelectedItems == null)
                return;

            DialogResult dr = DialogResult.No;
            if (listBoxFiles.SelectedItems.Count == 1)
                dr = MessageBox.Show("Удалить \"" + listBoxFiles.SelectedItems[0] + "\"?", "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (listBoxFiles.SelectedItems.Count > 1)
                dr = MessageBox.Show("Удалить выделенные файлы и папки?", "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (dr != DialogResult.Yes)
                return;

            for (int i = listBoxFiles.SelectedItems.Count - 1; i >= 0; i--)
                listBoxFiles.Items.Remove(listBoxFiles.SelectedItems[i]);

            EnableBurnButton();
            UpdateCapacity();
        }
        #endregion
        // Список файлов и директорий
        #region 
        // Событие изменения выделенных файлов и директорий
        private void listBoxFiles_SelectedIndexChanged(object sender, EventArgs e)
        {
            buttonRemove.Enabled = false;
            if (listBoxFiles.SelectedIndex >= 0)
                buttonRemove.Enabled = true;
        }
        // Событие отрисовки файлов и директорий
        private void listBoxFiles_DrawItem(object sender, DrawItemEventArgs e)
        {
            try
            {
                IDiskItem diskItem = (IDiskItem)listBoxFiles.Items[e.Index];
                if (diskItem == null)
                    return;

                e.DrawBackground();

                //if ((e.State & DrawItemState.Focus) != 0)
                //    e.DrawFocusRectangle();

                // Отрисовка иконки
                if (diskItem.ImageIcon != null)
                    e.Graphics.DrawImage(diskItem.ImageIcon, new Rectangle(4, e.Bounds.Y + 4, 16, 16));

                // шрифт
                Font font = new Font(FontFamily.GenericSansSerif, 11);
                // Кисть
                SolidBrush solidBrush = new SolidBrush(e.ForeColor);
                // Прямоугольная область
                RectangleF rectF = new RectangleF(e.Bounds.X + 24, e.Bounds.Y, e.Bounds.Width - 24, e.Bounds.Height);
                // Формат строки
                StringFormat stringFormat = new StringFormat();
                stringFormat.Alignment = StringAlignment.Near;
                stringFormat.LineAlignment = StringAlignment.Center;
                stringFormat.Trimming = StringTrimming.EllipsisCharacter;
                // Отрисовать строку
                e.Graphics.DrawString(diskItem.ToString(), font, solidBrush, rectF, stringFormat);
            }
            catch (Exception ex)
            {
                string qwe = ex.Message;
            }
        }
        // Перетаскивание элемента в окно DragDrop
        private void listBoxFiles_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            if (e.Data.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.All;
        }
        // Обработка события перетаскивание элемента в окно DragDrop
        private void listBoxFiles_DragDrop(object sender, DragEventArgs e)
        {
            string[] path = (string[])e.Data.GetData(DataFormats.FileDrop);
            for (int i = 0; i < path.Length; i++)
            {
                if (File.Exists(path[i]) == true)
                    AddFileBurn(path[i]);
                if (Directory.Exists(path[i]) == true)
                    AddDirectoryBurn(path[i]);
            }
        }
        // Нажатие на клавишу "Delete"
        private void listBoxFiles_KeyUp(object sender, KeyEventArgs e)
        {
            // Удаление
            if (e.KeyCode == Keys.Delete)
                buttonRemove_Click(this, EventArgs.Empty);

            if (e.KeyCode == Keys.A && e.Control == true)
                for (int i = 0; i < listBoxFiles.Items.Count; i++)
                    listBoxFiles.SetSelected(i, true);
        }
        #endregion
        // Переключение между вкладками
        #region
        // Открытие другой вкладки
        private void tabControl1_Selecting(object sender, TabControlCancelEventArgs e)
        {
            // Запрет переключения вкладок в момент форматирования или записи диска
            if (m_isBurning == true || m_isFormatting == true)
                e.Cancel = true;
        }
        // Изменение уровня корректировки ошибок
        private void comboBoxVerification_SelectedIndexChanged(object sender, EventArgs e)
        {
            m_verificationLevel = (IMAPI_BURN_VERIFICATION_LEVEL)comboBoxVerification.SelectedIndex;
        }
        #endregion

        // Процесс записи на диск
        #region
        // Событие нажатия кнопки прожига
        private void buttonBurn_Click(object sender, EventArgs e)
        {
            // Проверка выбранного устройства
            if (devicesComboBox.SelectedIndex == -1)
                return;

            if (m_isBurning)
            {
                buttonBurn.Enabled = false;
                backgroundBurnWorker.CancelAsync();
            }
            else
            {
                m_isBurning = true;
                m_closeMedia = checkBoxCloseMedia.Checked;
                m_ejectMedia = checkBoxEject.Checked;

                EnableBurnUI(false);

                IDiscRecorder2 discRecorder = (IDiscRecorder2)devicesComboBox.Items[devicesComboBox.SelectedIndex];
                m_burnData.uniqueRecorderId = discRecorder.ActiveDiscRecorder;

                backgroundBurnWorker.RunWorkerAsync(m_burnData);
            }
        }
        // Работа потока записи на диск
        private void backgroundBurnWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            MsftDiscRecorder2 discRecorder = null;
            MsftDiscFormat2Data discFormatData = null;

            try
            {
                // Инициализируем IDiscRecorder2 
                discRecorder = new MsftDiscRecorder2();
                BurnData burnData = (BurnData)e.Argument;
                discRecorder.InitializeDiscRecorder(burnData.uniqueRecorderId);

                // Инициализируем IDiscFormat2Data
                discFormatData = new MsftDiscFormat2Data();
                discFormatData.Recorder = discRecorder;
                discFormatData.ClientName = ClientName;
                discFormatData.ForceMediaToBeClosed = m_closeMedia;

                // Установить уровень проверки ошибок
                IBurnVerification burnVerification = (IBurnVerification)discFormatData;
                burnVerification.BurnVerificationLevel = m_verificationLevel;

                // Проверить что диск перезаписываемый
                object[] multisessionInterfaces = null;
                if (discFormatData.MediaHeuristicallyBlank == false)
                    multisessionInterfaces = discFormatData.MultisessionInterfaces;

                // Создать файловую систему
                IStream fileSystem;
                bool result = CreateMediaFileSystem(discRecorder, multisessionInterfaces, out fileSystem);
                if (result == false)
                {
                    e.Result = -1;
                    return;
                }

                // подписаться на событие
                discFormatData.Update += discFormatData_Update;

                // Записать данные
                try
                {
                    discFormatData.Write(fileSystem);
                    e.Result = 0;
                }
                catch (COMException ex)
                {
                    e.Result = ex.ErrorCode;
                    MessageBox.Show(ex.Message, "IDiscFormat2Data.Write ошибка", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                }
                finally
                {
                    if (fileSystem != null)
                        Marshal.FinalReleaseComObject(fileSystem);
                }

                // отписаться от события
                discFormatData.Update -= discFormatData_Update;

                if (m_ejectMedia)
                    discRecorder.EjectMedia();
            }
            catch (COMException exception)
            {
                MessageBox.Show("Диск отсутствует в устройстве записи.", "Ошибка записи диска", MessageBoxButtons.OK, MessageBoxIcon.Error);
                e.Result = exception.ErrorCode;
            }
            finally
            {
                if (discRecorder != null)
                    Marshal.ReleaseComObject(discRecorder);
                if (discFormatData != null)
                    Marshal.ReleaseComObject(discFormatData);
            }
        }
        // Событие обновления
        private void discFormatData_Update([In, MarshalAs(UnmanagedType.IDispatch)] object sender, [In, MarshalAs(UnmanagedType.IDispatch)] object progress)
        {            
            // Проверка завершения работы потока
            if (backgroundBurnWorker.CancellationPending)
            {
                IDiscFormat2Data format2Data = (IDiscFormat2Data)sender;
                format2Data.CancelWrite();
                return;
            }

            IDiscFormat2DataEventArgs eventArgs = (IDiscFormat2DataEventArgs)progress;

            m_burnData.task = BURN_MEDIA_TASK.BURN_MEDIA_TASK_WRITING;

            // интерфейс IDiscFormat2DataEventArgs
            m_burnData.elapsedTime = eventArgs.ElapsedTime;
            m_burnData.remainingTime = eventArgs.RemainingTime;
            m_burnData.totalTime = eventArgs.TotalTime;

            // интерфейс IWriteEngine2EventArgs 
            m_burnData.currentAction = eventArgs.CurrentAction;
            m_burnData.startLba = eventArgs.StartLba;
            m_burnData.sectorCount = eventArgs.SectorCount;
            m_burnData.lastReadLba = eventArgs.LastReadLba;
            m_burnData.lastWrittenLba = eventArgs.LastWrittenLba;
            m_burnData.totalSystemBuffer = eventArgs.TotalSystemBuffer;
            m_burnData.usedSystemBuffer = eventArgs.UsedSystemBuffer;
            m_burnData.freeSystemBuffer = eventArgs.FreeSystemBuffer;

            // сообщить обратно о прогрессе
            backgroundBurnWorker.ReportProgress(0, m_burnData);
        }
        // Событие завершение работы потока записи дика
        private void backgroundBurnWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Result == null || (int)e.Result != 0)
                labelStatusText.Text = "Ошибка прожига диска.";
            else
                labelStatusText.Text = "Прожиг диска успешно завершен.";

            statusProgressBar.Value = 0;

            m_isBurning = false;
            EnableBurnUI(true);
            buttonBurn.Enabled = true;
        }
        // Прожиг или отмена
        private void EnableBurnUI(bool enable)
        {
            if (enable == true)
                buttonBurn.Text = "Прожиг";
            else
                buttonBurn.Text = "Отмена";

            buttonDetectMedia.Enabled = enable;

            devicesComboBox.Enabled = enable;
            listBoxFiles.Enabled = enable;

            buttonAddFile.Enabled = enable;
            buttonAddDirectory.Enabled = enable;
            buttonRemove.Enabled = enable;
            checkBoxEject.Enabled = enable;
            checkBoxCloseMedia.Enabled = enable;
            textBoxLabel.Enabled = enable;
            comboBoxVerification.Enabled = enable;            
        }
        // Событие от потока записи дика о прогрессе
        private void backgroundBurnWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            BurnData burnData = (BurnData)e.UserState;

            if (burnData.task == BURN_MEDIA_TASK.BURN_MEDIA_TASK_FILE_SYSTEM)
                labelStatusText.Text = burnData.statusMessage;

            if (burnData.task == BURN_MEDIA_TASK.BURN_MEDIA_TASK_WRITING)
            {
                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_VALIDATING_MEDIA)
                    labelStatusText.Text = "Проверка диска...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_FORMATTING_MEDIA)
                    labelStatusText.Text = "Форматирование диска...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_INITIALIZING_HARDWARE)
                    labelStatusText.Text = "Инициализация...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_CALIBRATING_POWER)
                    labelStatusText.Text = "Оптимизация прожига...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_FINALIZATION)
                    labelStatusText.Text = "Завершение прожига...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_COMPLETED)
                    labelStatusText.Text = "Прожиг завершен.";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_VERIFYING)
                    labelStatusText.Text = "Проверка выполнена успешно.";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_WRITING_DATA)
                {
                    // подсчитать процены
                    statusProgressBar.Value = 0;
                    labelStatusText.Text = "Прожиг 0%";
                    Int64 writtenSectors = burnData.lastWrittenLba - burnData.startLba;
                    if (writtenSectors > 0 && burnData.sectorCount > 0)
                    {
                        int percent = (int)((100 * writtenSectors) / burnData.sectorCount);
                        labelStatusText.Text = "Прожиг: " + percent + "%";
                        statusProgressBar.Value = percent;
                    }
                }
            }
        }
        // Включить кнопку прожига
        private void EnableBurnButton()
        {
            buttonBurn.Enabled = (listBoxFiles.Items.Count > 0);
        }
        #endregion
        // Процесс форматирования диска
        #region
        // Событие нажатия на кнопку форматирования
        private void buttonFormat_Click(object sender, EventArgs e)
        {
            if (devicesComboBox.SelectedIndex < 0)
                return;

            m_isFormatting = true;
            EnableFormatUI(false);

            IDiscRecorder2 discRecorder = (IDiscRecorder2)devicesComboBox.Items[devicesComboBox.SelectedIndex];
            backgroundFormatWorker.RunWorkerAsync(discRecorder.ActiveDiscRecorder);
        }
        // Включить пользовательский интерфейс форматирования
        private void EnableFormatUI(bool enable)
        {
            buttonFormat.Enabled = enable;
            checkBoxEjectFormat.Enabled = enable;
            checkBoxQuickFormat.Enabled = enable;
        }
        // Работа потока форматирования диска
        private void backgroundFormatWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            MsftDiscRecorder2 discRecorder = null;
            MsftDiscFormat2Erase discFormatErase = null;

            try
            {
                // инициализация IDiscRecorder2
                discRecorder = new MsftDiscRecorder2();
                string activeDiscRecorder = e.Argument.ToString();
                discRecorder.InitializeDiscRecorder(activeDiscRecorder);

                // инициализация IDiscFormat2Erase
                discFormatErase = new MsftDiscFormat2Erase();
                discFormatErase.Recorder = discRecorder;
                discFormatErase.ClientName = ClientName;
                discFormatErase.FullErase = !checkBoxQuickFormat.Checked;

                // подписаться на событие 
                discFormatErase.Update += discFormatErase_Update;

                // стираем  диск
                try
                {
                    discFormatErase.EraseMedia();
                    e.Result = 0;
                }
                catch (COMException ex)
                {
                    e.Result = ex.ErrorCode;
                    if (ex.ErrorCode != -1062598391)
                        MessageBox.Show("Ошибка стирания диска.\r\n" + ex.Message, "IDiscFormat2.EraseMedia", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                }

                // отписаться от события
                discFormatErase.Update -= discFormatErase_Update;
                                
                // извлечь диск
                if (checkBoxEjectFormat.Checked)
                    discRecorder.EjectMedia();

            }
            catch (COMException ex)
            {
                string qwe = ex.Message;
                MessageBox.Show("Диск отсутствует в устройстве записи.", "Ошибка форматирования диска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (discRecorder != null)
                    Marshal.ReleaseComObject(discRecorder);
                if (discFormatErase != null)
                    Marshal.ReleaseComObject(discFormatErase);
            }
        }
        // Событие обновления прогресса
        private void discFormatErase_Update([In, MarshalAs(UnmanagedType.IDispatch)] object sender, int elapsedSeconds, int estimatedTotalSeconds)
        {
            // подсчет процентов
            int percent = elapsedSeconds * 100 / estimatedTotalSeconds;
            // сообщить обратно о прогрессе
            backgroundFormatWorker.ReportProgress(percent);
        }
        // Событие изменения прогресса
        private void backgroundFormatWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            formatProgressBar.Value = e.ProgressPercentage;
            labelFormatStatusText.Text = "Форматирование " + e.ProgressPercentage + "%...";
        }
        // Завершения процесса форматирования диска
        private void backgroundFormatWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Result == null || (int)e.Result != 0)
                labelFormatStatusText.Text = "Ошибка форматирования диска.";
            else
                labelFormatStatusText.Text = "Форматирование диска успешно завершено.";

            formatProgressBar.Value = 0;
            m_isFormatting = false;
            EnableFormatUI(true);
        }
        #endregion
        // Процесс сканирования диска
        #region
        // Событие нажатия кнопки сканирования диска
        private void buttonDetectMedia_Click(object sender, EventArgs e)
        {
            // Проверка на выбранное устройство
            int index = devicesComboBox.SelectedIndex;
            if (index == -1)
                return;

            IDiscRecorder2 discRecorder = (IDiscRecorder2)devicesComboBox.Items[index];
            MsftFileSystemImage fileSystemImage = null;
            MsftDiscFormat2Data discFormatData = null;

            try
            {
                // Создать IDiscFormat2Data
                discFormatData = new MsftDiscFormat2Data();
                if (discFormatData.IsCurrentMediaSupported(discRecorder) == false)
                {
                    labelMediaType.Text = "Устройство не поддерживается.";
                    m_totalDiscSize = 0;
                    return;
                }
                else
                {
                    // Получить тип физического устройства
                    discFormatData.Recorder = discRecorder;
                    IMAPI_MEDIA_PHYSICAL_TYPE mediaType = discFormatData.CurrentPhysicalMediaType;
                    labelMediaType.Text = GetMediaTypeString(mediaType);

                    // Файловая система
                    fileSystemImage = new MsftFileSystemImage();
                    fileSystemImage.ChooseImageDefaultsForMediaType(mediaType);

                    // Провека закрытой сесси на диске
                    if (discFormatData.MediaHeuristicallyBlank == false)
                    {
                        fileSystemImage.MultisessionInterfaces = discFormatData.MultisessionInterfaces;
                        fileSystemImage.ImportFileSystem();
                    }

                    // Размер диска
                    Int64 freeMediaBlocks = fileSystemImage.FreeMediaBlocks;
                    m_totalDiscSize = 2048 * freeMediaBlocks;
                }
            }
            catch (COMException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка сканирования диска.", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (discFormatData != null)
                    Marshal.ReleaseComObject(discFormatData);
                if (fileSystemImage != null)
                    Marshal.ReleaseComObject(fileSystemImage);
            }

            UpdateCapacity();
        }
        // Обновить прогресс вместимости на диске
        private void UpdateCapacity()
        {
            // Максимальный размер диска
            if (m_totalDiscSize == 0)
            {
                labelTotalSize.Text = "0MB";
                return;
            }

            if (m_totalDiscSize < 1000000000)
                labelTotalSize.Text = (m_totalDiscSize / 1000000).ToString() + "MB";
            else
                labelTotalSize.Text = (m_totalDiscSize / 1000000000).ToString() + "GB";

            // Посчитать размер файлов
            Int64 totalDiskSize = 0;
            for (int i = 0; i < listBoxFiles.Items.Count; i++)
                totalDiskSize += ((IDiskItem)listBoxFiles.Items[i]).SizeOnDisc;

            if (totalDiskSize == 0)
            {
                progressBarCapacity.Value = 0;
                progressBarCapacity.ForeColor = SystemColors.Highlight;
            }
            else
            {
                int percent = (int)((totalDiskSize * 100) / m_totalDiscSize);
                if (percent > 100)
                {
                    progressBarCapacity.Value = 100;
                    progressBarCapacity.ForeColor = Color.Red;
                }
                else
                {
                    progressBarCapacity.Value = percent;
                    progressBarCapacity.ForeColor = SystemColors.Highlight;
                }
            }
        }
        #endregion
        
    }
}
