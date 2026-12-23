using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BurnDisk
{
    partial class BurnDiskUC
    {
        private static readonly Color CanvasColor = Color.FromArgb(237, 244, 251);
        private static readonly Color TextColor = Color.FromArgb(23, 37, 56);
        private static readonly Color MutedColor = Color.FromArgb(75, 91, 112);
        private static readonly Color LineColor = Color.FromArgb(166, 183, 203);
        private static readonly Color AccentColor = Color.FromArgb(5, 76, 222);
        private static readonly Color DangerColor = Color.FromArgb(181, 24, 40);
        private const int Inset = 16;
        private const int Gap = 12;
        private const int SmallGap = 8;
        private const int HeadingHeight = 44;
        private const int FooterHeight = 84;

        private IContainer components;
        private Font interfaceFont;
        private Font titleFont;
        private Font actionFont;
        private ComboBox devicesComboBox;
        private Label supportedMediaLabel, mediaBadge, labelMediaType, mediaDetails, labelMediaState;
        private Label eraseMediaType, eraseMediaDetails, eraseMediaState;
        private Label labelTotalSize, labelRemainingSpace, labelStatusText, labelFormatStatusText;
        private BackgroundWorker backgroundBurnWorker, backgroundFormatWorker;
        private FolderBrowserDialog folderBrowserDialog;
        private OpenFileDialog openFileDialog;
        private Button buttonFormat, buttonBurn, buttonDetectMedia;
        private Button buttonRemove, buttonAddDirectory, buttonAddFile;
        private Panel[] pages;
        private NavigationButton[] navigation;
        private int currentPage = -1;
        private CheckBox checkBoxEject, checkBoxCloseMedia, checkBoxEjectFormat;
        private RadioButton radioQuickErase, radioFullErase;
        private TextBox textBoxLabel;
        private ComboBox comboBoxVerification;
        private ListView fileQueue;
        private Label dropTarget;
        private Meter progressBarCapacity, statusProgressBar, formatProgressBar;

        private void InitializeComponent()
        {
            SuspendLayout();
            components = new Container();
            interfaceFont = new Font("Segoe UI", 10.5F);
            Font = interfaceFont;
            titleFont = new Font(Font.FontFamily, 17F, FontStyle.Bold);
            actionFont = new Font(Font, FontStyle.Bold);
            AutoScaleDimensions = new SizeF(8F, 18F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = CanvasColor;
            ForeColor = TextColor;
            Size = new Size(1030, 660);

            openFileDialog = new OpenFileDialog();
            openFileDialog.Multiselect = true;
            folderBrowserDialog = new FolderBrowserDialog();
            components.Add(openFileDialog);
            components.Add(folderBrowserDialog);

            backgroundBurnWorker = new BackgroundWorker();
            backgroundBurnWorker.WorkerReportsProgress = true;
            backgroundBurnWorker.WorkerSupportsCancellation = true;
            backgroundBurnWorker.DoWork += backgroundBurnWorker_DoWork;
            backgroundBurnWorker.ProgressChanged += backgroundBurnWorker_ProgressChanged;
            backgroundBurnWorker.RunWorkerCompleted += backgroundBurnWorker_RunWorkerCompleted;
            components.Add(backgroundBurnWorker);

            backgroundFormatWorker = new BackgroundWorker();
            backgroundFormatWorker.WorkerReportsProgress = true;
            backgroundFormatWorker.DoWork += backgroundFormatWorker_DoWork;
            backgroundFormatWorker.ProgressChanged += backgroundFormatWorker_ProgressChanged;
            backgroundFormatWorker.RunWorkerCompleted += backgroundFormatWorker_RunWorkerCompleted;
            components.Add(backgroundFormatWorker);

            TableLayoutPanel layout = Column();
            layout.Padding = new Padding(Inset, Gap, Inset, 0);
            AddRow(layout, BuildDriveBar(), SizeType.Absolute, 48);
            AddRow(layout, BuildNavigation(), SizeType.Absolute, 48);

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.Margin = Padding.Empty;
            pages = new Panel[] { Page(BuildBurnPage()), Page(BuildErasePage()), Page(BuildInformationPage()) };
            foreach (Panel page in pages)
                host.Controls.Add(page);
            AddRow(layout, host, SizeType.Percent, 100);
            SelectPage(0);

            Controls.Add(layout);

            Load += BurnDiskUC_Load;
            ResumeLayout(false);
        }

        private Control BuildDriveBar()
        {
            TableLayoutPanel toolbar = new TableLayoutPanel();
            toolbar.Dock = DockStyle.Fill;
            toolbar.ColumnCount = 4;
            toolbar.RowCount = 1;
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            toolbar.Padding = new Padding(Inset, 0, 0, 0);
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            toolbar.Controls.Add(Heading("Привод", Font), 0, 0);

            devicesComboBox = Dropdown("Привод");
            devicesComboBox.FormattingEnabled = true;
            devicesComboBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            devicesComboBox.Margin = new Padding(0, 0, Gap, 0);
            devicesComboBox.SelectedIndexChanged += devicesComboBox_SelectedIndexChanged;
            devicesComboBox.Format += devicesComboBox_Format;
            toolbar.Controls.Add(devicesComboBox, 1, 0);

            mediaBadge = new MediaBadge();
            mediaBadge.Text = "Нет привода";
            mediaBadge.Font = Font;
            mediaBadge.AutoSize = true;
            mediaBadge.Anchor = AnchorStyles.Left;
            mediaBadge.TextAlign = ContentAlignment.MiddleCenter;
            mediaBadge.Margin = Padding.Empty;
            mediaBadge.Padding = new Padding(Gap, 6, Gap, 6);
            toolbar.Controls.Add(mediaBadge, 2, 0);
            return toolbar;
        }

        private Control BuildBurnPage()
        {
            TableLayoutPanel page = Column();
            TableLayoutPanel columns = TwoColumns();
            columns.Margin = new Padding(0, 0, 0, Inset);

            TableLayoutPanel queue = Card();
            AddRow(queue, Heading("Файлы для записи", titleFont), SizeType.Absolute, HeadingHeight);
            TableLayoutPanel commands = new TableLayoutPanel();
            commands.Dock = DockStyle.Fill;
            commands.Margin = new Padding(0, 0, 0, Gap);
            commands.ColumnCount = 3;
            commands.RowCount = 1;
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
            commands.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            buttonAddFile = ActionButton("Добавить файлы", 175, AccentColor, false, "file");
            buttonAddDirectory = ActionButton("Добавить папку", 179, AccentColor, false, "folder");
            buttonRemove = ActionButton("Удалить", 118, MutedColor, false, "remove");
            buttonRemove.Enabled = false;
            buttonAddFile.Click += buttonAddFile_Click;
            buttonAddDirectory.Click += buttonAddDirectory_Click;
            buttonRemove.Click += buttonRemove_Click;
            buttonAddFile.Dock = DockStyle.Fill;
            buttonAddDirectory.Dock = DockStyle.Fill;
            buttonRemove.Dock = DockStyle.Fill;
            buttonAddFile.Margin = new Padding(0, 0, Gap, 0);
            buttonAddDirectory.Margin = buttonAddFile.Margin;
            buttonRemove.Margin = Padding.Empty;
            commands.Controls.Add(buttonAddFile, 0, 0);
            commands.Controls.Add(buttonAddDirectory, 1, 0);
            commands.Controls.Add(buttonRemove, 2, 0);
            AddRow(queue, commands, SizeType.Absolute, 42 + Gap);

            fileQueue = new ListView();
            fileQueue.AccessibleName = "Файлы для записи";
            fileQueue.Dock = DockStyle.Fill;
            fileQueue.Margin = Padding.Empty;
            fileQueue.View = View.Details;
            fileQueue.FullRowSelect = true;
            fileQueue.OwnerDraw = true;
            fileQueue.HideSelection = false;
            fileQueue.ShowItemToolTips = true;
            fileQueue.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            fileQueue.BorderStyle = BorderStyle.None;
            fileQueue.Columns.Add("Имя");
            fileQueue.Columns.Add("Размер", 100, HorizontalAlignment.Right);
            fileQueue.SmallImageList = BuildQueueImages();
            fileQueue.Resize += delegate
            {
                int sizeWidth = Math.Max(114, TextRenderer.MeasureText("999,99 ГБ", fileQueue.Font).Width + 22);
                fileQueue.Columns[1].Width = sizeWidth;
                fileQueue.Columns[0].Width = Math.Max(100, fileQueue.ClientSize.Width - sizeWidth - 1);
            };
            fileQueue.DrawColumnHeader += DrawFileHeader;
            fileQueue.DrawSubItem += DrawFileCell;
            fileQueue.SelectedIndexChanged += fileQueue_SelectedIndexChanged;
            fileQueue.KeyUp += fileQueue_KeyUp;
            EnableDrop(fileQueue);
            Surface tableFrame = new Surface(Color.White, LineColor, 3);
            tableFrame.Dock = DockStyle.Fill;
            tableFrame.Margin = Padding.Empty;
            tableFrame.Padding = new Padding(1);
            tableFrame.Controls.Add(fileQueue);
            AddRow(queue, tableFrame, SizeType.Percent, 100);

            dropTarget = Heading("", Font);
            dropTarget.AccessibleName = "Перетащите файлы и папки сюда";
            dropTarget.Margin = new Padding(0, Gap, 0, 0);
            dropTarget.TextAlign = ContentAlignment.MiddleCenter;
            dropTarget.ForeColor = MutedColor;
            dropTarget.Paint += DrawDropBorder;
            EnableDrop(dropTarget);
            AddRow(queue, dropTarget, SizeType.Absolute, 77);
            columns.Controls.Add(queue, 0, 0);

            TableLayoutPanel settings = Card();
            AddRow(settings, Heading("Параметры записи", titleFont), SizeType.Absolute, HeadingHeight);
            AddRow(settings, Heading("Метка диска", Font), SizeType.Absolute, 24);
            textBoxLabel = new TextBox();
            textBoxLabel.AccessibleName = "Метка диска";
            textBoxLabel.BorderStyle = BorderStyle.None;
            textBoxLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            textBoxLabel.Margin = Padding.Empty;
            Surface volumeField = new Surface(Color.White, LineColor, 5);
            volumeField.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            volumeField.Margin = Padding.Empty;
            volumeField.Padding = new Padding(10, 2, 10, 2);
            TableLayoutPanel editor = Column();
            AddRow(editor, textBoxLabel, SizeType.Percent, 100);
            volumeField.Controls.Add(editor);
            volumeField.Click += delegate { textBoxLabel.Focus(); };
            textBoxLabel.GotFocus += delegate { volumeField.Invalidate(); };
            textBoxLabel.LostFocus += delegate { volumeField.Invalidate(); };
            comboBoxVerification = Dropdown("Проверка");
            comboBoxVerification.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            volumeField.Height = comboBoxVerification.PreferredHeight;
            comboBoxVerification.SizeChanged += delegate { volumeField.Height = comboBoxVerification.Height; };
            AddRow(settings, volumeField, SizeType.Absolute, 40);
            AddRow(settings, new Panel(), SizeType.Absolute, SmallGap);
            AddRow(settings, Heading("Проверка", Font), SizeType.Absolute, 24);
            comboBoxVerification.Items.AddRange(new object[] { "Без проверки", "Быстрая", "Полная" });
            comboBoxVerification.SelectedIndex = 0;
            comboBoxVerification.SelectedIndexChanged += comboBoxVerification_SelectedIndexChanged;
            AddRow(settings, comboBoxVerification, SizeType.Absolute, 40);
            AddRow(settings, new Panel(), SizeType.Absolute, SmallGap);

            checkBoxCloseMedia = Check("Запретить дозапись");
            checkBoxEject = Check("Извлечь после записи");
            AddRow(settings, checkBoxCloseMedia, SizeType.Absolute, 30);
            AddRow(settings, checkBoxEject, SizeType.Absolute, 30);
            AddRow(settings, new Panel(), SizeType.Percent, 100);
            columns.Controls.Add(settings, 2, 0);
            AddRow(page, columns, SizeType.Percent, 100);

            TableLayoutPanel footer = OperationFooter(out buttonBurn, "Записать диск", AccentColor, true);
            buttonBurn.Click += buttonBurn_Click;
            TableLayoutPanel capacity = new TableLayoutPanel();
            capacity.Dock = DockStyle.Fill;
            capacity.Margin = Padding.Empty;
            capacity.ColumnCount = 3;
            capacity.RowCount = 1;
            capacity.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            capacity.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            capacity.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            capacity.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            labelTotalSize = Heading("", actionFont);
            labelTotalSize.AutoSize = true;
            labelTotalSize.Margin = new Padding(0, 0, Gap, 0);
            labelRemainingSpace = Heading("", Font);
            labelRemainingSpace.AutoSize = true;
            labelRemainingSpace.Margin = new Padding(Gap, 0, 0, 0);
            progressBarCapacity = new Meter("Заполнение носителя");
            progressBarCapacity.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            progressBarCapacity.Height = 15;
            capacity.Controls.Add(labelTotalSize, 0, 0);
            capacity.Controls.Add(progressBarCapacity, 1, 0);
            capacity.Controls.Add(labelRemainingSpace, 2, 0);
            statusProgressBar = new Meter("Ход записи");
            labelStatusText = Heading("", Font);
            labelStatusText.ForeColor = MutedColor;
            TableLayoutPanel status = StatusLine(labelStatusText, statusProgressBar);
            statusProgressBar.Visible = false;
            footer.Controls.Add(capacity, 0, 0);
            footer.Controls.Add(status, 0, 1);
            AddRow(page, footer, SizeType.Absolute, FooterHeight);

            return page;
        }

        private Control BuildErasePage()
        {
            TableLayoutPanel page = Column();
            TableLayoutPanel columns = TwoColumns();
            TableLayoutPanel medium = Card();
            AddRow(medium, Heading("Носитель", titleFont), SizeType.Absolute, HeadingHeight);
            eraseMediaType = Heading("", titleFont);
            eraseMediaDetails = Heading("", Font);
            eraseMediaState = Heading("", Font);
            eraseMediaState.ForeColor = MutedColor;
            AddRow(medium, MediumSummary(eraseMediaType, eraseMediaDetails, eraseMediaState),
                SizeType.Absolute, 92);
            AddRow(medium, new Panel(), SizeType.Percent, 100);
            columns.Controls.Add(medium, 0, 0);

            TableLayoutPanel settings = Card();
            AddRow(settings, Heading("Параметры стирания", titleFont), SizeType.Absolute, HeadingHeight);
            radioQuickErase = new StyledRadioButton();
            radioQuickErase.Text = "Быстрое";
            radioQuickErase.Dock = DockStyle.Fill;
            radioQuickErase.Margin = Padding.Empty;
            radioQuickErase.Checked = true;
            radioFullErase = new StyledRadioButton();
            radioFullErase.Text = "Полное";
            radioFullErase.Dock = DockStyle.Fill;
            radioFullErase.Margin = Padding.Empty;
            checkBoxEjectFormat = Check("Извлечь после стирания");
            AddRow(settings, radioQuickErase, SizeType.Absolute, 30);
            AddRow(settings, radioFullErase, SizeType.Absolute, 30);
            AddRow(settings, checkBoxEjectFormat, SizeType.Absolute, 30);
            AddRow(settings, new Panel(), SizeType.Percent, 100);
            columns.Controls.Add(settings, 2, 0);
            AddRow(page, columns, SizeType.Absolute, 199);
            AddRow(page, new Panel(), SizeType.Percent, 100);

            TableLayoutPanel footer = OperationFooter(out buttonFormat, "Стереть диск", DangerColor, false);
            labelFormatStatusText = Heading("", actionFont);
            labelFormatStatusText.ForeColor = MutedColor;
            formatProgressBar = new Meter("Ход стирания");
            formatProgressBar.Visible = false;
            footer.Controls.Add(StatusLine(labelFormatStatusText, formatProgressBar), 0, 1);
            buttonFormat.Click += buttonFormat_Click;
            AddRow(page, footer, SizeType.Absolute, FooterHeight);
            return page;
        }

        private Control BuildInformationPage()
        {
            TableLayoutPanel page = Column();
            TableLayoutPanel columns = TwoColumns();
            TableLayoutPanel medium = Card();
            AddRow(medium, Heading("Носитель", titleFont), SizeType.Absolute, HeadingHeight);
            labelMediaType = Heading("", titleFont);
            mediaDetails = Heading("", Font);
            labelMediaState = Heading("", Font);
            labelMediaState.ForeColor = MutedColor;
            AddRow(medium, MediumSummary(labelMediaType, mediaDetails, labelMediaState),
                SizeType.Absolute, 92);
            AddRow(medium, new Panel(), SizeType.Percent, 100);
            columns.Controls.Add(medium, 0, 0);

            TableLayoutPanel formats = Card();
            AddRow(formats, Heading("Форматы привода", titleFont), SizeType.Absolute, HeadingHeight);
            supportedMediaLabel = Heading("—", Font);
            supportedMediaLabel.AutoEllipsis = false;
            supportedMediaLabel.TextAlign = ContentAlignment.TopLeft;
            AddRow(formats, supportedMediaLabel, SizeType.Percent, 100);
            columns.Controls.Add(formats, 2, 0);
            AddRow(page, columns, SizeType.Absolute, 199);
            AddRow(page, new Panel(), SizeType.Percent, 100);
            TableLayoutPanel footer = OperationFooter(out buttonDetectMedia, "Обновить", AccentColor, false);
            buttonDetectMedia.Click += buttonDetectMedia_Click;
            AddRow(page, footer, SizeType.Absolute, FooterHeight);
            return page;
        }

        private DialogResult ConfirmErase()
        {
            using (Form dialog = new Form())
            {
                dialog.Text = "Стирание диска";
                dialog.Font = Font;
                dialog.ForeColor = TextColor;
                dialog.BackColor = Color.White;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ShowInTaskbar = false;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.AutoScaleMode = AutoScaleMode.Font;
                dialog.AutoScaleDimensions = new SizeF(8F, 18F);
                dialog.ClientSize = new Size(520, 200);
                TableLayoutPanel layout = Column();
                layout.Padding = new Padding(24, Gap, 24, Gap);
                AddRow(layout, Heading("Стереть диск?", titleFont), SizeType.Absolute, HeadingHeight);
                TableLayoutPanel warning = new TableLayoutPanel();
                warning.Dock = DockStyle.Fill;
                warning.Margin = Padding.Empty;
                warning.ColumnCount = 2;
                warning.RowCount = 1;
                warning.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
                warning.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                warning.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                Panel icon = new Panel();
                icon.Dock = DockStyle.Fill;
                icon.Margin = Padding.Empty;
                icon.Paint += delegate(object sender, PaintEventArgs e)
                {
                    Rectangle bounds = new Rectangle(0, (icon.Height - 36) / 2, 36, 36);
                    e.Graphics.DrawIcon(SystemIcons.Warning, bounds);
                };
                warning.Controls.Add(icon, 0, 0);
                TableLayoutPanel message = Column();
                AddRow(message, Heading("Привод " + devicesComboBox.Text, Font), SizeType.Percent, 50);
                AddRow(message, Heading("Все данные на диске будут удалены.", Font), SizeType.Percent, 50);
                warning.Controls.Add(message, 1, 0);
                AddRow(layout, warning, SizeType.Absolute, 66);
                AddRow(layout, new Panel(), SizeType.Percent, 100);
                Panel separator = new Panel();
                separator.Dock = DockStyle.Fill;
                separator.BackColor = LineColor;
                separator.Margin = new Padding(0, 0, 0, Gap);
                AddRow(layout, separator, SizeType.Absolute, 1 + Gap);

                FlowLayoutPanel commands = CommandRow(true);
                Button erase = ActionButton("Стереть диск", 145, DangerColor, true);
                erase.Margin = Padding.Empty;
                erase.DialogResult = DialogResult.Yes;
                Button cancel = ActionButton("Отмена", 113, MutedColor, false);
                cancel.Margin = new Padding(0, 0, Gap, 0);
                cancel.DialogResult = DialogResult.Cancel;
                commands.Controls.Add(erase);
                commands.Controls.Add(cancel);
                AddRow(layout, commands, SizeType.Absolute, 42);

                dialog.Controls.Add(layout);
                dialog.CancelButton = cancel;
                dialog.AcceptButton = cancel;
                dialog.ActiveControl = cancel;
                return dialog.ShowDialog(this);
            }
        }

        private void EnableDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += fileQueue_DragEnter;
            control.DragDrop += fileQueue_DragDrop;
        }

        private ImageList BuildQueueImages()
        {
            ImageList images = new ImageList(components);
            images.ColorDepth = ColorDepth.Depth32Bit;
            images.ImageSize = new Size(22, 33);
            Image file = new Bitmap(22, 33);
            Image folder = new Bitmap(22, 33);
            using (Graphics canvas = Graphics.FromImage(file))
            using (Pen outline = new Pen(AccentColor, 1.4F))
            {
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                canvas.TranslateTransform(0, 4);
                Point[] shape = { new Point(5, 4), new Point(12, 4), new Point(17, 9), new Point(17, 20), new Point(5, 20) };
                canvas.DrawPolygon(outline, shape);
                canvas.DrawLines(outline, new Point[] { new Point(12, 4), new Point(12, 9), new Point(17, 9) });
            }
            using (Graphics canvas = Graphics.FromImage(folder))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(249, 201, 88)))
            using (Pen outline = new Pen(Color.FromArgb(154, 111, 23), 1F))
            {
                canvas.SmoothingMode = SmoothingMode.AntiAlias;
                canvas.TranslateTransform(0, 4);
                Point[] shape = { new Point(3, 7), new Point(9, 7), new Point(12, 10), new Point(19, 10), new Point(19, 19), new Point(3, 19) };
                canvas.FillPolygon(fill, shape);
                canvas.DrawPolygon(outline, shape);
            }
            images.Images.Add(file);
            images.Images.Add(folder);
            return images;
        }

        private Control BuildNavigation()
        {
            FlowLayoutPanel strip = CommandRow(false);
            strip.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen edge = new Pen(LineColor))
                    e.Graphics.DrawLine(edge, 0, strip.Height - 1, strip.Width, strip.Height - 1);
            };
            string[] labels = { "Запись", "Стирание", "Информация" };
            navigation = new NavigationButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                NavigationButton button = new NavigationButton();
                button.Text = labels[i];
                button.Font = actionFont;
                button.AccessibleRole = AccessibleRole.PageTab;
                button.Size = new Size(108 + 15 * i, 48);
                button.Margin = new Padding(0, 0, SmallGap, 0);
                int index = i;
                button.Click += delegate { SelectPage(index); };
                navigation[i] = button;
                strip.Controls.Add(button);
            }
            return strip;
        }

        private static Panel Page(Control contents)
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.Padding = new Padding(0, Inset, 0, 0);
            page.Visible = false;
            page.Controls.Add(contents);
            return page;
        }

        private TableLayoutPanel MediumSummary(Label type, Label size, Label state)
        {
            TableLayoutPanel summary = new TableLayoutPanel();
            summary.Dock = DockStyle.Fill;
            summary.Margin = Padding.Empty;
            summary.ColumnCount = 2;
            summary.RowCount = 1;
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            summary.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Panel icon = new Panel();
            icon.Dock = DockStyle.Fill;
            icon.Margin = Padding.Empty;
            icon.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int side = Math.Min(64, Math.Min(icon.Width, icon.Height) - 6);
                if (side <= 0)
                    return;
                int x = 0;
                int y = (icon.Height - side) / 2;
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(230, 240, 253)))
                using (Pen outline = new Pen(AccentColor, 1.8F))
                {
                    e.Graphics.FillEllipse(fill, x, y, side, side);
                    e.Graphics.DrawEllipse(outline, x, y, side, side);
                    int hub = side / 4;
                    e.Graphics.DrawEllipse(outline, x + (side - hub) / 2, y + (side - hub) / 2, hub, hub);
                }
            };
            summary.Controls.Add(icon, 0, 0);
            TableLayoutPanel details = Column();
            AddRow(details, type, SizeType.Absolute, 34);
            AddRow(details, size, SizeType.Absolute, 25);
            AddRow(details, state, SizeType.Absolute, 25);
            summary.Controls.Add(details, 1, 0);
            return summary;
        }

        private static void DrawFileHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                return;
            }
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(226, 236, 248)))
            using (Pen line = new Pen(LineColor))
            {
                e.Graphics.FillRectangle(fill, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                if (e.ColumnIndex == 0)
                    e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            }
            Rectangle text = Rectangle.Inflate(e.Bounds, -Gap, 0);
            if (e.ColumnIndex == 0)
            {
                text.X += 29;
                text.Width -= 29;
            }
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, text, TextColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private static void DrawFileCell(object sender, DrawListViewSubItemEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                return;
            }
            if (e.Bounds.Width <= 0)
                return;

            ListView queue = (ListView)sender;
            Rectangle cell = e.Bounds;
            if (e.ColumnIndex == 0)
                cell.Width = queue.Columns[0].Width;
            Color background = e.Item.Selected ? Color.FromArgb(219, 233, 255) : Color.White;
            using (SolidBrush fill = new SolidBrush(background))
            using (Pen line = new Pen(LineColor))
            {
                e.Graphics.FillRectangle(fill, cell);
                e.Graphics.DrawLine(line, cell.Left, cell.Bottom - 1, cell.Right, cell.Bottom - 1);
                if (e.ColumnIndex == 0)
                    e.Graphics.DrawLine(line, cell.Right - 1, cell.Top, cell.Right - 1, cell.Bottom);
            }

            Rectangle text = Rectangle.Inflate(cell, -Gap, 0);
            if (e.ColumnIndex == 0 && e.Item.ImageIndex >= 0)
            {
                ImageList icons = queue.SmallImageList;
                icons.Draw(e.Graphics, text.Left, cell.Top + (cell.Height - icons.ImageSize.Height) / 2, e.Item.ImageIndex);
                text.X += icons.ImageSize.Width + 7;
                text.Width -= icons.ImageSize.Width + 7;
            }

            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, queue.Font, text, TextColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            if (e.Item.Focused && queue.Focused)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(cell, -1, -2), TextColor, background);
        }

        private static void DrawDropBorder(object sender, PaintEventArgs e)
        {
            Control control = (Control)sender;
            Rectangle edge = Interior(control);
            string prompt = control.AccessibleName;
            Size textSize = TextRenderer.MeasureText(prompt, control.Font, Size.Empty, TextFormatFlags.NoPadding);
            int left = Math.Max(SmallGap, (edge.Width - textSize.Width - 31) / 2);
            int middle = edge.Height / 2;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Rounded(edge, 6))
            using (Pen pen = new Pen(MutedColor))
            {
                pen.DashPattern = new float[] { 5, 4 };
                e.Graphics.DrawPath(pen, path);
                pen.DashStyle = DashStyle.Solid;
                pen.Width = 1.5F;
                e.Graphics.DrawLines(pen, new Point[] { new Point(left, middle + 2), new Point(left, middle + 10),
                    new Point(left + 18, middle + 10), new Point(left + 18, middle + 2) });
                e.Graphics.DrawLine(pen, left + 9, middle - 9, left + 9, middle + 5);
                e.Graphics.DrawLines(pen, new Point[] { new Point(left + 4, middle), new Point(left + 9, middle + 5),
                    new Point(left + 14, middle) });
            }
            TextRenderer.DrawText(e.Graphics, prompt, control.Font,
                new Rectangle(left + 31, 0, Math.Max(0, edge.Width - left - 40), edge.Height), MutedColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPadding);
        }

        private static TableLayoutPanel Column()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Margin = Padding.Empty;
            layout.ColumnCount = 1;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return layout;
        }

        private static void AddRow(TableLayoutPanel layout, Control control, SizeType type, float height)
        {
            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(type, height));
            layout.Controls.Add(control, 0, row);
        }

        private static TableLayoutPanel TwoColumns()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Margin = Padding.Empty;
            layout.RowCount = 1;
            layout.ColumnCount = 3;
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Inset));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            return layout;
        }

        private static TableLayoutPanel Card()
        {
            TableLayoutPanel card = new CardLayout();
            card.Dock = DockStyle.Fill;
            card.Margin = Padding.Empty;
            card.BackColor = Color.White;
            card.Padding = new Padding(Inset, Gap, Inset, Inset);
            card.ColumnCount = 1;
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return card;
        }

        private static Label Heading(string text, Font font)
        {
            Label label = new AlignedLabel();
            label.Text = text;
            label.Font = font;
            label.Dock = DockStyle.Fill;
            label.Margin = Padding.Empty;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoEllipsis = true;
            label.UseMnemonic = false;
            return label;
        }

        private static ComboBox Dropdown(string accessibleName)
        {
            ComboBox combo = new StyledDropdown();
            combo.AccessibleName = accessibleName;
            combo.Dock = DockStyle.Fill;
            combo.Margin = Padding.Empty;
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            return combo;
        }

        private static CheckBox Check(string text)
        {
            CheckBox checkBox = new StyledCheckBox();
            checkBox.Dock = DockStyle.Fill;
            checkBox.Margin = Padding.Empty;
            checkBox.Text = text;
            return checkBox;
        }

        private static FlowLayoutPanel CommandRow(bool rightAligned)
        {
            FlowLayoutPanel panel = new FlowLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.WrapContents = false;
            panel.Margin = Padding.Empty;
            if (rightAligned)
                panel.FlowDirection = FlowDirection.RightToLeft;
            return panel;
        }

        private TableLayoutPanel OperationFooter(out Button button, string text, Color color, bool filled)
        {
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.Dock = DockStyle.Fill;
            footer.Margin = Padding.Empty;
            footer.ColumnCount = 2;
            footer.RowCount = 2;
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            footer.Padding = new Padding(Inset, Inset + 2, Inset, 0);
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen edge = new Pen(LineColor))
                    e.Graphics.DrawLine(edge, 0, 1, footer.Width, 1);
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            button = ActionButton(text, 183, color, filled);
            button.Height = 43;
            button.Anchor = AnchorStyles.Right;
            button.Margin = new Padding(Inset, 0, 0, 0);
            footer.Controls.Add(button, 1, 0);
            return footer;
        }

        private static TableLayoutPanel StatusLine(Label caption, Meter meter)
        {
            TableLayoutPanel status = new TableLayoutPanel();
            status.Dock = DockStyle.Fill;
            status.Margin = Padding.Empty;
            status.ColumnCount = 2;
            status.RowCount = 1;
            status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            status.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            meter.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            meter.Height = 6;
            meter.Margin = new Padding(Gap, 0, 0, 0);
            status.Controls.Add(caption, 0, 0);
            status.Controls.Add(meter, 1, 0);
            return status;
        }

        private Button ActionButton(string text, int width, Color color, bool filled)
        {
            return ActionButton(text, width, color, filled, null);
        }

        private Button ActionButton(string text, int width, Color color, bool filled, string glyph)
        {
            ActionControl button = new ActionControl(color, filled, glyph);
            button.Text = text;
            button.Font = filled ? actionFont : Font;
            button.Size = new Size(width, 41);
            button.Margin = Padding.Empty;
            return button;
        }

        private static Rectangle Interior(Control control)
        {
            return new Rectangle(0, 0, Math.Max(1, control.ClientSize.Width - 1),
                Math.Max(1, control.ClientSize.Height - 1));
        }

        private static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 1)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void PaintSurface(Graphics graphics, Rectangle bounds, Color background, Color edge, int radius)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Rounded(bounds, radius))
            using (SolidBrush fill = new SolidBrush(background))
            using (Pen outline = new Pen(edge))
            {
                graphics.FillPath(fill, path);
                graphics.DrawPath(outline, path);
            }
        }

        private sealed class Surface : Panel
        {
            private readonly Color edge;
            private readonly int radius;

            public Surface(Color background, Color edge, int radius)
            {
                BackColor = background;
                this.edge = edge;
                this.radius = radius;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent != null ? Parent.BackColor : CanvasColor);
                PaintSurface(e.Graphics, Interior(this), BackColor, ContainsFocus ? AccentColor : edge, radius);
            }
        }

        private sealed class CardLayout : TableLayoutPanel
        {
            public CardLayout()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(CanvasColor);
                PaintSurface(e.Graphics, Interior(this), BackColor, LineColor, 6);
            }
        }

        private sealed class MediaBadge : Label
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                PaintSurface(e.Graphics, Interior(this), Color.FromArgb(219, 232, 249), LineColor, 5);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, TextColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        private sealed class AlignedLabel : Label
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Text.Length == 0 || SystemInformation.HighContrast)
                {
                    base.OnPaint(e);
                    return;
                }

                TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                if (AutoEllipsis)
                    flags |= TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                else
                    flags |= TextFormatFlags.WordBreak;
                if (TextAlign == ContentAlignment.MiddleLeft)
                    flags |= TextFormatFlags.VerticalCenter;

                Rectangle bounds = new Rectangle(Padding.Left, Padding.Top,
                    Math.Max(0, ClientSize.Width - Padding.Horizontal), Math.Max(0, ClientSize.Height - Padding.Vertical));
                TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ForeColor, flags);
            }
        }

        private sealed class NavigationButton : Button
        {
            private bool isCurrent;

            public NavigationButton()
            {
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public bool IsCurrent
            {
                set
                {
                    isCurrent = value;
                    AccessibleDescription = value ? "Текущая вкладка" : null;
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (SystemInformation.HighContrast)
                {
                    base.OnPaint(e);
                    return;
                }

                e.Graphics.Clear(CanvasColor);
                Color ink = isCurrent ? AccentColor : TextColor;
                TextRenderer.DrawText(e.Graphics, Text, isCurrent ? Font : Parent.Font, ClientRectangle, ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
                using (SolidBrush line = new SolidBrush(isCurrent ? AccentColor : LineColor))
                    e.Graphics.FillRectangle(line, 0, Height - (isCurrent ? 3 : 1), Width, isCurrent ? 3 : 1);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5));
            }
        }

        private sealed class StyledDropdown : ComboBox
        {
            public StyledDropdown()
            {
                DrawMode = DrawMode.OwnerDrawFixed;
                ItemHeight = 24;
                IntegralHeight = false;
                DropDownHeight = 175;
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                bool popup = (e.State & DrawItemState.ComboBoxEdit) == 0;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Color fillColor = popup && selected ? Color.FromArgb(219, 233, 255) : Color.White;
                if (!Enabled)
                    fillColor = CanvasColor;
                Color textColor = Enabled ? TextColor : MutedColor;
                if (SystemInformation.HighContrast)
                {
                    fillColor = selected ? SystemColors.Highlight : SystemColors.Window;
                    textColor = selected ? SystemColors.HighlightText : SystemColors.WindowText;
                }
                using (SolidBrush fill = new SolidBrush(fillColor))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                if (e.Index >= 0 && e.Index < Items.Count)
                {
                    Rectangle bounds = Rectangle.Inflate(e.Bounds, -7, 0);
                    TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, bounds, textColor,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix);
                }
                if (popup)
                    e.DrawFocusRectangle();
            }

            protected override void WndProc(ref Message message)
            {
                const int paint = 0x000F;
                const int printClient = 0x0318;
                base.WndProc(ref message);
                if (SystemInformation.HighContrast || !IsHandleCreated || Width <= 30)
                    return;
                if (message.Msg == paint || (message.Msg == printClient && message.WParam != IntPtr.Zero))
                {
                    using (Graphics graphics = message.Msg == paint
                        ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(message.WParam))
                    using (Pen outline = new Pen(Focused ? AccentColor : LineColor))
                    using (Pen arrow = new Pen(Enabled ? TextColor : MutedColor, 1.6F))
                    using (SolidBrush fill = new SolidBrush(Enabled ? Color.White : CanvasColor))
                    {
                        Rectangle bounds = Interior(this);
                        graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        graphics.FillRectangle(fill, bounds.Right - 24, 2, 22, bounds.Height - 3);
                        using (GraphicsPath edge = Rounded(bounds, 4))
                            graphics.DrawPath(outline, edge);
                        int x = bounds.Right - 12;
                        int y = bounds.Height / 2;
                        graphics.DrawLines(arrow, new Point[] { new Point(x - 4, y - 2),
                            new Point(x, y + 2), new Point(x + 4, y - 2) });
                    }
                }
            }
        }

        private sealed class StyledCheckBox : CheckBox
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                if (SystemInformation.HighContrast)
                {
                    base.OnPaint(e);
                    return;
                }
                PaintChoice(this, e.Graphics, Checked, false);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -3));
            }
        }

        private sealed class StyledRadioButton : RadioButton
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                if (SystemInformation.HighContrast)
                {
                    base.OnPaint(e);
                    return;
                }
                PaintChoice(this, e.Graphics, Checked, true);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -3));
            }
        }

        private static void PaintChoice(Control option, Graphics graphics, bool selected, bool radio)
        {
            graphics.Clear(option.BackColor);
            int size = Math.Max(15, option.Font.Height - 2);
            Rectangle box = new Rectangle(0, (option.Height - size) / 2, size, size);
            Color edge = !option.Enabled ? LineColor : (selected ? AccentColor : MutedColor);
            PaintSurface(graphics, box, selected && !radio && option.Enabled ? AccentColor : Color.White,
                edge, radio ? size / 2 : 3);

            if (selected && radio)
            {
                using (SolidBrush spot = new SolidBrush(option.Enabled ? AccentColor : MutedColor))
                    graphics.FillEllipse(spot, Rectangle.Inflate(box, -4, -4));
            }
            else if (selected)
            {
                using (Pen mark = new Pen(option.Enabled ? Color.White : MutedColor, 1.8F))
                    graphics.DrawLines(mark, new Point[] { new Point(box.X + 3, box.Y + size / 2),
                        new Point(box.X + size / 2 - 1, box.Bottom - 4), new Point(box.Right - 3, box.Y + 4) });
            }

            int textLeft = box.Right + SmallGap;
            TextRenderer.DrawText(graphics, option.Text, option.Font,
                new Rectangle(textLeft, 0, Math.Max(0, option.Width - textLeft), option.Height),
                option.Enabled ? TextColor : MutedColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private sealed class ActionControl : Button
        {
            private readonly Color accent;
            private readonly bool filled;
            private readonly string glyph;
            private bool hovered;
            private bool pressed;

            public ActionControl(Color accent, bool filled, string glyph)
            {
                this.accent = accent;
                this.filled = filled;
                this.glyph = glyph;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                hovered = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                hovered = false;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                pressed = e.Button == MouseButtons.Left;
                Invalidate();
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                pressed = false;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (SystemInformation.HighContrast)
                {
                    base.OnPaint(e);
                    return;
                }

                Color ink = Enabled ? (filled ? Color.White : TextColor) : MutedColor;
                Color edge = Enabled ? accent : LineColor;
                Color background = Enabled && filled ? accent : Color.White;
                if (!Enabled)
                    background = CanvasColor;
                else if (hovered)
                    background = filled ? ControlPaint.Dark(accent, pressed ? 0.26F : 0.11F)
                        : (pressed ? Color.FromArgb(219, 233, 255) : CanvasColor);
                e.Graphics.Clear(Parent != null ? Parent.BackColor : CanvasColor);
                PaintSurface(e.Graphics, Interior(this), background, edge, 6);

                Rectangle label = Rectangle.Inflate(ClientRectangle, -7, 0);
                if (glyph != null)
                {
                    int textWidth = TextRenderer.MeasureText(Text, Font).Width;
                    int start = Math.Max(9, (Width - textWidth - 28) / 2);
                    using (Pen outline = new Pen(Enabled ? accent : MutedColor, 1.5F))
                        DrawGlyph(e.Graphics, outline, start, (Height - 18) / 2);
                    label.X = start + 24;
                    label.Width = Math.Max(0, Width - label.X - 5);
                }
                TextFormatFlags align = glyph == null ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
                TextRenderer.DrawText(e.Graphics, Text, Font, label, ink, align | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4), ink, background);
            }

            private void DrawGlyph(Graphics canvas, Pen outline, int x, int y)
            {
                GraphicsState state = canvas.Save();
                canvas.TranslateTransform(x, y);
                if (glyph == "file")
                {
                    canvas.DrawLines(outline, new Point[] { new Point(9, 17), new Point(3, 17), new Point(3, 1),
                        new Point(11, 1), new Point(16, 6), new Point(16, 9) });
                    canvas.DrawLines(outline, new Point[] { new Point(11, 1), new Point(11, 6), new Point(16, 6) });
                    canvas.DrawLine(outline, 10, 14, 18, 14);
                    canvas.DrawLine(outline, 14, 10, 14, 18);
                }
                else if (glyph == "folder")
                {
                    canvas.DrawPolygon(outline, new Point[] { new Point(1, 4), new Point(7, 4), new Point(9, 7),
                        new Point(18, 7), new Point(18, 16), new Point(1, 16) });
                }
                else if (glyph == "remove")
                {
                    canvas.DrawLine(outline, 2, 5, 17, 5);
                    canvas.DrawLines(outline, new Point[] { new Point(6, 5), new Point(7, 2),
                        new Point(12, 2), new Point(13, 5) });
                    canvas.DrawLines(outline, new Point[] { new Point(4, 6), new Point(5, 17),
                        new Point(14, 17), new Point(15, 6) });
                    canvas.DrawLine(outline, 8, 8, 8, 14);
                    canvas.DrawLine(outline, 11, 8, 11, 14);
                }
                canvas.Restore(state);
            }
        }

        private sealed class Meter : Control
        {
            private int value;

            public Meter(string name)
            {
                Dock = DockStyle.Fill;
                Margin = new Padding(0, 2, 0, 2);
                ForeColor = AccentColor;
                AccessibleName = name;
                AccessibleRole = AccessibleRole.ProgressBar;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public int Value
            {
                get { return value; }
                set
                {
                    this.value = Math.Max(0, Math.Min(100, value));
                    AccessibleDescription = this.value.ToString() + "%";
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle bounds = Interior(this);
                PaintSurface(e.Graphics, bounds, Color.FromArgb(215, 225, 237), LineColor, bounds.Height / 2);
                if (Value > 0)
                {
                    using (GraphicsPath mask = Rounded(bounds, bounds.Height / 2))
                    using (SolidBrush fill = new SolidBrush(ForeColor))
                    {
                        GraphicsState state = e.Graphics.Save();
                        e.Graphics.SetClip(mask);
                        e.Graphics.FillRectangle(fill, 0, 0, (int)(ClientSize.Width * (Value / 100.0)), ClientSize.Height);
                        e.Graphics.Restore(state);
                    }
                }
            }
        }
    }
}
