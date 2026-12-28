namespace InsomniaWatch.UI;

/// <summary>
/// Zarządza ograniczeniami rozmiaru i położenia okna względem obszaru roboczego monitora i DPI.
/// </summary>
internal sealed class WindowPlacement
{
    private readonly Form _form;
    private readonly int _baseMinWidth;
    private readonly int _baseMinHeight;
    private readonly Func<bool> _isExiting;

    private Rectangle _lastClampedWorkArea;
    private FormWindowState _lastClampedWindowState;
    private int _lastClampedDpi;
    private bool _clampingWindowBounds;

    public WindowPlacement(Form form, int baseMinWidth, int baseMinHeight, Func<bool> isExiting)
    {
        _form = form;
        _baseMinWidth = baseMinWidth;
        _baseMinHeight = baseMinHeight;
        _isExiting = isExiting;
    }

    public void ClampToWorkingArea(Rectangle? suggestedBounds = null)
    {
        if (_clampingWindowBounds || _form.IsDisposed || _isExiting())
        {
            return;
        }

        _clampingWindowBounds = true;
        try
        {
            Screen? screen = suggestedBounds is { Width: > 0, Height: > 0 } rect
                ? Screen.FromRectangle(rect)
                : _form.IsHandleCreated
                    ? Screen.FromControl(_form)
                    : Screen.FromPoint(Cursor.Position);
            screen ??= Screen.PrimaryScreen;
            Rectangle workArea = screen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
            Size desiredMinSize = new Size(
                _form.LogicalToDeviceUnits(_baseMinWidth),
                _form.LogicalToDeviceUnits(_baseMinHeight));

            var (minSize, clampedSize) = ComputeClampedWindowSizes(desiredMinSize, _form.Size, workArea);
            if (_form.MinimumSize != minSize)
            {
                _form.MinimumSize = minSize;
            }

            if (_form.WindowState == FormWindowState.Normal && _form.Size != clampedSize)
            {
                _form.Size = clampedSize;
            }

            EnsureLocationWithinWorkingArea(workArea);

            _lastClampedWorkArea = workArea;
            _lastClampedWindowState = _form.WindowState;
            _lastClampedDpi = _form.DeviceDpi;
        }
        finally
        {
            _clampingWindowBounds = false;
        }
    }

    public bool RefreshIfScreenChanged()
    {
        if (!CanAdjustVisibleWindow())
        {
            return false;
        }

        Rectangle workArea = GetCurrentWorkArea();
        if (workArea == _lastClampedWorkArea
            && _form.WindowState == _lastClampedWindowState
            && _form.DeviceDpi == _lastClampedDpi)
        {
            return false;
        }

        ClampToWorkingArea();
        return true;
    }

    public bool HandleResizeEnd()
    {
        if (!CanAdjustVisibleWindow())
        {
            return false;
        }

        Rectangle workArea = GetCurrentWorkArea();
        if (workArea.IsEmpty)
        {
            return false;
        }

        if (workArea != _lastClampedWorkArea
            || _form.WindowState != _lastClampedWindowState
            || _form.DeviceDpi != _lastClampedDpi
            || (_form.WindowState == FormWindowState.Normal
                && (_form.Size.Width > workArea.Width || _form.Size.Height > workArea.Height)))
        {
            ClampToWorkingArea();
            return true;
        }

        if (_form.WindowState == FormWindowState.Normal)
        {
            EnsureLocationWithinWorkingArea(workArea);
        }

        return false;
    }

    public bool HandleRestoreToNormal()
    {
        if (_form.WindowState != FormWindowState.Normal || _lastClampedWindowState == FormWindowState.Normal)
        {
            return false;
        }

        return RefreshIfScreenChanged();
    }

    internal static (Size MinimumSize, Size ClampedSize) ComputeClampedWindowSizes(
        Size desiredMinSize,
        Size currentSize,
        Rectangle workArea)
    {
        int maxMinWidth = Math.Max(320, workArea.Width - 24);
        int maxMinHeight = Math.Max(240, workArea.Height - 24);

        Size minSize = new Size(
            Math.Min(desiredMinSize.Width, maxMinWidth),
            Math.Min(desiredMinSize.Height, maxMinHeight));

        int clampedWidth = Math.Clamp(currentSize.Width, minSize.Width, Math.Max(minSize.Width, workArea.Width));
        int clampedHeight = Math.Clamp(currentSize.Height, minSize.Height, Math.Max(minSize.Height, workArea.Height));

        return (minSize, new Size(clampedWidth, clampedHeight));
    }

    internal static Point ClampLocationToWorkingArea(
        Point currentLocation,
        Size windowSize,
        Rectangle workArea)
    {
        int maxX = Math.Max(workArea.Left, workArea.Right - windowSize.Width);
        int maxY = Math.Max(workArea.Top, workArea.Bottom - windowSize.Height);
        int x = Math.Clamp(currentLocation.X, workArea.Left, maxX);
        int y = Math.Clamp(currentLocation.Y, workArea.Top, maxY);
        return new Point(x, y);
    }

    private bool CanAdjustVisibleWindow() =>
        !_clampingWindowBounds
        && _form.IsHandleCreated
        && _form.Visible
        && _form.WindowState != FormWindowState.Minimized
        && !_form.IsDisposed
        && !_isExiting();

    private Rectangle GetCurrentWorkArea() =>
        (Screen.FromControl(_form) ?? Screen.PrimaryScreen)?.WorkingArea ?? Rectangle.Empty;

    private void EnsureLocationWithinWorkingArea(Rectangle workArea)
    {
        if (!_form.IsHandleCreated
            || !_form.Visible
            || _form.WindowState != FormWindowState.Normal
            || _form.IsDisposed
            || _isExiting())
        {
            return;
        }

        Point clampedLocation = ClampLocationToWorkingArea(_form.Location, _form.Size, workArea);
        if (_form.Location == clampedLocation)
        {
            return;
        }

        bool previousGuard = _clampingWindowBounds;
        _clampingWindowBounds = true;
        try
        {
            _form.Location = clampedLocation;
        }
        finally
        {
            _clampingWindowBounds = previousGuard;
        }
    }
}
