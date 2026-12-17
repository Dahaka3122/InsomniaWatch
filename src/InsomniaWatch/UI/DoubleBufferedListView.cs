using System.ComponentModel;
using System.Runtime.InteropServices;

namespace InsomniaWatch.UI;

/// <summary>
/// Lista <see cref="ListView"/> z włączonym podwójnym buforowaniem oraz wyrównaną siatką kolumn względem nagłówka.
/// </summary>
public sealed class DoubleBufferedListView : ListView
{
    private const int WmHScroll = 0x0114;
    private const int WmPrintClient = 0x0318;
    private const int WmReflectNotify = 0x204E;
    private const int NmCustomDrawCode = -12;
    private const int CddsPrePaint = 0x00000001;
    private const int CddsPostPaint = 0x00000002;
    private const int CdrfNotifyPostPaint = 0x00000010;
    private const int LvmGetItemCount = 0x1004;
    private const int LvmGetItemRect = 0x100E;
    private const int LvmGetHeader = 0x101F;
    private const int LvmGetTopIndex = 0x1027;
    private const int LvirBounds = 0;
    private const int HdmGetItemCount = 0x1200;
    private const int HdmGetItemRect = 0x1207;
    private const int PsSolid = 0;

    private static readonly int NmHdrCodeOffset = Marshal.OffsetOf<NmHdr>(nameof(NmHdr.Code)).ToInt32();
    private static readonly int NmcdDrawStageOffset = Marshal.OffsetOf<NmCustomDraw>(nameof(NmCustomDraw.DwDrawStage)).ToInt32();
    private static readonly int NmcdHdcOffset = Marshal.OffsetOf<NmCustomDraw>(nameof(NmCustomDraw.Hdc)).ToInt32();

    private bool _showCustomGridLines;
    private bool _paintedGridInPrint;
    private IntPtr _gridPen;
    private int _gridPenColorRef = -1;

