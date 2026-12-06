using MailKit.Security;
using MailKit.Net.Smtp;

namespace EmailSender;

/// <summary>
/// Giao diện gửi email qua Gmail: người gửi + App Password, người nhận, CC,
/// tiêu đề, nội dung tiếng Việt và nhiều tệp đính kèm.
/// </summary>
public sealed class MainForm : Form
{
    private readonly TextBox txtFrom = new() { Dock = DockStyle.Fill, PlaceholderText = "tencuaban@gmail.com" };
    private readonly TextBox txtFromName = new() { Dock = DockStyle.Fill, PlaceholderText = "Tên hiển thị (không bắt buộc)" };
    private readonly TextBox txtPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = "App Password 16 ký tự" };
    private readonly CheckBox chkShowPassword = new() { Text = "Hiện", AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly TextBox txtTo = new() { Dock = DockStyle.Fill, PlaceholderText = "nguoinhan@gmail.com; nguoikhac@uit.edu.vn" };
    private readonly TextBox txtCc = new() { Dock = DockStyle.Fill, PlaceholderText = "Không bắt buộc" };
    private readonly TextBox txtSubject = new() { Dock = DockStyle.Fill };
    private readonly TextBox txtBody = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly ListBox lstAttachments = new() { Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, AllowDrop = true, IntegralHeight = false };
    private readonly Button btnAddFile = new() { Text = "Thêm tệp...", AutoSize = true };
    private readonly Button btnRemoveFile = new() { Text = "Xóa tệp", AutoSize = true };
    private readonly Label lblAttachSize = new() { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Color.DimGray };
    private readonly Button btnSend = new() { Text = "Gửi email", AutoSize = true, Padding = new Padding(16, 4, 16, 4) };
    private readonly Button btnClear = new() { Text = "Soạn mới", AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
    private readonly TextBox txtLog = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9F) };
    private readonly ToolStripStatusLabel lblStatus = new() { Text = "Sẵn sàng." };
    private readonly ErrorProvider errors = new() { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    private readonly List<string> attachments = [];

    public MainForm()
    {
        Text = "Gửi Email qua Gmail - 25520073 Nguyễn Hoàng Anh";
        Font = new Font("Segoe UI", 10F);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(960, 820);
        MinimumSize = new Size(760, 680);

        BuildLayout();
        WireEvents();
        UpdateAttachmentInfo();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(12),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var passwordRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, AutoSize = true };
        passwordRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        passwordRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        passwordRow.Controls.Add(txtPassword, 0, 0);
        passwordRow.Controls.Add(chkShowPassword, 1, 0);

        var attachButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        attachButtons.Controls.AddRange([btnAddFile, btnRemoveFile, lblAttachSize]);

        var attachPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Margin = Padding.Empty };
        attachPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        attachPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        attachPanel.Controls.Add(lstAttachments, 0, 0);
        attachPanel.Controls.Add(attachButtons, 0, 1);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
        actions.Controls.AddRange([btnSend, btnClear]);

        AddRow(root, "Gmail gửi:", txtFrom);
        AddRow(root, "Tên hiển thị:", txtFromName);
        AddRow(root, "App Password:", passwordRow);
        AddRow(root, "Đến:", txtTo);
        AddRow(root, "CC:", txtCc);
        AddRow(root, "Tiêu đề:", txtSubject);
        AddRow(root, "Nội dung:", txtBody, new RowStyle(SizeType.Percent, 55));
        AddRow(root, "Tệp đính kèm:", attachPanel, new RowStyle(SizeType.Absolute, 150));
        AddRow(root, "", actions);
        AddRow(root, "Nhật ký SMTP:", txtLog, new RowStyle(SizeType.Percent, 45));

        var status = new StatusStrip();
        status.Items.Add(lblStatus);

        Controls.Add(root);
        Controls.Add(status);

        AcceptButton = null; // Enter trong ô nội dung phải xuống dòng, không gửi mail.
    }

    private static void AddRow(TableLayoutPanel table, string label, Control control, RowStyle? style = null)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(style ?? new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Top,
            Margin = new Padding(3, 7, 3, 3),
        }, 0, row);
        table.Controls.Add(control, 1, row);
    }

    private void WireEvents()
    {
        chkShowPassword.CheckedChanged += (_, _) => txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;
        btnAddFile.Click += (_, _) => ChooseFiles();
        btnRemoveFile.Click += (_, _) => RemoveSelectedFiles();
        btnClear.Click += (_, _) => ClearDraft();
        btnSend.Click += async (_, _) => await SendAsync();

        lstAttachments.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                RemoveSelectedFiles();
        };
        lstAttachments.DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        };
        lstAttachments.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
                AddFiles(files);
        };
    }

    private void ChooseFiles()
    {
        using var dialog = new OpenFileDialog { Multiselect = true, Title = "Chọn tệp đính kèm" };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            AddFiles(dialog.FileNames);
    }

    private void AddFiles(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            if (!File.Exists(path) || attachments.Contains(path, StringComparer.OrdinalIgnoreCase))
                continue;

            attachments.Add(path);
            lstAttachments.Items.Add($"{Path.GetFileName(path)}  ({FormatSize(new FileInfo(path).Length)})");
        }
        UpdateAttachmentInfo();
    }

    private void RemoveSelectedFiles()
    {
        var selected = lstAttachments.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
        foreach (int index in selected)
        {
            attachments.RemoveAt(index);
            lstAttachments.Items.RemoveAt(index);
        }
        UpdateAttachmentInfo();
    }

    private long TotalAttachmentBytes() =>
        attachments.Where(File.Exists).Sum(p => new FileInfo(p).Length);

    private void UpdateAttachmentInfo()
    {
        long total = TotalAttachmentBytes();
        lblAttachSize.Text = attachments.Count == 0
            ? "Chưa có tệp (có thể kéo thả tệp vào danh sách)"
            : $"{attachments.Count} tệp, tổng {FormatSize(total)}";
        lblAttachSize.ForeColor = total > EmailService.MaxAttachmentBytes ? Color.Firebrick : Color.DimGray;
        btnRemoveFile.Enabled = attachments.Count > 0;
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.##} MB",
    };

    private void ClearDraft()
    {
        txtTo.Clear();
        txtCc.Clear();
        txtSubject.Clear();
        txtBody.Clear();
        attachments.Clear();
        lstAttachments.Items.Clear();
        errors.Clear();
        UpdateAttachmentInfo();
        SetStatus("Sẵn sàng.");
    }

    private EmailDraft? ValidateDraft()
    {
        errors.Clear();
        bool ok = true;

        void Fail(Control control, string message)
        {
            errors.SetError(control, message);
            if (ok)
            {
                control.Focus();
                SetStatus(message, isError: true);
            }
            ok = false;
        }

        string from = txtFrom.Text.Trim();
        if (!EmailService.IsValidAddress(from))
            Fail(txtFrom, "Địa chỉ Gmail gửi không hợp lệ.");

        if (EmailService.NormalizeAppPassword(txtPassword.Text).Length == 0)
            Fail(txtPassword, "Vui lòng nhập App Password của Gmail.");

        var (to, badTo) = EmailService.ParseAddresses(txtTo.Text);
        if (badTo.Count > 0)
            Fail(txtTo, "Địa chỉ không hợp lệ: " + string.Join(", ", badTo));
        else if (to.Count == 0)
            Fail(txtTo, "Vui lòng nhập ít nhất một người nhận.");

        var (cc, badCc) = EmailService.ParseAddresses(txtCc.Text);
        if (badCc.Count > 0)
            Fail(txtCc, "Địa chỉ CC không hợp lệ: " + string.Join(", ", badCc));

        if (string.IsNullOrWhiteSpace(txtSubject.Text))
            Fail(txtSubject, "Vui lòng nhập tiêu đề.");

        var missing = attachments.Where(p => !File.Exists(p)).ToList();
        if (missing.Count > 0)
            Fail(lstAttachments, "Không tìm thấy tệp: " + string.Join(", ", missing.Select(Path.GetFileName)));
        else if (TotalAttachmentBytes() > EmailService.MaxAttachmentBytes)
            Fail(lstAttachments, "Tổng dung lượng tệp đính kèm vượt quá 25 MB (giới hạn của Gmail).");

        if (!ok)
            return null;

        return new EmailDraft(from, txtFromName.Text, to, cc, txtSubject.Text.Trim(), txtBody.Text, attachments.ToList());
    }

    private async Task SendAsync()
    {
        var draft = ValidateDraft();
        if (draft is null)
            return;

        SetBusy(true);
        txtLog.Clear();
        SetStatus($"Đang kết nối {EmailService.SmtpHost}:{EmailService.SmtpPort}...");

        try
        {
            var result = await EmailService.SendAsync(draft, txtPassword.Text, AppendLog);
            string response = result.ResponseText;
            if (result.RejectedRecipients.Count > 0)
                AppendLogLine("Bị từ chối: " + string.Join(", ", result.RejectedRecipients.Select(r => r.Address)));
            SetStatus($"Gửi thành công tới {draft.To.Count + draft.Cc.Count} người nhận. Server: {response}");
            MessageBox.Show(this, "Đã gửi email thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (AuthenticationException)
        {
            ShowError("Đăng nhập Gmail thất bại. Kiểm tra lại địa chỉ Gmail và App Password " +
                      "(không dùng mật khẩu tài khoản Google; tạo App Password tại myaccount.google.com/apppasswords).");
        }
        catch (SmtpCommandException ex)
        {
            ShowError($"Gmail từ chối email ({(int)ex.StatusCode}): {ex.Message}");
        }
        catch (Exception ex) when (ex is SmtpProtocolException or IOException or System.Net.Sockets.SocketException)
        {
            ShowError("Không kết nối được tới Gmail SMTP. Kiểm tra kết nối mạng hoặc tường lửa.\n" + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void AppendLog(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(text));
            return;
        }
        txtLog.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }

    private void AppendLogLine(string line)
    {
        txtLog.AppendText(Environment.NewLine + line);
    }

    private void ShowError(string message)
    {
        SetStatus(message, isError: true);
        MessageBox.Show(this, message, "Gửi thất bại", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void SetBusy(bool busy)
    {
        btnSend.Enabled = !busy;
        btnClear.Enabled = !busy;
        btnAddFile.Enabled = !busy;
        btnRemoveFile.Enabled = !busy && attachments.Count > 0;
        UseWaitCursor = busy;
    }

    private void SetStatus(string text, bool isError = false)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = isError ? Color.Firebrick : SystemColors.ControlText;
    }
}
