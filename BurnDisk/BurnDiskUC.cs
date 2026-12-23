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
        private long? m_freeMediaBytes;
        private long? m_totalMediaBytes;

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
            ResetCapacity();
            buttonFormat.Enabled = false;
            buttonDetectMedia.Enabled = false;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
            {
                foreach (object recorder in devicesComboBox.Items)
                    Marshal.ReleaseComObject(recorder);

                components.Dispose();
                components = null;
                base.Dispose(disposing);
                titleFont.Dispose();
                actionFont.Dispose();
                interfaceFont.Dispose();
                return;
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
                if (!discMaster.IsSupportedEnvironment)
                {
                    SetMediaState("IMAPI2 недоступен", "Запись и стирание недоступны.");
                    return;
                }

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
                SetMediaState("Привод недоступен", ex.Message);
                return;
            }
            finally
            {
                if (discMaster != null)
                    Marshal.ReleaseComObject(discMaster);
            }

            // Метка тома по умолчанию
            DateTime now = DateTime.Now;
            textBoxLabel.Text = now.ToString("yyyy_MM_dd");

            // Сброс label с сообщениями
            labelStatusText.Text = devicesComboBox.SelectedIndex < 0 ? "Подключите привод для записи." : string.Empty;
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
            AddQueueItem(fileName, false);
        }

        public void AddDirectoryBurn(string directoryPath)
        {
            AddQueueItem(directoryPath, true);
        }

        private void AddQueueItem(string path, bool directory)
        {
            if (m_isBurning || m_isFormatting)
                return;

            path = Path.GetFullPath(path);
            foreach (ListViewItem row in fileQueue.Items)
            {
                if (string.Equals(((IDiskItem)row.Tag).Path, path, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            IDiskItem item;
            if (directory)
                item = new DirectoryItem(path);
            else
                item = new FileItem(path);

            ListViewItem entry = new ListViewItem(item.ToString(), directory ? 1 : 0);
            entry.Tag = item;
            entry.ToolTipText = item.Path;
            entry.SubItems.Add(FormatBytes(item.SizeOnDisc));
            fileQueue.Items.Add(entry);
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
            bool driveSelected = devicesComboBox.SelectedIndex >= 0;
            buttonDetectMedia.Enabled = driveSelected;
            buttonFormat.Enabled = driveSelected;
            supportedMediaLabel.Text = "—";
            if (!driveSelected)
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
                    SetMediaState("Запись недоступна", "Этот привод не поддерживает запись данных.");
                    return;
                }

                StringBuilder supportedMediaTypes = new StringBuilder();
                foreach (object profile in discRecorder.SupportedProfiles)
                {
                    string profileName = GetProfileTypeString((IMAPI_PROFILE_TYPE)profile);
                    if (string.IsNullOrEmpty(profileName))
                        continue;
                    if (supportedMediaTypes.Length > 0)
                        supportedMediaTypes.Append(", ");
                    supportedMediaTypes.Append(profileName);
                }
                supportedMediaLabel.Text = supportedMediaTypes.Length == 0 ? "—" : supportedMediaTypes.ToString();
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
            RefreshMedia(false);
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

            e.Value = (devicePaths.Length > 0 ? devicePaths + "   " : "") + discRecorder2.ProductId.Trim();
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
        private void buttonAddFile_Click(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog(this) == DialogResult.OK)
                AddSelectedPaths(openFileDialog.FileNames, false);
        }

        private void buttonAddDirectory_Click(object sender, EventArgs e)
        {
            if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
                AddSelectedPaths(new string[] { folderBrowserDialog.SelectedPath }, true);
        }

        private void AddSelectedPaths(string[] paths, bool directories)
        {
            StringBuilder errors = new StringBuilder();
            foreach (string path in paths)
            {
                try
                {
                    AddQueueItem(path, directories || Directory.Exists(path));
                }
                catch (IOException ex)
                {
                    errors.AppendLine(path + " — " + ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    errors.AppendLine(path + " — " + ex.Message);
                }
            }

            if (errors.Length > 0)
                MessageBox.Show(this, errors.ToString(), "Не удалось добавить файлы или папки",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void buttonRemove_Click(object sender, EventArgs e)
        {
            if (fileQueue.SelectedItems.Count == 0 || !buttonRemove.Enabled)
                return;

            string question = fileQueue.SelectedItems.Count == 1
                ? "Убрать из очереди «" + fileQueue.SelectedItems[0].Text + "»?"
                : "Убрать выделенные файлы и папки из очереди?";
            if (MessageBox.Show(this, question, "Очередь записи", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            for (int i = fileQueue.SelectedIndices.Count - 1; i >= 0; i--)
                fileQueue.Items.RemoveAt(fileQueue.SelectedIndices[i]);
            fileQueue_SelectedIndexChanged(fileQueue, EventArgs.Empty);
            EnableBurnButton();
            UpdateCapacity();
        }

        private void fileQueue_SelectedIndexChanged(object sender, EventArgs e)
        {
            buttonRemove.Enabled = !m_isBurning && !m_isFormatting && fileQueue.SelectedItems.Count > 0;
        }

        private void fileQueue_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = !m_isBurning && !m_isFormatting && e.Data != null &&
                e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffect & DragDropEffects.Copy) != 0
                ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void fileQueue_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null || m_isBurning || m_isFormatting)
                return;

            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null)
                AddSelectedPaths(paths, false);
        }

        private void fileQueue_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
                buttonRemove_Click(this, EventArgs.Empty);
            if (e.Control && e.KeyCode == Keys.A)
            {
                foreach (ListViewItem row in fileQueue.Items)
                    row.Selected = true;
            }
        }

        #region Вкладки и настройки
        private void SelectPage(int index)
        {
            if (index == currentPage || m_isBurning || m_isFormatting)
                return;

            bool restoreFocus = currentPage >= 0 && pages[currentPage].ContainsFocus;
            currentPage = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == index;
                navigation[i].IsCurrent = i == index;
            }
            if (restoreFocus)
                navigation[index].Focus();
            if (index > 0)
                RefreshMedia(false);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if ((keys == (Keys.Control | Keys.Tab) || keys == (Keys.Control | Keys.Shift | Keys.Tab))
                && pages != null)
            {
                int step = (keys & Keys.Shift) == 0 ? 1 : pages.Length - 1;
                SelectPage((currentPage + step) % pages.Length);
                return true;
            }
            return base.ProcessCmdKey(ref message, keys);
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

            if (m_isFormatting || devicesComboBox.SelectedIndex < 0 || fileQueue.Items.Count == 0)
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
            request.Items = new IDiskItem[fileQueue.Items.Count];
            for (int i = 0; i < fileQueue.Items.Count; i++)
                request.Items[i] = (IDiskItem)fileQueue.Items[i].Tag;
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
            RefreshMedia(false);

            ShowOperationResult(e, labelStatusText, "Запись диска завершена.",
                "Ошибка записи диска.", "Запись отменена.");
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
                buttonBurn.Text = "Записать диск";
            else
                buttonBurn.Text = "Отменить запись";

            buttonDetectMedia.Enabled = enable && devicesComboBox.SelectedIndex >= 0;
            statusProgressBar.Visible = !enable;

            devicesComboBox.Enabled = enable;
            fileQueue.Enabled = enable;
            dropTarget.Enabled = enable;

            buttonAddFile.Enabled = enable;
            buttonAddDirectory.Enabled = enable;
            buttonRemove.Enabled = enable && fileQueue.SelectedItems.Count > 0;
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
                    labelStatusText.Text = "Калибровка привода...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_FINALIZATION)
                    labelStatusText.Text = "Завершение записи...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_COMPLETED)
                    labelStatusText.Text = "Запись завершена.";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_VERIFYING)
                    labelStatusText.Text = "Проверка записанных данных...";

                if (burnData.currentAction == IMAPI_FORMAT2_DATA_WRITE_ACTION.IMAPI_FORMAT2_DATA_WRITE_ACTION_WRITING_DATA)
                {
                    // подсчитать процены
                    statusProgressBar.Value = 0;
                    labelStatusText.Text = "Запись 0%";
                    Int64 writtenSectors = burnData.lastWrittenLba - burnData.startLba;
                    if (writtenSectors > 0 && burnData.sectorCount > 0)
                    {
                        int percent = (int)Math.Min(100L, (100 * writtenSectors) / burnData.sectorCount);
                        labelStatusText.Text = "Запись " + percent + "%";
                        statusProgressBar.Value = percent;
                    }
                }
            }
        }
        // Включить кнопку прожига
        private void EnableBurnButton()
        {
            if (!m_isBurning)
                buttonBurn.Enabled = !m_isFormatting && devicesComboBox.SelectedIndex >= 0 && fileQueue.Items.Count > 0;
        }
        #endregion
        // Процесс форматирования диска
        #region
        // Событие нажатия на кнопку форматирования
        private void buttonFormat_Click(object sender, EventArgs e)
        {
            if (m_isBurning || m_isFormatting || devicesComboBox.SelectedIndex < 0)
                return;

            if (ConfirmErase() != DialogResult.Yes)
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
            request.FullErase = radioFullErase.Checked;
            request.EjectMedia = checkBoxEjectFormat.Checked;

            m_isFormatting = true;
            EnableFormatUI(false);
            labelFormatStatusText.Text = "Подготовка к стиранию...";
            backgroundFormatWorker.RunWorkerAsync(request);
        }

        private void EnableFormatUI(bool enable)
        {
            devicesComboBox.Enabled = enable;
            buttonFormat.Enabled = enable && devicesComboBox.SelectedIndex >= 0;
            formatProgressBar.Visible = !enable;
            checkBoxEjectFormat.Enabled = enable;
            radioQuickErase.Enabled = enable;
            radioFullErase.Enabled = enable;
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
            labelFormatStatusText.Text = "Стирание " + e.ProgressPercentage + "%...";
        }

        private void backgroundFormatWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            formatProgressBar.Value = 0;
            m_isFormatting = false;
            EnableFormatUI(true);
            RefreshMedia(false);

            ShowOperationResult(e, labelFormatStatusText, "Стирание диска завершено.",
                "Ошибка стирания диска.", "Стирание отменено.");
        }

        #endregion
        // Процесс сканирования диска
        #region
        private void buttonDetectMedia_Click(object sender, EventArgs e)
        {
            RefreshMedia(true);
        }

        private void RefreshMedia(bool showError)
        {
            ResetCapacity();
            if (devicesComboBox.SelectedIndex < 0 || m_isBurning || m_isFormatting)
                return;

            IDiscRecorder2 recorder = (IDiscRecorder2)devicesComboBox.SelectedItem;
            MsftFileSystemImage image = null;
            MsftDiscFormat2Data writer = null;
            try
            {
                writer = new MsftDiscFormat2Data();
                writer.Recorder = recorder;
                IMAPI_MEDIA_PHYSICAL_TYPE type = writer.CurrentPhysicalMediaType;
                string mediaType = GetMediaTypeString(type);
                if (type == IMAPI_MEDIA_PHYSICAL_TYPE.IMAPI_MEDIA_TYPE_UNKNOWN)
                {
                    SetMediaState("Тип не определён", "Вставьте диск или нажмите «Обновить».");
                    return;
                }

                SetMediaState(mediaType, "Носитель не поддерживает запись.");
                if (writer.IsCurrentMediaSupported(recorder))
                {
                    string state = writer.MediaHeuristicallyBlank ? "Пустой диск" : "Диск содержит данные";
                    SetMediaState(mediaType, state);
                    m_totalMediaBytes = 2048L * writer.TotalSectorsOnMedia;
                    image = new MsftFileSystemImage();
                    ConfigureFileSystemImage(image, recorder, writer);
                    m_freeMediaBytes = Math.Max(0, 2048L * image.FreeMediaBlocks);
                }
            }
            catch (COMException ex)
            {
                if (labelMediaType.Text == "Нет данных о диске")
                    SetMediaState("Диск недоступен", "Вставьте диск или нажмите «Обновить».");
                else
                    SetMediaState(labelMediaType.Text, "Свободное место определить не удалось.");
                if (showError)
                    MessageBox.Show(this, ex.Message, "Ошибка чтения диска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (image != null)
                    Marshal.ReleaseComObject(image);
                if (writer != null)
                    Marshal.ReleaseComObject(writer);
                UpdateCapacity();
            }
        }

        private void SetMediaState(string type, string state)
        {
            labelMediaType.Text = type;
            eraseMediaType.Text = type;
            labelMediaState.Text = state;
            eraseMediaState.Text = state;
            mediaBadge.Text = type;
        }

        private void ResetCapacity()
        {
            m_freeMediaBytes = null;
            m_totalMediaBytes = null;
            if (devicesComboBox.SelectedIndex >= 0)
                SetMediaState("Нет данных о диске", "Чтобы проверить содержимое привода, нажмите «Обновить».");
            else
                SetMediaState("Нет привода", "Подключите оптический привод.");
            UpdateCapacity();
        }

        private void UpdateCapacity()
        {
            long totalSize = 0;
            foreach (ListViewItem row in fileQueue.Items)
                totalSize += ((IDiskItem)row.Tag).SizeOnDisc;

            string capacity = m_totalMediaBytes.HasValue ? "Ёмкость " + FormatBytes(m_totalMediaBytes.Value) : "";
            mediaDetails.Text = capacity;
            eraseMediaDetails.Text = capacity;
            if (!m_freeMediaBytes.HasValue)
            {
                labelTotalSize.Text = "К записи " + FormatBytes(totalSize);
                labelRemainingSpace.Text = "Свободное место неизвестно";
                progressBarCapacity.Value = 0;
                progressBarCapacity.ForeColor = AccentColor;
                return;
            }

            long free = m_freeMediaBytes.Value;
            string freeText = "Свободно " + FormatBytes(free);
            mediaDetails.Text = capacity.Length > 0 ? capacity + "   ·   " + freeText : freeText;
            eraseMediaDetails.Text = mediaDetails.Text;
            labelTotalSize.Text = FormatBytes(totalSize) + " из " + FormatBytes(free);
            labelRemainingSpace.Text = totalSize > free ? "Не хватает " + FormatBytes(totalSize - free)
                : "Останется свободно " + FormatBytes(free - totalSize);
            progressBarCapacity.Value = totalSize == 0 ? 0
                : (free == 0 ? 100 : (int)Math.Min(100.0, totalSize * 100.0 / free));
            progressBarCapacity.ForeColor = totalSize > free ? DangerColor : AccentColor;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1000000000L)
                return (bytes / 1000000000.0).ToString("0.##") + " ГБ";
            if (bytes >= 1000000L)
                return (bytes / 1000000.0).ToString("0.##") + " МБ";
            if (bytes >= 1000L)
                return (bytes / 1000.0).ToString("0.##") + " КБ";
            return bytes.ToString() + " Б";
        }

        #endregion
        
    }
}