    public DoubleBufferedListView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        UpdateStyles();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public new bool GridLines
    {
        get => _showCustomGridLines;
        set
        {
            _showCustomGridLines = value;
            if (base.GridLines)
            {
                base.GridLines = false;
            }

            if (IsHandleCreated)
            {
                Invalidate();
            }
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        if (base.GridLines)
        {
            _showCustomGridLines = true;
            base.GridLines = false;
        }

        base.OnHandleCreated(e);
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        ReleaseGridPen();
        base.OnBackColorChanged(e);
    }

    protected override void Dispose(bool disposing)
    {
        ReleaseGridPen();
        base.Dispose(disposing);
    }

    protected override void OnColumnWidthChanging(ColumnWidthChangingEventArgs e)
    {
        base.OnColumnWidthChanging(e);
        if (_showCustomGridLines && IsHandleCreated)
        {
            Invalidate();
        }
    }

    protected override void OnColumnWidthChanged(ColumnWidthChangedEventArgs e)
    {
        base.OnColumnWidthChanged(e);
        if (_showCustomGridLines && IsHandleCreated)
        {
            Invalidate();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmReflectNotify &&
            _showCustomGridLines &&
            View == View.Details &&
            Columns.Count > 0 &&
            m.LParam != IntPtr.Zero)
        {
            if (Marshal.ReadInt32(m.LParam, NmHdrCodeOffset) == NmCustomDrawCode)
            {
                int drawStage = Marshal.ReadInt32(m.LParam, NmcdDrawStageOffset);
                if (drawStage == CddsPrePaint)
                {
                    base.WndProc(ref m);
                    m.Result = (IntPtr)(m.Result.ToInt64() | CdrfNotifyPostPaint);
                    return;
                }

                if (drawStage == CddsPostPaint)
                {
                    base.WndProc(ref m);
                    IntPtr hdc = Marshal.ReadIntPtr(m.LParam, NmcdHdcOffset);
                    if (hdc != IntPtr.Zero)
                    {
                        DrawAlignedGridLines(hdc);
                        _paintedGridInPrint = true;
                    }

                    return;
                }
            }
        }

        if (m.Msg == WmPrintClient)
        {
            _paintedGridInPrint = false;
            base.WndProc(ref m);
            if (!_paintedGridInPrint &&
                _showCustomGridLines &&
                View == View.Details &&
                Columns.Count > 0 &&
                m.WParam != IntPtr.Zero)
            {
                DrawAlignedGridLines(m.WParam);
            }

            return;
        }

        if (m.Msg == WmHScroll)
        {
            base.WndProc(ref m);
            if (_showCustomGridLines && IsHandleCreated)
            {
                Invalidate();
            }

            return;
        }

        base.WndProc(ref m);
    }

    private void DrawAlignedGridLines(IntPtr hdc)
    {
        int clientWidth = ClientSize.Width;
        int clientHeight = ClientSize.Height;
        if (clientWidth <= 0 || clientHeight <= 0)
        {
            return;
        }

        IntPtr headerHandle = SendMessage(Handle, LvmGetHeader, IntPtr.Zero, IntPtr.Zero);
        if (headerHandle == IntPtr.Zero)
        {
            return;
        }

        int headerCount = (int)SendMessage(headerHandle, HdmGetItemCount, IntPtr.Zero, IntPtr.Zero);
        if (headerCount <= 0)
        {
            return;
        }

        if (!GetWindowRect(headerHandle, out var headerWindowRect))
        {
            return;
        }

        _ = MapWindowPoints(IntPtr.Zero, Handle, ref headerWindowRect, 2);
        int headerBottom = Math.Max(0, headerWindowRect.Bottom);
        if (headerBottom >= clientHeight)
        {
            return;
        }

        IntPtr pen = GetOrCreateGridPen();
        if (pen == IntPtr.Zero)
        {
            return;
        }

        int savedDc = SaveDC(hdc);
        IntPtr oldPen = IntPtr.Zero;

        try
        {
            _ = IntersectClipRect(hdc, 0, headerBottom, clientWidth, clientHeight);
            oldPen = SelectObject(hdc, pen);

            for (int i = 0; i < headerCount; i++)
            {
                if (SendMessageRect(headerHandle, HdmGetItemRect, (IntPtr)i, out var itemRect) == IntPtr.Zero)
                {
                    continue;
                }

                _ = MapWindowPoints(headerHandle, Handle, ref itemRect, 2);
                int x = itemRect.Right - 1;
                if (x >= 0 && x < clientWidth)
                {
                    _ = MoveToEx(hdc, x, headerBottom, IntPtr.Zero);
                    _ = LineTo(hdc, x, clientHeight);
                }
            }

            int itemCount = (int)SendMessage(Handle, LvmGetItemCount, IntPtr.Zero, IntPtr.Zero);
            int topIndex = itemCount > 0
                ? Math.Max(0, (int)SendMessage(Handle, LvmGetTopIndex, IntPtr.Zero, IntPtr.Zero))
                : 0;

            bool drewItemRows = false;
            if (itemCount > 0 && topIndex < itemCount)
            {
                var firstRect = new Rect { Left = LvirBounds };
                if (SendMessageRefRect(Handle, LvmGetItemRect, (IntPtr)topIndex, ref firstRect) != IntPtr.Zero)
                {
                    drewItemRows = true;
                    int rowHeight = Math.Max(16, firstRect.Bottom - firstRect.Top);
                    int lastY = headerBottom;

                    for (int i = topIndex; i < itemCount; i++)
                    {
                        var itemRect = new Rect { Left = LvirBounds };
                        if (SendMessageRefRect(Handle, LvmGetItemRect, (IntPtr)i, ref itemRect) == IntPtr.Zero)
                        {
                            break;
                        }

                        int y = itemRect.Bottom - 1;
                        if (y >= clientHeight)
                        {
                            break;
                        }

                        if (y >= headerBottom)
                        {
                            _ = MoveToEx(hdc, 0, y, IntPtr.Zero);
                            _ = LineTo(hdc, clientWidth, y);
                            lastY = y;
                        }
                    }

                    for (int y = lastY + rowHeight; y < clientHeight; y += rowHeight)
                    {
                        _ = MoveToEx(hdc, 0, y, IntPtr.Zero);
                        _ = LineTo(hdc, clientWidth, y);
                    }
                }
            }

            if (!drewItemRows)
            {
                int rowHeight = Math.Max(20, Font.Height + 6);
                for (int y = headerBottom + rowHeight - 1; y < clientHeight; y += rowHeight)
                {
                    _ = MoveToEx(hdc, 0, y, IntPtr.Zero);
                    _ = LineTo(hdc, clientWidth, y);
                }
            }
        }
        finally
        {
            if (oldPen != IntPtr.Zero)
            {
                _ = SelectObject(hdc, oldPen);
            }

            if (savedDc != 0)
            {
                _ = RestoreDC(hdc, savedDc);
            }
        }
    }

    private IntPtr GetOrCreateGridPen()
    {
        Color lineColor = BackColor.GetBrightness() < 0.5f
            ? Color.FromArgb(88, 93, 104)
            : Color.FromArgb(218, 222, 228);
        int colorRef = ColorTranslator.ToWin32(lineColor);

        if (_gridPen == IntPtr.Zero || _gridPenColorRef != colorRef)
        {
            ReleaseGridPen();
            _gridPen = CreatePen(PsSolid, 1, colorRef);
            _gridPenColorRef = _gridPen != IntPtr.Zero ? colorRef : -1;
        }

        return _gridPen;
    }

    private void ReleaseGridPen()
    {
        IntPtr pen = Interlocked.Exchange(ref _gridPen, IntPtr.Zero);
        _gridPenColorRef = -1;
        if (pen != IntPtr.Zero)
        {
            _ = DeleteObject(pen);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessageRect(IntPtr hWnd, int msg, IntPtr wParam, out Rect lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessageRefRect(IntPtr hWnd, int msg, IntPtr wParam, ref Rect lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern int MapWindowPoints(IntPtr hWndFrom, IntPtr hWndTo, ref Rect lpPoints, uint cPoints);

    [DllImport("gdi32.dll")]
    private static extern int SaveDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RestoreDC(IntPtr hdc, int nSavedDc);

    [DllImport("gdi32.dll")]
    private static extern int IntersectClipRect(IntPtr hdc, int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreatePen(int iStyle, int cWidth, int color);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MoveToEx(IntPtr hdc, int x, int y, IntPtr lppt);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LineTo(IntPtr hdc, int x, int y);

    [StructLayout(LayoutKind.Sequential)]
    private struct NmHdr
    {
        public IntPtr HwndFrom;
        public IntPtr IdFrom;
        public int Code;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NmCustomDraw
    {
        public NmHdr Hdr;
        public int DwDrawStage;
        public IntPtr Hdc;
        public Rect Rc;
        public IntPtr DwItemSpec;
        public uint UItemState;
        public IntPtr LItemlParam;
    }
}
