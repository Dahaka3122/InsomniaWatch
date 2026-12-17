using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace InsomniaWatch.UI;

public enum TrayIconState
{
    Clear,
    Blocked,
    NeedsElevation
}

/// <summary>
/// Generuje i przechowuje lekkie ikony zasobnika systemowego bez wycieków uchwytów GDI.
/// </summary>
public sealed class TrayIconSet : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private readonly Icon _clearIcon;
    private readonly Icon _blockedIcon;
    private readonly Icon _needsElevationIcon;
    private bool _disposed;

    public TrayIconSet()
    {
        _clearIcon = CreateEyeIcon(
            badgeColor: Color.FromArgb(16, 185, 129),
            isOpenEye: false,
            showLockDot: false);

        _blockedIcon = CreateEyeIcon(
            badgeColor: Color.FromArgb(245, 158, 11),
            isOpenEye: true,
            showLockDot: false);

        _needsElevationIcon = CreateEyeIcon(
            badgeColor: Color.FromArgb(100, 116, 139),
            isOpenEye: false,
            showLockDot: true);
    }

    public Icon GetIcon(TrayIconState state) => state switch
    {
        TrayIconState.Blocked => _blockedIcon,
        TrayIconState.NeedsElevation => _needsElevationIcon,
        _ => _clearIcon
    };

    private static Icon CreateEyeIcon(Color badgeColor, bool isOpenEye, bool showLockDot)
    {
        const int size = 32;
        using var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using (var bgBrush = new SolidBrush(badgeColor))
        using (var borderPen = new Pen(Color.FromArgb(40, 0, 0, 0), 1.5f))
        {
            g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);
            g.DrawEllipse(borderPen, 2, 2, size - 4, size - 4);
        }

        if (isOpenEye)
        {
            using var eyePath = new GraphicsPath();
            eyePath.AddArc(5, 8, 22, 16, 195, 150);
            eyePath.AddArc(5, 8, 22, 16, 15, 150);
            eyePath.CloseFigure();

            using var whiteBrush = new SolidBrush(Color.White);
            using var pupilBrush = new SolidBrush(Color.FromArgb(30, 41, 59));
            g.FillPath(whiteBrush, eyePath);
            g.FillEllipse(pupilBrush, 12, 12, 8, 8);
        }
        else
        {
            using var arcPen = new Pen(Color.White, 2.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawArc(arcPen, 7, 9, 18, 14, 20, 140);
            g.DrawLine(arcPen, 16, 23, 16, 25);
            g.DrawLine(arcPen, 10, 21, 9, 23);
            g.DrawLine(arcPen, 22, 21, 23, 23);
        }

        if (showLockDot)
        {
            using var dotBrush = new SolidBrush(Color.FromArgb(251, 191, 36));
            using var dotPen = new Pen(Color.FromArgb(30, 41, 59), 1.5f);
            g.FillEllipse(dotBrush, 20, 20, 10, 10);
            g.DrawEllipse(dotPen, 20, 20, 10, 10);
        }

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _clearIcon.Dispose();
        _blockedIcon.Dispose();
        _needsElevationIcon.Dispose();
    }
}
