using System.Runtime.InteropServices;
using System.Windows.Threading;
using AllConvert.Core.Services;

namespace AllConvert.App.Services;

/// <summary>
/// Zero-lag Win32 cursor &amp; modifier watcher that opens the Radial Donut Wheel
/// when the user holds Ctrl while dragging files anywhere on Windows (Explorer / Desktop / Browser).
/// </summary>
public sealed class GlobalDragTriggerService : IDisposable
{
    private const int VK_LBUTTON = 0x01;
    private const int VK_TAB = 0x09;
    private const int VK_CONTROL = 0x11;
    private const int VK_ESCAPE = 0x1B;
    private const double DragThresholdPx = 22.0;

    private readonly SettingsService _settingsService;
    private readonly DispatcherTimer _pollTimer;

    private bool _wasLeftDown;
    private POINT _dragOrigin;
    private bool _triggeredForCurrentDrag;
    private bool _isWatchingActiveDragOverlay;
    private bool _wasTabDown;

    public GlobalDragTriggerService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(30)
        };
        _pollTimer.Tick += OnPollTick;
    }

    public void Start() => _pollTimer.Start();

    public void NotifyOverlayOpenedForDrag()
    {
        _isWatchingActiveDragOverlay = true;
        _wasTabDown = IsKeyDown(VK_TAB);
    }

    public void NotifyOverlayClosed()
    {
        _isWatchingActiveDragOverlay = false;
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        if (!OperatingSystem.IsWindows()) return;

        var leftDown = IsKeyDown(VK_LBUTTON);
        if (!GetCursorPos(out var curPt)) return;

        if (leftDown && !_wasLeftDown)
        {
            _dragOrigin = curPt;
            _triggeredForCurrentDrag = false;
        }
        else if (leftDown && _wasLeftDown)
        {
            if (!_triggeredForCurrentDrag && !_isWatchingActiveDragOverlay)
            {
                var dx = curPt.X - _dragOrigin.X;
                var dy = curPt.Y - _dragOrigin.Y;
                var dist = Math.Sqrt(dx * dx + dy * dy);

                if (dist >= DragThresholdPx && IsKeyDown(VK_CONTROL))
                {
                    var settings = _settingsService.Load();
                    if (settings.EnableCtrlDragWheel)
                    {
                        _triggeredForCurrentDrag = true;
                        CtrlDragDetected?.Invoke(this, (curPt.X, curPt.Y));
                    }
                }
            }

            if (_isWatchingActiveDragOverlay)
            {
                if (IsKeyDown(VK_ESCAPE))
                {
                    EscapePressedDuringDrag?.Invoke(this, EventArgs.Empty);
                }

                var tabDown = IsKeyDown(VK_TAB);
                if (tabDown && !_wasTabDown)
                {
                    TabPressedDuringDrag?.Invoke(this, EventArgs.Empty);
                }
                _wasTabDown = tabDown;
            }
        }
        else if (!leftDown && _wasLeftDown)
        {
            _triggeredForCurrentDrag = false;
            if (_isWatchingActiveDragOverlay)
            {
                DragMouseReleased?.Invoke(this, EventArgs.Empty);
            }
        }

        _wasLeftDown = leftDown;
    }

    public static (int X, int Y) GetCurrentCursorScreenPixels()
        => GetCursorPos(out var pt) ? (pt.X, pt.Y) : (400, 400);

    private static bool IsKeyDown(int vKey)
        => (GetAsyncKeyState(vKey) & 0x8000) != 0;

    public void Dispose() => _pollTimer.Stop();

    public event EventHandler<(int ScreenX, int ScreenY)>? CtrlDragDetected;
    public event EventHandler? EscapePressedDuringDrag;
    public event EventHandler? TabPressedDuringDrag;
    public event EventHandler? DragMouseReleased;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);
}
