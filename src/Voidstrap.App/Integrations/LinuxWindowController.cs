using System;
using System.Text.Json;
using System.Windows;
using Voidstrap.Models.VoidstrapRPC;
using Voidstrap.Platform.Linux;
using Voidstrap.UI;

namespace Voidstrap.Integrations;

/// <summary>
/// Linux/X11 implementation of the game-driven window control RPC.
/// Wayland-only sessions are not supported by the current X11 interop layer.
/// </summary>
internal sealed class LinuxWindowController : IDisposable
{
    private const string LOG_IDENT = "LinuxWindowController";
    private const int MinWidth = 200;
    private const int MinHeight = 150;

    private readonly ActivityWatcher _activityWatcher;
    private readonly object _gate = new();
    private readonly HashSet<long> _permissionPrompts = [];
    private nint _window;
    private bool _disposed;
    private bool _titleChanged;
    private bool _transparencyChanged;
    private bool _warnedColorKey;
    private bool _boundsCaptured;
    private bool _decorationsChanged;
    private int _originalX;
    private int _originalY;
    private int _originalWidth;
    private int _originalHeight;
    private string _originalTitle = "Roblox";
    private long _universeId;

    public LinuxWindowController(ActivityWatcher activityWatcher)
    {
        _activityWatcher = activityWatcher;
        _universeId = activityWatcher.Data.UniverseId;
        _activityWatcher.OnRPCMessage += OnRpcMessage;
        _activityWatcher.OnGameJoin += OnGameJoin;
        _activityWatcher.OnGameLeave += OnGameLeave;
        _activityWatcher.ExpectsGameMessages = App.Settings.Prop.WindowControlEnabled;
        App.Logger.WriteLine(LOG_IDENT, "Linux window control initialized (X11/XWayland)");
    }

