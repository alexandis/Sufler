using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Sufler.Core;
using Sufler.Native;

namespace Sufler.UI;

// Topmost list that never takes focus, so the target app keeps the caret while it is shown or clicked.
internal sealed class SuggestionPopup : Form
{
    private const string FooterText = "Tab / Shift+Tab — select    Enter — insert    Esc — close";

    private const TextFormatFlags MeasureFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

    private const TextFormatFlags DrawFlags = MeasureFlags | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;

    private readonly List<Rectangle> _rows = [];
    private IReadOnlyList<Suggestion> _items = [];
    private Rectangle _footer;
    private int _selected = -1;
    private int _hover = -1;
    private float _scale = 1f;
    private Font? _mainFont;
    private Font? _hintFont;
    private PopupPalette _palette = PopupPalette.Light;

    public SuggestionPopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Text = "Sufler";
        Size = new Size(1, 1);
    }

    public event Action<int>? ItemChosen;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float FontSizePoints { get; set; } = 10f;

    public bool HasSelection => _selected >= 0 && _selected < _items.Count;

    public int SelectedIndex => _selected;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
            parameters.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            return parameters;
        }
    }

    // anchor: caret rectangle in screen coordinates; the list goes below it, or above when there is no room.
    public void ShowItems(IReadOnlyList<Suggestion> items, Rectangle anchor)
    {
        _items = items;
        _selected = -1;
        _hover = -1;
        var anchorPoint = new Point(anchor.Left, anchor.Bottom);
        _scale = DpiForPoint(anchorPoint) / 96f;
        _palette = PopupPalette.Current();
        CreateFonts();
        var area = Screen.FromPoint(anchorPoint).WorkingArea;
        var size = ComputeLayout(area);
        var gap = Px(4);
        var x = Math.Max(area.Left, Math.Min(anchor.Left, area.Right - size.Width));
        var y = anchor.Bottom + gap;
        if (y + size.Height > area.Bottom)
        {
            y = Math.Max(area.Top, anchor.Top - gap - size.Height);
        }
        Bounds = new Rectangle(x, y, size.Width, size.Height);
        if (!Visible)
        {
            Show();
        }
        var flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE;
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, flags);
        Invalidate();
    }

    public void MoveSelection(int delta)
    {
        if (_items.Count == 0)
        {
            return;
        }
        if (_selected < 0)
        {
            _selected = delta > 0 ? 0 : _items.Count - 1;
        }
        else
        {
            _selected = (_selected + delta + _items.Count) % _items.Count;
        }
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
            return;
        }
        if (m.Msg == NativeMethods.WM_DPICHANGED)
        {
            // Layout is already computed for the target monitor's DPI.
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_mainFont == null || _hintFont == null)
        {
            return;
        }
        var graphics = e.Graphics;
        graphics.Clear(_palette.Background);
        using (var border = new Pen(_palette.Border))
        {
            graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }
        var padding = Px(8);
        var rowPadding = Px(4);
        var accentWidth = Px(3);
        for (var i = 0; i < _rows.Count && i < _items.Count; i++)
        {
            var row = _rows[i];
            var item = _items[i];
            var selected = i == _selected;
            if (selected || i == _hover)
            {
                using var background = new SolidBrush(selected ? _palette.Selection : _palette.Hover);
                graphics.FillRectangle(background, row);
            }
            using (var accent = new SolidBrush(PopupPalette.Accent(item.Kind)))
            {
                graphics.FillRectangle(accent, row.Left + Px(4), row.Top + rowPadding, accentWidth, row.Height - rowPadding * 2);
            }
            var textLeft = row.Left + padding + accentWidth + Px(2);
            var textWidth = row.Right - textLeft - padding;
            var mainRect = new Rectangle(textLeft, row.Top + rowPadding, textWidth, _mainFont.Height);
            var textColor = selected ? _palette.SelectionText : _palette.Text;
            TextRenderer.DrawText(graphics, item.Display, _mainFont, mainRect, textColor, DrawFlags);
            if (item.Hint.Length > 0)
            {
                var hintRect = new Rectangle(textLeft, mainRect.Bottom, textWidth, _hintFont.Height);
                var hintColor = selected ? _palette.SelectionHint : _palette.Hint;
                TextRenderer.DrawText(graphics, item.Hint, _hintFont, hintRect, hintColor, DrawFlags);
            }
        }
        using (var separator = new Pen(_palette.Border))
        {
            graphics.DrawLine(separator, _footer.Left + 1, _footer.Top, _footer.Right - 2, _footer.Top);
        }
        var footerRect = new Rectangle(_footer.Left + padding, _footer.Top, _footer.Width - padding * 2, _footer.Height);
        TextRenderer.DrawText(graphics, FooterText, _hintFont, footerRect, _palette.Hint, DrawFlags);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = HitTest(e.Location);
        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index != _hover)
        {
            _hover = index;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != -1)
        {
            _hover = -1;
            Invalidate();
        }
    }

    // Chosen on release: the global mouse hook sees the release while the popup is still visible,
    // so the click is not mistaken for a click in the text.
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }
        var index = HitTest(e.Location);
        if (index >= 0)
        {
            ItemChosen?.Invoke(index);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _mainFont?.Dispose();
            _hintFont?.Dispose();
        }
        base.Dispose(disposing);
    }

    private Size ComputeLayout(Rectangle area)
    {
        var padding = Px(8);
        var rowPadding = Px(4);
        var accentWidth = Px(3);
        var minWidth = Px(200);
        var maxWidth = Math.Max(minWidth, Math.Min(area.Width * 6 / 10, Px(760)));
        var mainFont = _mainFont!;
        var hintFont = _hintFont!;
        var contentWidth = TextRenderer.MeasureText(FooterText, hintFont, Size.Empty, MeasureFlags).Width;
        var heights = new List<int>(_items.Count);
        foreach (var item in _items)
        {
            contentWidth = Math.Max(contentWidth, TextRenderer.MeasureText(item.Display, mainFont, Size.Empty, MeasureFlags).Width);
            var height = mainFont.Height + rowPadding * 2;
            if (item.Hint.Length > 0)
            {
                contentWidth = Math.Max(contentWidth, TextRenderer.MeasureText(item.Hint, hintFont, Size.Empty, MeasureFlags).Width);
                height += hintFont.Height;
            }
            heights.Add(height);
        }
        var width = Math.Clamp(contentWidth + padding * 2 + accentWidth + Px(2), minWidth, maxWidth);
        _rows.Clear();
        var y = Px(3);
        foreach (var height in heights)
        {
            _rows.Add(new Rectangle(1, y, width - 2, height));
            y += height;
        }
        _footer = new Rectangle(0, y + Px(3), width, hintFont.Height + Px(8));
        return new Size(width, _footer.Bottom + Px(1));
    }

    private int HitTest(Point point)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].Contains(point))
            {
                return i;
            }
        }
        return -1;
    }

    private void CreateFonts()
    {
        var pixels = FontSizePoints * 96f * _scale / 72f;
        _mainFont?.Dispose();
        _hintFont?.Dispose();
        _mainFont = new Font("Segoe UI", pixels, FontStyle.Regular, GraphicsUnit.Pixel);
        _hintFont = new Font("Segoe UI", pixels * 0.85f, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    private int Px(int value)
    {
        return (int)Math.Round(value * _scale);
    }

    private static float DpiForPoint(Point point)
    {
        var nativePoint = new NativeMethods.POINT { X = point.X, Y = point.Y };
        var monitor = NativeMethods.MonitorFromPoint(nativePoint, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor != IntPtr.Zero && NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MDT_EFFECTIVE_DPI, out var dpi, out _) == 0)
        {
            return dpi;
        }
        return 96f;
    }
}
