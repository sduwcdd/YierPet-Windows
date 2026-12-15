using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using YierPet.Windows.Core;

namespace YierPet.Windows;

internal sealed class DeskWindow : Window
{
    private readonly WebView2CompositionControl _view = new() { DefaultBackgroundColor = System.Drawing.Color.Transparent };
    private readonly DispatcherTimer _hover = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DeskOptions _options;
    private DeskInput? _input;
    private bool _ready, _closed, _inside;
    private readonly CancellationTokenSource _lifetime = new();
    internal bool Ready => _ready && !_closed;
    internal bool ReceivingInput => _input?.Enabled == true;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetStyle(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetStyle(nint hwnd, int index, nint value);

    public DeskWindow(DeskOptions options)
    {
        _options = options;
        Title = "键鼠陪伴 · 一二和布布";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = ShowInTaskbar = false;
        Content = _view;
        _hover.Tick += (_, _) => UpdateHover();
        Apply();
        Loaded += InitializeScene;
    }

    internal static string ReadScene()
    {
        using var reader = new StreamReader(typeof(DeskWindow).Assembly.GetManifestResourceStream("DeskScene.html")!);
        return reader.ReadToEnd();
    }

    private async void InitializeScene(object sender, RoutedEventArgs args)
    {
        Loaded -= InitializeScene;
        try
        {
            var source = (HwndSource)PresentationSource.FromVisual(this);
            _input = new DeskInput(source, data => Send("pet-input", data));
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "YierPet-Windows", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, profile);
            if (_closed) return;
            await _view.EnsureCoreWebView2Async(environment);
            if (_closed) return;
            var core = _view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.NewWindowRequested += (_, e) => e.Handled = true;
            // NavigateToString starts with a data URI, then reports about:blank to the message bridge.
            bool initial = true;
            core.NavigationStarting += (_, e) =>
            {
                e.Cancel = !initial || (!e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase) && e.Uri != "about:blank");
                initial = false;
            };
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess && !_ready) Fail("无法加载内置画面。");
            };
            core.WebMessageReceived += Receive;
            core.ProcessFailed += (_, e) =>
            {
                if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                    or CoreWebView2ProcessFailedKind.RenderProcessExited) Fail("画面进程已退出。");
            };
            core.NavigateToString(ReadScene());
            await Task.Delay(15000, _lifetime.Token);
            if (!Ready) Fail("画面启动超时，请检查 Microsoft Edge WebView2 运行时。");
        }
        catch (Exception ex) { if (!_closed) Fail(ex.Message); }
    }

    private void Fail(string error) => Dispatcher.InvokeAsync(() =>
    {
        if (!_closed) App.CurrentApp.DeskFailed(error);
    });

    private object Preferences() => new
    {
        character = _options.Character, keyboardLayout = _options.KeyboardLayout,
        opacity = _options.Opacity, keyProjection = _options.KeyProjection, devicesFacePet = _options.DevicesFacePet,
        restReminder = new { enabled = _options.RestEnabled, minutes = _options.RestMinutes,
            condition = _options.FixedInterval ? "interval" : "noFishing" }
    };

    internal void Send(string name, object? data)
    {
        if (_closed || (!_ready && name != "settings")) return;
        _view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { @event = name, payload = data }));
    }

    private void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_closed || e.Source != "about:blank") return;
        switch (e.TryGetWebMessageAsString())
        {
            case "get_pet_settings":
                Send("settings", new { preferences = Preferences(), inputEnabled = _options.InputEnabled });
                break;
            case "ready":
                _ready = true;
                Apply();
                App.CurrentApp.RefreshCenter();
                break;
            case "failed": Fail("键鼠画面初始化失败。"); break;
            case "start_pet_dragging":
                Dispatcher.InvokeAsync(() =>
                {
                    if (_closed || Mouse.LeftButton != MouseButtonState.Pressed) return;
                    DragMove();
                    if (_closed) return;
                    _options.Left = Left;
                    _options.Top = Top;
                    App.CurrentApp.SaveOptions();
                });
                break;
            case "open_pet_menu":
                Dispatcher.InvokeAsync(() => { if (!_closed) OpenMenu(); });
                break;
        }
    }

    internal void Apply()
    {
        Topmost = _options.AlwaysOnTop;
        Width = 336 * _options.Scale / 100.0;
        Height = 280 * _options.Scale / 100.0;
        var area = SystemParameters.WorkArea;
        Left = _options.Left ?? Math.Max(area.Left, area.Right - Width - 24);
        Top = _options.Top ?? Math.Max(area.Top, area.Bottom - Height - 208);
        var center = new Point(Left + Width / 2, Top + Height / 2);
        if (center.X < SystemParameters.VirtualScreenLeft || center.Y < SystemParameters.VirtualScreenTop ||
            center.X > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth ||
            center.Y > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
        {
            Left = Math.Max(area.Left, area.Right - Width - 24);
            Top = Math.Max(area.Top, area.Bottom - Height - 208);
        }
        if (!Ready) return;
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetStyle(handle, -20);
        SetStyle(handle, -20, _options.ClickThrough ? style | 0x20 : style & ~0x20);
        _hover.IsEnabled = _options.ClickThrough;
        UpdateHover();
        try { _input!.SetEnabled(_options.InputEnabled); }
        catch (System.ComponentModel.Win32Exception ex) { Fail(ex.Message); return; }
        Send("pet-preferences", Preferences());
        Send("pet-input-enabled", _options.InputEnabled);
    }

    private void UpdateHover()
    {
        var cursor = System.Windows.Forms.Cursor.Position;
        Point p = PointFromScreen(new Point(cursor.X, cursor.Y));
        bool inside = _options.ClickThrough && p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;
        if (inside || _inside) Send("pet-pass-through-cursor", inside ? new { x = p.X / Width, y = p.Y / Height } : null);
        _inside = inside;
    }

    private void OpenMenu()
    {
        var app = App.CurrentApp;
        var menu = new ContextMenu { PlacementTarget = this, Placement = PlacementMode.MousePoint };
        app.AddModeMenu(menu);
        menu.Items.Add(new Separator());
        string partner = _options.Character == "一二" ? "布布" : "一二";
        App.AddItem(menu, "换" + partner + "上班", () => { _options.Character = partner; app.UpdateDesk(); });
        var actions = new MenuItem { Header = "互动" };
        foreach (var (label, id) in new[] { ("吃泡面", "noodle"), ("吃鸡腿", "drumstick"), ("喝热茶", "tea"),
            ("喝珍珠奶茶", "boba"), ("揉脸", "cheekRub"), ("伸懒腰", "stretch"), ("吹口哨", "whistle"),
            _options.Character == "一二" ? ("补妆", "makeup") : ("抠鼻子", "nosePick") })
            App.AddItem(actions, label, () => Send("pet-interact", id));
        menu.Items.Add(actions);
        app.AddDeskMenu(menu);
        menu.Items.Add(new Separator());
        App.AddItem(menu, "退出一二和布布", app.Quit);
        menu.IsOpen = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
        _hover.Stop();
        try { _input?.SetEnabled(false); }
        catch (System.ComponentModel.Win32Exception) { /* The receiving HWND is already being destroyed. */ }
        _view.Dispose();
        base.OnClosed(e);
    }
}
