using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DeskPetHub.Models;
using DeskPetHub.Rendering;
using DeskPetHub.Services;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace DeskPetHub;

public partial class MainWindow : Window
{
    private readonly PetSettings _settings;
    private readonly SpriteBank _sprites;
    private readonly PetStageControl _stage;
    private readonly GlobalInputHook _inputHook;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _gearHideTimer;
    private double _lastFrameSeconds;

    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _trayIcon;

    private bool _gearVisible;
    private bool _mouseDownOnStage;
    private bool _isDragging;
    private Point _mouseDownLocalPos;
    private Point _mouseDownScreenPos;

    public MainWindow()
    {
        InitializeComponent();

        _gearHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3000) };
        _gearHideTimer.Tick += GearHideTimer_Tick;

        _settings = SettingsStore.Load();
        _sprites = new SpriteBank();
        _stage = new PetStageControl(_sprites);
        _stage.ShowDeskProps = _settings.ShowDeskProps;
        _stage.ShowTrioEasterEgg = _settings.ShowTrioEasterEgg;
        _stage.SetSelection(_settings.Theme, _settings.Slot);

        StageHost.Children.Add(_stage);

        _inputHook = new GlobalInputHook();
        _inputHook.KeyActivity += e => Dispatcher.BeginInvoke(() => _stage.OnKeyEvent(e));
        _inputHook.MouseActivity += e => Dispatcher.BeginInvoke(() => _stage.OnMouseEvent(e));
        _inputHook.ToggleClickThroughHotkey += () => Dispatcher.BeginInvoke(ToggleClickThrough);
        _inputHook.CycleSlotHotkey += () => Dispatcher.BeginInvoke(CycleSlot);
        _inputHook.OpenOptionsHotkey += () => Dispatcher.BeginInvoke(OpenSettingsWindow);

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyWindowVisualSettings(preserveAnchor: false);
        PositionWindowInitially();
        WindowInterop.ApplyDesktopOverlayStyle(this, _settings.ClickThrough, _settings.AlwaysOnTop);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SetupTrayIcon();
        _inputHook.Start();
        SyncWindowBoundsToStage();

        _lastFrameSeconds = _clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnRenderTick;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _gearHideTimer.Stop();
        CompositionTarget.Rendering -= OnRenderTick;
        _inputHook.Dispose();

        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        SettingsStore.Save(_settings);

        if (_settingsWindow != null)
        {
            _settingsWindow.Close();
            _settingsWindow = null;
        }

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private void OnRenderTick(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double dt = now - _lastFrameSeconds;
        _lastFrameSeconds = now;
        SyncWindowBoundsToStage();
        _stage.Tick(dt);
    }

    private void SyncWindowBoundsToStage()
    {
        try
        {
            var src = PresentationSource.FromVisual(this);
            double dpiX = src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            var screenOrigin = PointToScreen(new Point(0, 0));
            _stage.UpdateWindowScreenBounds(screenOrigin.X, screenOrigin.Y, _settings.Scale * dpiX);
        }
        catch
        {
            _stage.UpdateWindowScreenBounds(Left, Top, _settings.Scale);
        }
    }

    private void PositionWindowInitially()
    {
        var wa = SystemParameters.WorkArea;
        if (_settings.WindowLeft.HasValue && _settings.WindowTop.HasValue)
        {
            double l = _settings.WindowLeft.Value;
            double t = _settings.WindowTop.Value;
            if (l > wa.Left - Width + 40 && l < wa.Right - 40 && t > wa.Top - 20 && t < wa.Bottom - 40)
            {
                Left = l;
                Top = t;
                return;
            }
        }

        ResetToBottomRight();
    }

    private void ResetToBottomRight()
    {
        var wa = SystemParameters.WorkArea;
        Left = Math.Max(wa.Left + 16, wa.Right - Width - 26);
        Top = Math.Max(wa.Top + 16, wa.Bottom - Height - 14);
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        SettingsStore.Save(_settings);
    }

    private void ApplyWindowVisualSettings(bool preserveAnchor)
    {
        double oldRight = Left + Width;
        double oldBottom = Top + Height;

        double scale = Math.Clamp(_settings.Scale, 0.55, 1.85);
        StageScale.ScaleX = scale;
        StageScale.ScaleY = scale;

        Width = Math.Ceiling(_stage.LogicalWidth * scale);
        Height = Math.Ceiling(_stage.LogicalHeight * scale);
        Opacity = Math.Clamp(_settings.Opacity, 0.45, 1.0);
        Topmost = _settings.AlwaysOnTop;

        if (preserveAnchor && !double.IsNaN(oldRight) && !double.IsNaN(oldBottom))
        {
            var wa = SystemParameters.WorkArea;
            Left = Math.Clamp(oldRight - Width, wa.Left - Width * 0.25, wa.Right - Width * 0.35);
            Top = Math.Clamp(oldBottom - Height, wa.Top, wa.Bottom - Height * 0.45);
        }

        SyncWindowBoundsToStage();
    }

    private void ApplySelection(PetTheme theme, PetSlot slot)
    {
        _settings.Theme = theme;
        _settings.Slot = slot;
        _stage.SetSelection(theme, slot);
        ApplyWindowVisualSettings(preserveAnchor: true);
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        SettingsStore.Save(_settings);
        _settingsWindow?.SyncFromSettings(_settings);
    }

    private void CycleSlot()
    {
        var next = (PetSlot)(((int)_settings.Slot + 1) % 4);
        ApplySelection(_settings.Theme, next);
    }

    private void SetScale(double scale)
    {
        _settings.Scale = Math.Clamp(scale, 0.55, 1.85);
        ApplyWindowVisualSettings(preserveAnchor: true);
        SettingsStore.Save(_settings);
        _settingsWindow?.SyncFromSettings(_settings);
    }

    private void SetOpacityValue(double opacity)
    {
        _settings.Opacity = Math.Clamp(opacity, 0.45, 1.0);
        Opacity = _settings.Opacity;
        SettingsStore.Save(_settings);
    }

    private void ToggleClickThrough()
    {
        SetClickThrough(!_settings.ClickThrough);
    }

    private void SetClickThrough(bool enabled)
    {
        _settings.ClickThrough = enabled;
        WindowInterop.ApplyDesktopOverlayStyle(this, _settings.ClickThrough, _settings.AlwaysOnTop);
        if (_settings.ClickThrough)
            SetGearVisible(false, immediate: true);
        SettingsStore.Save(_settings);
        _settingsWindow?.SyncFromSettings(_settings);

        if (_settings.ClickThrough && !_settings.ShownClickThroughTip && _trayIcon != null)
        {
            _settings.ShownClickThroughTip = true;
            SettingsStore.Save(_settings);
            _trayIcon.ShowBalloonTip(
                4500,
                "已开启鼠标穿透",
                "桌宠现在不会遮挡点击。按 Ctrl+Alt+P 或点右下角托盘图标打开选项可随时关闭穿透。",
                Forms.ToolTipIcon.Info);
        }
    }

    private void OpenSettingsWindow()
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_sprites, _settings);
            _settingsWindow.SelectionChanged += ApplySelection;
            _settingsWindow.ScaleChanged += SetScale;
            _settingsWindow.OpacityChanged += SetOpacityValue;
            _settingsWindow.DeskPropsChanged += v =>
            {
                _settings.ShowDeskProps = v;
                _stage.ShowDeskProps = v;
                SettingsStore.Save(_settings);
            };
            _settingsWindow.EasterEggSettingChanged += v =>
            {
                _settings.ShowTrioEasterEgg = v;
                _stage.ShowTrioEasterEgg = v;
                SettingsStore.Save(_settings);
            };
            _settingsWindow.TopmostChanged += v =>
            {
                _settings.AlwaysOnTop = v;
                Topmost = v;
                WindowInterop.ApplyDesktopOverlayStyle(this, _settings.ClickThrough, _settings.AlwaysOnTop);
                SettingsStore.Save(_settings);
            };
            _settingsWindow.ClickThroughChanged += SetClickThrough;
            _settingsWindow.TriggerEasterEggRequested += () => _stage.TriggerEasterEgg();
            _settingsWindow.ResetPositionRequested += ResetToBottomRight;
            _settingsWindow.ExitAppRequested += () => Application.Current.Shutdown();
            _settingsWindow.Closing += (s, args) =>
            {
                if (Application.Current.MainWindow?.IsLoaded == true)
                {
                    args.Cancel = true;
                    _settingsWindow.Hide();
                }
            };
        }

        _settingsWindow.SyncFromSettings(_settings);
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void SetGearVisible(bool visible, bool immediate = false)
    {
        if (_settings.ClickThrough) visible = false;

        if (visible)
        {
            _gearHideTimer.Stop();
            _gearVisible = true;
            BtnSettingsGear.IsHitTestVisible = true;
            var anim = new DoubleAnimation(0.95, TimeSpan.FromMilliseconds(immediate ? 1 : 120))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            BtnSettingsGear.BeginAnimation(OpacityProperty, anim);
            return;
        }

        _gearHideTimer.Stop();
        _gearVisible = false;
        if (immediate)
        {
            BtnSettingsGear.BeginAnimation(OpacityProperty, null);
            BtnSettingsGear.Opacity = 0.0;
            BtnSettingsGear.IsHitTestVisible = false;
            return;
        }

        // Keep button clickable while gently fading out; only disable hit-testing once fully hidden
        var fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(360))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (!_gearVisible)
                BtnSettingsGear.IsHitTestVisible = false;
        };
        BtnSettingsGear.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void ScheduleGearHide()
    {
        if (_settings.ClickThrough)
        {
            SetGearVisible(false, immediate: true);
            return;
        }
        _gearHideTimer.Stop();
        _gearHideTimer.Interval = TimeSpan.FromMilliseconds(3000);
        _gearHideTimer.Start();
    }

    private void GearHideTimer_Tick(object? sender, EventArgs e)
    {
        _gearHideTimer.Stop();
        if (_settings.ClickThrough)
        {
            SetGearVisible(false, immediate: true);
            return;
        }

        // If cursor is still hovering the button, the pet, or anywhere inside the pet window box, keep it visible!
        if (BtnSettingsGear.IsMouseOver || RootGrid.IsMouseOver || IsCursorInsideWindowBounds())
        {
            _gearHideTimer.Interval = TimeSpan.FromMilliseconds(1200);
            _gearHideTimer.Start();
            return;
        }

        SetGearVisible(false);
    }

    private bool IsCursorInsideWindowBounds()
    {
        try
        {
            var pt = Forms.Control.MousePosition;
            var tl = PointToScreen(new Point(0, 0));
            var br = PointToScreen(new Point(ActualWidth, ActualHeight));
            const double pad = 12.0;
            return pt.X >= tl.X - pad && pt.X <= br.X + pad && pt.Y >= tl.Y - pad && pt.Y <= br.Y + pad;
        }
        catch
        {
            return false;
        }
    }

    private void RootGrid_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) => SetGearVisible(true);
    private void RootGrid_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) ScheduleGearHide();
    }

    private void BtnSettingsGear_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) => SetGearVisible(true);
    private void BtnSettingsGear_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) ScheduleGearHide();
    }

    private void BtnSettingsGear_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        OpenSettingsWindow();
    }

    private void RootGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.ClickThrough) return;
        if (IsInsideElement(e.OriginalSource as DependencyObject, BtnSettingsGear)) return;

        _mouseDownOnStage = true;
        _isDragging = false;
        _mouseDownLocalPos = e.GetPosition(_stage);
        _mouseDownScreenPos = PointToScreen(e.GetPosition(this));
        RootGrid.CaptureMouse();
    }

    private void RootGrid_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_gearVisible && !_settings.ClickThrough)
            SetGearVisible(true);

        if (!_mouseDownOnStage || e.LeftButton != MouseButtonState.Pressed) return;

        var curScreen = PointToScreen(e.GetPosition(this));
        double dx = curScreen.X - _mouseDownScreenPos.X;
        double dy = curScreen.Y - _mouseDownScreenPos.Y;

        if (!_isDragging && (dx * dx + dy * dy) > 20.0)
        {
            _isDragging = true;
            RootGrid.ReleaseMouseCapture();
            try
            {
                DragMove();
                _settings.WindowLeft = Left;
                _settings.WindowTop = Top;
                SettingsStore.Save(_settings);
            }
            catch
            {
            }
            finally
            {
                _mouseDownOnStage = false;
                _isDragging = false;
            }
        }
    }

    private void RootGrid_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_mouseDownOnStage) return;

        bool wasDrag = _isDragging;
        _mouseDownOnStage = false;
        _isDragging = false;
        if (RootGrid.IsMouseCaptured)
            RootGrid.ReleaseMouseCapture();

        if (!wasDrag)
            _stage.PokeAt(_mouseDownLocalPos);
    }

    private void RootGrid_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_settings.ClickThrough) return;
        OpenSettingsWindow();
    }

    private void RootGrid_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_settings.ClickThrough) return;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            SetScale(_settings.Scale + (e.Delta > 0 ? 0.1 : -0.1));
            e.Handled = true;
        }
    }

    private static bool IsInsideElement(DependencyObject? source, DependencyObject target)
    {
        while (source != null)
        {
            if (source == target) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private void SetupTrayIcon()
    {
        Drawing.Icon? icon = null;
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute);
            var streamInfo = Application.GetResourceStream(uri);
            if (streamInfo != null)
                icon = new Drawing.Icon(streamInfo.Stream);
        }
        catch
        {
        }

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = icon ?? Drawing.SystemIcons.Application,
            Text = "百变桌宠 (点击打开选项 · Ctrl+Alt+P 穿透)",
            Visible = true
        };

        var trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Opening += (_, _) =>
        {
            trayMenu.Items.Clear();

            var openOpt = new Forms.ToolStripMenuItem("打开选项界面 (Ctrl+Alt+O)");
            openOpt.Click += (_, _) => Dispatcher.BeginInvoke(OpenSettingsWindow);
            trayMenu.Items.Add(openOpt);

            var ctItem = new Forms.ToolStripMenuItem("鼠标穿透 (Ctrl+Alt+P)") { Checked = _settings.ClickThrough };
            ctItem.Click += (_, _) => Dispatcher.BeginInvoke(ToggleClickThrough);
            trayMenu.Items.Add(ctItem);

            trayMenu.Items.Add(new Forms.ToolStripSeparator());

            var exitItem = new Forms.ToolStripMenuItem("退出百变桌宠");
            exitItem.Click += (_, _) => Dispatcher.BeginInvoke(() => Application.Current.Shutdown());
            trayMenu.Items.Add(exitItem);
        };

        _trayIcon.ContextMenuStrip = trayMenu;
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                Dispatcher.BeginInvoke(OpenSettingsWindow);
        };
    }
}
