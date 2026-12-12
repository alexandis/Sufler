using System;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using Sufler.Downloads;

namespace Sufler.UI;

internal sealed class DownloadProgressForm : Form
{
    private const int ProgressScale = 1000;
    private readonly Label _title = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = ProgressScale, Width = 420, Height = 20 };
    private readonly Label _details = new() { AutoSize = true, Margin = new Padding(0, 6, 0, 8) };
    private readonly Button _cancel = new() { Text = "Скасувати", AutoSize = true, Anchor = AnchorStyles.Right };
    private readonly CancellationTokenSource _cancellation = new();

    public DownloadProgressForm()
    {
        Text = "Sufler — завантаження";
        Icon = AppIcons.Window;
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Padding = new Padding(14),
            Dock = DockStyle.Fill
        };
        layout.Controls.Add(_title);
        layout.Controls.Add(_progress);
        layout.Controls.Add(_details);
        layout.Controls.Add(_cancel);
        Controls.Add(layout);
        _title.Text = "Підготовка…";
        _cancel.Click += (_, _) => Cancel();
    }

    public CancellationToken Token => _cancellation.Token;

    public IProgress<DownloadStatus> CreateProgress()
    {
        return new Progress<DownloadStatus>(Report);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            Cancel();
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cancellation.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Cancel()
    {
        if (!_cancellation.IsCancellationRequested)
        {
            _cancellation.Cancel();
        }
        _cancel.Enabled = false;
    }

    private void Report(DownloadStatus status)
    {
        if (IsDisposed)
        {
            return;
        }
        _title.Text = status.Title;
        if (status.Total is long total && total > 0)
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = (int)Math.Clamp(status.Received * ProgressScale / total, 0, ProgressScale);
            _details.Text = $"{Megabytes(status.Received)} з {Megabytes(total)} МБ";
            return;
        }
        _progress.Style = ProgressBarStyle.Marquee;
        _details.Text = status.Received > 0 ? $"{Megabytes(status.Received)} МБ" : string.Empty;
    }

    private static string Megabytes(long bytes)
    {
        return (bytes / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture);
    }
}
