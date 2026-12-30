using System.Windows;
using System.Windows.Threading;
using Vcm.App.Services;
using Vcm.Core;

namespace Vcm.App.Toolbar;

/// <summary>
/// Shows the toolbar on the main monitor or on all monitors and applies the hide rules. Purely event driven:
/// it refreshes on state changes and once more when the 500 ms flash after a change expires.
/// </summary>
internal sealed class ToolbarManager : IDisposable
{
    private readonly VcmEngine _engine;
    private readonly Func<VcmSettings> _settings;
    private readonly DispatcherTimer _flashTimer;
    private readonly List<ToolbarWindow> _windows = [];
    private bool _flashActive;
    private bool _enabled;
    private bool? _lastShow;

    public ToolbarManager(VcmEngine engine, Func<VcmSettings> settings, Dispatcher dispatcher)
    {
        _engine = engine;
        _settings = settings;
        _flashTimer = new DispatcherTimer(ToolbarLogic.FlashDuration, DispatcherPriority.Normal, (_, _) =>
        {
            _flashTimer!.Stop();
            _flashActive = false;
            Refresh();
        }, dispatcher);
        _flashTimer.Stop();
    }

    public event Action<VcmDevice>? Clicked;

    public void Show()
    {
        _enabled = true;
        Rebuild();
    }

    public void Hide()
    {
        _enabled = false;
        _flashTimer.Stop();
        _flashActive = false;
        CloseWindows();
    }

    /// <summary>Recreates the windows, e.g. after position, monitor or display configuration changes.</summary>
    public void Rebuild()
    {
        CloseWindows();
        if (!_enabled)
        {
            return;
        }

        var settings = _settings();
        var monitors = Monitors.GetAll();
        var targets = settings.ToolbarMonitor == ToolbarMonitors.All
            ? monitors
            : monitors.Where(m => m.IsPrimary).Take(1).ToList();

        foreach (var monitor in targets)
        {
            var window = new ToolbarWindow(monitor.Handle, settings.ToolbarPosition);
            window.Clicked += device => Clicked?.Invoke(device);
            _windows.Add(window);
        }
        Refresh();
    }

    /// <summary>Called after every mute change: keeps the toolbar visible for the flash duration.</summary>
    public void Flash()
    {
        _flashActive = true;
        _flashTimer.Stop();
        _flashTimer.Start();
        Refresh();
    }

    public void Refresh()
    {
        if (_windows.Count == 0)
        {
            return;
        }

        string hideMode = _settings().ToolbarHide;
        bool micMuted = _engine.MicrophoneMuted;
        bool cameraInUse = _engine.CameraInUse;
        bool cameraMuted = _engine.CameraMuted;
        bool show = ToolbarLogic.ShouldShow(hideMode, cameraInUse, cameraMuted, micMuted, _flashActive);
        var visual = ToolbarLogic.GetVisual(micMuted, cameraInUse, cameraMuted);
        bool dark = SystemTheme.AppsUseDarkTheme;

        if (show != _lastShow)
        {
            _lastShow = show;
            Logger.Info($"Toolbar {(show ? "shown" : "hidden")}: hide='{hideMode}', micMuted={micMuted}, " +
                $"cameraInUse={cameraInUse}, cameraMuted={cameraMuted}, flash={_flashActive}");
        }

        foreach (var window in _windows)
        {
            window.Render(visual, dark);
            // Visibility is set synchronously by Show()/Hide(); IsVisible is computed by WPF from the presentation
            // source and was not reliable right after the first Show(), which left the toolbar stuck on screen.
            bool visible = window.Visibility == Visibility.Visible;
            if (show && !visible)
            {
                window.Show();
                window.Reposition();
            }
            else if (!show && visible)
            {
                window.Hide();
            }
        }
    }

    private void CloseWindows()
    {
        foreach (var window in _windows) window.Close();
        _windows.Clear();
        _lastShow = null;
    }

    public void Dispose()
    {
        _flashTimer.Stop();
        CloseWindows();
    }
}