    public void ApplySettings()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _activityWatcher.ExpectsGameMessages = App.Settings.Prop.WindowControlEnabled;
            if (!App.Settings.Prop.WindowControlEnabled || !IsAllowed(_activityWatcher.Data.UniverseId))
                RestoreAll();
        }
    }

    private void OnGameJoin(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            RestoreAll();
            _universeId = _activityWatcher.Data.UniverseId;
            _window = 0;
        }
    }

    private void OnGameLeave(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            RestoreAll();
            _universeId = 0;
            _window = 0;
        }
    }

    private bool IsAllowed(long universeId)
    {
        var settings = App.Settings.Prop;
        return settings.WindowControlAllowAll || settings.WindowControlAllowedUniverses.Contains(universeId);
    }

    private void OnRpcMessage(object? sender, Message message)
    {
        if (_disposed)
            return;

        if (message.Command == "RequestWindowPermission")
        {
            RequestPermission();
            return;
        }

        var settings = App.Settings.Prop;
        if (!settings.WindowControlEnabled || !IsAllowed(_activityWatcher.Data.UniverseId))
            return;

        lock (_gate)
        {
            if (_disposed)
                return;

            switch (message.Command)
            {
                case "StartWindow":
                    EnsureWindow();
                    CaptureOriginalState();
                    break;

                case "StopWindow":
                    RestoreAll();
                    break;

                case "ResetWindow":
                    RestoreBounds();
                    break;

                case "SetWindow":
                    if (!settings.WindowControlMove)
                        return;
                    ApplyBounds(Read<WindowMessage>(message));
                    break;

                case "SetWindowBorderless":
                    if (!settings.WindowControlMove)
                        return;
                    ApplyBorderless(message.Data.ValueKind == JsonValueKind.True);
                    break;

                case "SetWindowTitle":
                    if (!settings.WindowControlTitle)
                        return;
                    ApplyTitle(message.Data.ValueKind == JsonValueKind.String ? message.Data.GetString() : null);
                    break;

                case "SetWindowTransparency":
                    if (!settings.WindowControlTransparency)
                        return;
                    ApplyTransparency(Read<WindowTransparencyMessage>(message));
                    break;
            }

            _activityWatcher.ReadFasterFor(TimeSpan.FromSeconds(5));
        }
    }

    private void RequestPermission()
    {
        long universeId = _activityWatcher.Data.UniverseId;
        var settings = App.Settings.Prop;
        if (!settings.WindowControlEnabled || universeId <= 0 || IsAllowed(universeId))
            return;

        if (settings.WindowControlDeniedUniverses.Contains(universeId))
            return;

        lock (_gate)
        {
            if (_disposed || !_permissionPrompts.Add(universeId))
                return;
        }

        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_disposed || !App.Settings.Prop.WindowControlEnabled)
                return;

            MessageBoxResult result = Frontend.ShowMessageBox(
                $"Allow this game (Universe ID {universeId}) to control the Roblox window? You can revoke access in VoidFunkin settings.",
                MessageBoxImage.Question,
                MessageBoxButton.YesNo);

            var current = App.Settings.Prop;
            if (result == MessageBoxResult.Yes)
            {
                if (!current.WindowControlAllowedUniverses.Contains(universeId))
                    current.WindowControlAllowedUniverses.Add(universeId);
                current.WindowControlDeniedUniverses.Remove(universeId);
                App.Logger.WriteLine(LOG_IDENT, $"Granted window control permission to universe {universeId}");
            }
            else if (!current.WindowControlDeniedUniverses.Contains(universeId))
            {
                current.WindowControlDeniedUniverses.Add(universeId);
                App.Logger.WriteLine(LOG_IDENT, $"Denied window control permission to universe {universeId}");
            }

            App.Settings.SaveDeferred();
        }));
    }

    private void EnsureWindow()
    {
        if (_window != 0 && LinuxWindowInterop.IsLiveWindow(_window))
            return;

        LinuxWindowGeometry geometry = LinuxWindowInterop.FindRuntimeWindow(_window);
        _window = geometry.Valid ? geometry.Window : 0;
    }

    private void CaptureOriginalState()
    {
        EnsureWindow();
        if (_window == 0 || _boundsCaptured)
            return;

        if (LinuxWindowInterop.TryGetWindowGeometry(_window, out _originalX, out _originalY, out _originalWidth, out _originalHeight))
        {
            _originalTitle = LinuxWindowInterop.ReadWindowTitle(_window);
            if (string.IsNullOrWhiteSpace(_originalTitle))
                _originalTitle = "Roblox";
            _boundsCaptured = true;
        }
    }

    private void ApplyBounds(WindowMessage? data)
    {
        if (data == null)
            return;
        if (data.Reset == true)
        {
            RestoreBounds();
            return;
        }

        EnsureWindow();
        CaptureOriginalState();
        if (_window == 0)
            return;

        if (!LinuxWindowInterop.TryGetWindowGeometry(_window, out int currentX, out int currentY, out int currentWidth, out int currentHeight))
            return;
        if (!LinuxWindowInterop.TryGetRootBounds(out int screenWidth, out int screenHeight))
            return;

        double scaleX = data.ScaleWidth is > 0 ? screenWidth / data.ScaleWidth.Value : 1;
        double scaleY = data.ScaleHeight is > 0 ? screenHeight / data.ScaleHeight.Value : 1;
        int x = data.X.HasValue ? (int)Math.Round(data.X.Value * scaleX) : currentX;
        int y = data.Y.HasValue ? (int)Math.Round(data.Y.Value * scaleY) : currentY;
        int width = data.Width.HasValue ? (int)Math.Round(data.Width.Value * scaleX) : currentWidth;
        int height = data.Height.HasValue ? (int)Math.Round(data.Height.Value * scaleY) : currentHeight;

        width = Math.Clamp(width, MinWidth, Math.Max(MinWidth, screenWidth));
        height = Math.Clamp(height, MinHeight, Math.Max(MinHeight, screenHeight));
        LinuxWindowInterop.TryMoveResize(_window, x, y, width, height);
    }

    private void RestoreBounds()
    {
        if (!_boundsCaptured)
            return;
        EnsureWindow();
        if (_window != 0)
            LinuxWindowInterop.TryMoveResize(_window, _originalX, _originalY, _originalWidth, _originalHeight);
        _boundsCaptured = false;
    }

    private void ApplyBorderless(bool borderless)
    {
        EnsureWindow();
        if (_window == 0)
            return;

        if (borderless)
        {
            _decorationsChanged |= LinuxWindowInterop.TrySetUndecorated(_window);
        }
        else if (_decorationsChanged)
        {
            LinuxWindowInterop.TrySetDecorated(_window);
            _decorationsChanged = false;
        }
    }

    private void ApplyTitle(string? title)
    {
        EnsureWindow();
        if (_window == 0)
            return;
        if (!_boundsCaptured)
            CaptureOriginalState();
        if (!_titleChanged)
        {
            _originalTitle = LinuxWindowInterop.ReadWindowTitle(_window);
            if (string.IsNullOrWhiteSpace(_originalTitle))
                _originalTitle = "Roblox";
        }
        LinuxWindowInterop.TrySetWindowTitle(_window, CleanTitle(title) ?? _originalTitle);
        _titleChanged = true;
    }

    private void ApplyTransparency(WindowTransparencyMessage? data)
    {
        if (data == null)
            return;
        EnsureWindow();
        if (_window == 0)
            return;

        if (data.UseAlpha == false && !string.IsNullOrWhiteSpace(data.Color) && !_warnedColorKey)
        {
            _warnedColorKey = true;
            App.Logger.WriteLine(LOG_IDENT, "X11 window control does not support color-key transparency; alpha transparency is supported.");
        }

        double opacity = Math.Clamp(data.Transparency ?? 1, 0, 1);
        LinuxWindowInterop.TrySetWindowOpacity(_window, opacity);
        _transparencyChanged = true;
    }

    private void RestoreAll()
    {
        RestoreBounds();
        if (_window != 0)
        {
            if (_decorationsChanged)
                LinuxWindowInterop.TrySetDecorated(_window);
            if (_transparencyChanged)
                LinuxWindowInterop.TrySetWindowOpacity(_window, 1);
            if (_titleChanged)
                LinuxWindowInterop.TrySetWindowTitle(_window, _originalTitle);
        }
        _decorationsChanged = false;
        _titleChanged = false;
        _transparencyChanged = false;
    }

    private static T? Read<T>(Message message) where T : class
    {
        try
        {
            return message.Data.ValueKind == JsonValueKind.Object ? message.Data.Deserialize<T>() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? CleanTitle(string? title)
    {
        if (title == null)
            return null;
        title = string.Concat(title.Select(static c => char.IsControl(c) ? ' ' : c)).Trim();
        if (title.Length > 256)
            title = title[..256];
        return title.Length == 0 || title == "Roblox" ? null : title;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            RestoreAll();
            _disposed = true;
            _activityWatcher.OnRPCMessage -= OnRpcMessage;
            _activityWatcher.OnGameJoin -= OnGameJoin;
            _activityWatcher.OnGameLeave -= OnGameLeave;
            _activityWatcher.ExpectsGameMessages = false;
        }
        GC.SuppressFinalize(this);
    }
}
