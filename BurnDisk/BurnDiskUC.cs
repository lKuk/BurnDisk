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
        private const string ClientName = "BurnDisk";

        // Размер диска
        private Int64 m_totalDiscSize;

        // Процесс записи
        private bool m_isBurning;
        // Процесс форматирования
        private bool m_isFormatting;
        private const int RequestCancelled = unchecked((int)0xC0AA0002);
        private const int WriteNotInProgress = unchecked((int)0xC0AA0401);
        private bool m_cancelWriteIssued;

        private sealed class BurnRequest
        {
            public string RecorderId;
            public string VolumeName;
            public IDiskItem[] Items;
            public bool CloseMedia;
            public bool EjectMedia;
            public IMAPI_BURN_VERIFICATION_LEVEL VerificationLevel;
        }

        private sealed class EraseRequest
        {
            public string RecorderId;
            public bool FullErase;
            public bool EjectMedia;
        }

        // IMAPI2.Interop уровень проверки данных после прожига
        private IMAPI_BURN_VERIFICATION_LEVEL m_verificationLevel = IMAPI_BURN_VERIFICATION_LEVEL.IMAPI_BURN_VERIFICATION_NONE;

        // Конструктор
        public BurnDiskUC()
        {
            InitializeComponent();
            EnableBurnButton();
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
            ResetCapacity();
            EnableBurnButton();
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
            var devicePaths = new StringBuilder();
            foreach (object path in discRecorder2.VolumePathNames)
            {
                if (devicePaths.Length > 0)
                    devicePaths.Append(", ");
                devicePaths.Append(path);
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
        private static void ConfigureFileSystemImage(MsftFileSystemImage image, IDiscRecorder2 recorder,
            IDiscFormat2Data writer)
        {
            image.ChooseImageDefaults(recorder);
            image.FileSystemsToCreate = FsiFileSystems.FsiFileSystemJoliet | FsiFileSystems.FsiFileSystemISO9660;
            if (!writer.MediaHeuristicallyBlank)
            {
                image.MultisessionInterfaces = writer.MultisessionInterfaces;
                image.ImportFileSystem();
            }
        }

        private IStream CreateMediaFileSystem(IDiscRecorder2 recorder, IDiscFormat2Data writer, BurnRequest request)
        {
            MsftFileSystemImage image = new MsftFileSystemImage();
            IFsiDirectoryItem root = null;
            IFileSystemImageResult result = null;
            try
            {
                ConfigureFileSystemImage(image, recorder, writer);
                image.VolumeName = request.VolumeName;
                int freeBlocks = image.FreeMediaBlocks;
                if (freeBlocks <= 0)
                    throw new IOException("На диске нет свободного места для записи.");

                root = image.Root;
                image.Update += fileSystemImage_Update;
                try
                {
                    foreach (IDiskItem item in request.Items)
                    {
                        if (backgroundBurnWorker.CancellationPending)
                            return null;

                        try
                        {
                            item.AddToFileSystem(root);
                        }
                        catch (Exception ex)
                        {
                            throw new IOException("Не удалось добавить в образ: " + item.Path + "\r\n" + ex.Message, ex);
                        }
                    }

                    if (backgroundBurnWorker.CancellationPending)
                        return null;

                    result = image.CreateResultImage();
                    if (result.TotalBlocks > freeBlocks)
                        throw new IOException("Подготовленный образ не помещается на диске.");

                    return result.ImageStream;
                }
                finally
                {
                    image.Update -= fileSystemImage_Update;
                }
            }
            finally
            {
                if (result != null)
                    Marshal.ReleaseComObject(result);
                if (root != null)
                    Marshal.ReleaseComObject(root);
                Marshal.ReleaseComObject(image);
            }
        }

        private void fileSystemImage_Update(object sender, string currentFile, int copiedSectors, int totalSectors)
        {
            if (!string.IsNullOrEmpty(currentFile))
            {
                BurnData progress = new BurnData();
                progress.task = BURN_MEDIA_TASK.BURN_MEDIA_TASK_FILE_SYSTEM;
                progress.statusMessage = "Добавление \"" + Path.GetFileName(currentFile) + "\"...";
                backgroundBurnWorker.ReportProgress(0, progress);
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
        private void buttonBurn_Click(object sender, EventArgs e)
        {
            if (m_isBurning)
            {
                buttonBurn.Enabled = false;
                labelStatusText.Text = "Отмена записи...";
                backgroundBurnWorker.CancelAsync();
                return;
            }

            if (m_isFormatting || devicesComboBox.SelectedIndex < 0 || listBoxFiles.Items.Count == 0)
                return;

            BurnRequest request = new BurnRequest();
            try
            {
                IDiscRecorder2 recorder = (IDiscRecorder2)devicesComboBox.SelectedItem;
                request.RecorderId = recorder.ActiveDiscRecorder;
            }
            catch (COMException ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка выбора привода", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            request.VolumeName = textBoxLabel.Text;
            request.Items = new IDiskItem[listBoxFiles.Items.Count];
            listBoxFiles.Items.CopyTo(request.Items, 0);
            request.CloseMedia = checkBoxCloseMedia.Checked;
            request.EjectMedia = checkBoxEject.Checked;
            request.VerificationLevel = m_verificationLevel;

            m_isBurning = true;
            EnableBurnUI(false);
            labelStatusText.Text = "Подготовка образа...";
            backgroundBurnWorker.RunWorkerAsync(request);
        }

        private void backgroundBurnWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            BurnRequest request = (BurnRequest)e.Argument;
            MsftDiscRecorder2 recorder = null;
            MsftDiscFormat2Data writer = null;
            IStream imageStream = null;
            m_cancelWriteIssued = false;
            try
            {
                recorder = new MsftDiscRecorder2();
                recorder.InitializeDiscRecorder(request.RecorderId);

                writer = new MsftDiscFormat2Data();
                if (!writer.IsCurrentMediaSupported(recorder))
                    throw new IOException("Текущий носитель не поддерживает запись.");

                writer.Recorder = recorder;
                writer.ClientName = ClientName;
                writer.ForceMediaToBeClosed = request.CloseMedia;
                ((IBurnVerification)writer).BurnVerificationLevel = request.VerificationLevel;

                imageStream = CreateMediaFileSystem(recorder, writer, request);
                if (imageStream == null || backgroundBurnWorker.CancellationPending)
                {
                    e.Cancel = true;
                    return;
                }

                writer.Update += discFormatData_Update;
                try
                {
                    writer.Write(imageStream);
                }
                catch (COMException ex)
                {
                    if (ex.ErrorCode != RequestCancelled)
                        throw;

                    e.Cancel = true;
                    return;
                }
                finally
                {
                    writer.Update -= discFormatData_Update;
                }

                if (request.EjectMedia)
                    e.Result = TryEjectMedia(recorder);
            }
            finally
            {
                if (imageStream != null)
                    Marshal.ReleaseComObject(imageStream);
                if (writer != null)
                    Marshal.ReleaseComObject(writer);
                if (recorder != null)
                    Marshal.ReleaseComObject(recorder);
            }
        }

        private void discFormatData_Update(object sender, object progress)
        {
            if (backgroundBurnWorker.CancellationPending)
            {
                if (!m_cancelWriteIssued)
                {
                    m_cancelWriteIssued = true;
                    try
                    {
                        ((IDiscFormat2Data)sender).CancelWrite();
                    }
                    catch (COMException ex)
                    {
                        if (ex.ErrorCode != WriteNotInProgress)
                            throw;
                    }
                }
                return;
            }

            IDiscFormat2DataEventArgs eventArgs = (IDiscFormat2DataEventArgs)progress;
            BurnData update = new BurnData();
            update.task = BURN_MEDIA_TASK.BURN_MEDIA_TASK_WRITING;
            update.currentAction = eventArgs.CurrentAction;
            update.startLba = eventArgs.StartLba;
            update.sectorCount = eventArgs.SectorCount;
            update.lastWrittenLba = eventArgs.LastWrittenLba;
            backgroundBurnWorker.ReportProgress(0, update);
        }

        private void backgroundBurnWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            statusProgressBar.Value = 0;
            m_isBurning = false;
            EnableBurnUI(true);
            EnableBurnButton();
            ResetCapacity();

            ShowOperationResult(e, labelStatusText, "Прожиг диска успешно завершен.",
                "Ошибка прожига диска.", "Запись отменена.");
        }

        private void ShowOperationResult(RunWorkerCompletedEventArgs e, Label status, string success,
            string failure, string cancelled)
        {
            if (e.Error != null)
            {
                status.Text = failure;
                MessageBox.Show(this, e.Error.Message, failure, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (e.Cancelled)
            {
                status.Text = cancelled;
                return;
            }

            status.Text = success;
            string ejectError = e.Result as string;
            if (ejectError != null)
                MessageBox.Show(this, ejectError, "Не удалось извлечь диск", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string TryEjectMedia(IDiscRecorder2 recorder)
        {
            try
            {
                recorder.EjectMedia();
                return null;
            }
            catch (COMException ex)
            {
                return ex.Message;
            }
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
            buttonRemove.Enabled = enable && listBoxFiles.SelectedIndex >= 0;
            checkBoxEject.Enabled = enable;
            checkBoxCloseMedia.Enabled = enable;
            textBoxLabel.Enabled = enable;
            comboBoxVerification.Enabled = enable;            
        }
        // Событие от потока записи дика о прогрессе
        private void backgroundBurnWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (backgroundBurnWorker.CancellationPending)
                return;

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
                    labelStatusText.Text = "Проверка записанных данных...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_WRITING_DATA)
                {
                    // подсчитать процены
                    statusProgressBar.Value = 0;
                    labelStatusText.Text = "Прожиг 0%";
                    Int64 writtenSectors = burnData.lastWrittenLba - burnData.startLba;
                    if (writtenSectors > 0 && burnData.sectorCount > 0)
                    {
                        int percent = (int)Math.Min(100L, (100 * writtenSectors) / burnData.sectorCount);
                        labelStatusText.Text = "Прожиг: " + percent + "%";
                        statusProgressBar.Value = percent;
                    }
                }
            }
        }
        // Включить кнопку прожига
        private void EnableBurnButton()
        {
            if (!m_isBurning)
                buttonBurn.Enabled = !m_isFormatting && devicesComboBox.SelectedIndex >= 0 && listBoxFiles.Items.Count > 0;
        }
        #endregion
        // Процесс форматирования диска
        #region
        // Событие нажатия на кнопку форматирования
        private void buttonFormat_Click(object sender, EventArgs e)
        {
            if (m_isBurning || m_isFormatting || devicesComboBox.SelectedIndex < 0)
                return;

            DialogResult confirmation = MessageBox.Show(this,
                "Привод: " + devicesComboBox.Text + "\r\nВсе данные на диске будут удалены. Продолжить?",
                "Стирание диска", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirmation != DialogResult.Yes)
                return;

            EraseRequest request = new EraseRequest();
            try
            {
                IDiscRecorder2 recorder = (IDiscRecorder2)devicesComboBox.SelectedItem;
                request.RecorderId = recorder.ActiveDiscRecorder;
            }
            catch (COMException ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка выбора привода", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            request.FullErase = !checkBoxQuickFormat.Checked;
            request.EjectMedia = checkBoxEjectFormat.Checked;

            m_isFormatting = true;
            EnableFormatUI(false);
            labelFormatStatusText.Text = "Подготовка к стиранию...";
            backgroundFormatWorker.RunWorkerAsync(request);
        }

        private void EnableFormatUI(bool enable)
        {
            devicesComboBox.Enabled = enable;
            buttonFormat.Enabled = enable;
            checkBoxEjectFormat.Enabled = enable;
            checkBoxQuickFormat.Enabled = enable;
            EnableBurnButton();
        }

        private void backgroundFormatWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            EraseRequest request = (EraseRequest)e.Argument;
            MsftDiscRecorder2 recorder = null;
            MsftDiscFormat2Erase eraser = null;
            try
            {
                recorder = new MsftDiscRecorder2();
                recorder.InitializeDiscRecorder(request.RecorderId);

                eraser = new MsftDiscFormat2Erase();
                if (!eraser.IsCurrentMediaSupported(recorder))
                    throw new IOException("Текущий носитель не поддерживает стирание.");

                eraser.Recorder = recorder;
                eraser.ClientName = ClientName;
                eraser.FullErase = request.FullErase;
                eraser.Update += discFormatErase_Update;
                try
                {
                    eraser.EraseMedia();
                }
                finally
                {
                    eraser.Update -= discFormatErase_Update;
                }

                if (request.EjectMedia)
                    e.Result = TryEjectMedia(recorder);
            }
            finally
            {
                if (eraser != null)
                    Marshal.ReleaseComObject(eraser);
                if (recorder != null)
                    Marshal.ReleaseComObject(recorder);
            }
        }

        private void discFormatErase_Update(object sender, int elapsedSeconds, int estimatedTotalSeconds)
        {
            int percent = 0;
            if (estimatedTotalSeconds > 0 && elapsedSeconds > 0)
                percent = (int)Math.Min(100L, (elapsedSeconds * 100L) / estimatedTotalSeconds);
            backgroundFormatWorker.ReportProgress(percent);
        }

        private void backgroundFormatWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            formatProgressBar.Value = e.ProgressPercentage;
            labelFormatStatusText.Text = "Форматирование " + e.ProgressPercentage + "%...";
        }

        private void backgroundFormatWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            formatProgressBar.Value = 0;
            m_isFormatting = false;
            EnableFormatUI(true);
            ResetCapacity();

            ShowOperationResult(e, labelFormatStatusText, "Форматирование диска успешно завершено.",
                "Ошибка форматирования диска.", "Стирание отменено.");
        }

        #endregion
        // Процесс сканирования диска
        #region
        private void buttonDetectMedia_Click(object sender, EventArgs e)
        {
            ResetCapacity();
            if (devicesComboBox.SelectedIndex < 0)
                return;

            IDiscRecorder2 recorder = (IDiscRecorder2)devicesComboBox.SelectedItem;
            MsftFileSystemImage image = null;
            MsftDiscFormat2Data writer = null;
            try
            {
                writer = new MsftDiscFormat2Data();
                if (!writer.IsCurrentMediaSupported(recorder))
                {
                    labelMediaType.Text = "Носитель не поддерживает запись.";
                    return;
                }

                writer.Recorder = recorder;
                image = new MsftFileSystemImage();
                ConfigureFileSystemImage(image, recorder, writer);
                m_totalDiscSize = 2048L * image.FreeMediaBlocks;
                labelMediaType.Text = GetMediaTypeString(writer.CurrentPhysicalMediaType);
                UpdateCapacity();
            }
            catch (COMException ex)
            {
                ResetCapacity();
                MessageBox.Show(this, ex.Message, "Ошибка сканирования диска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (image != null)
                    Marshal.ReleaseComObject(image);
                if (writer != null)
                    Marshal.ReleaseComObject(writer);
            }
        }

        private void ResetCapacity()
        {
            m_totalDiscSize = 0;
            labelMediaType.Text = string.Empty;
            UpdateCapacity();
        }

        private void UpdateCapacity()
        {
            if (m_totalDiscSize <= 0)
            {
                labelTotalSize.Text = "—";
                progressBarCapacity.Value = 0;
                progressBarCapacity.ForeColor = SystemColors.Highlight;
                return;
            }

            if (m_totalDiscSize < 1000000000L)
                labelTotalSize.Text = (m_totalDiscSize / 1000000.0).ToString("0.#") + " MB";
            else
                labelTotalSize.Text = (m_totalDiscSize / 1000000000.0).ToString("0.##") + " GB";

            long totalSize = 0;
            foreach (IDiskItem item in listBoxFiles.Items)
                totalSize += item.SizeOnDisc;

            progressBarCapacity.Value = (int)Math.Min(100.0, totalSize * 100.0 / m_totalDiscSize);
            progressBarCapacity.ForeColor = totalSize > m_totalDiscSize ? Color.Red : SystemColors.Highlight;
        }

        #endregion
        
    }
}
