using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using YierPet.Windows.Core;
using Forms = System.Windows.Forms;

namespace YierPet.Windows;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private bool _ownsInstanceMutex;
    private DuoCoordinator? _duo;
    private DeskWindow? _desk;
    private CompanionCenter? _center;
    private Forms.NotifyIcon? _tray;
    private bool _quitting;
    internal static App CurrentApp => (App)Current;
    internal AppSettings Options { get; private set; } = new();
    internal DuoCoordinator Duo => _duo ??= new DuoCoordinator(Options);
    internal DeskWindow? Desk => _desk;
    internal string? Problem { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Length == 2 && e.Args[0] == "--verify-modes")
        {
            base.OnStartup(e);
            _ = VerifyModesAsync(e.Args[1]);
            return;
        }
        if (e.Args.Length == 2 && e.Args[0] == "--verify-release")
        {
            base.OnStartup(e);
            Shutdown(ReleaseVerifier.Run(e.Args[1]));
            return;
        }
        _instanceMutex = new Mutex(true, @"Local\YierPet.Windows", out _ownsInstanceMutex);
        if (!_ownsInstanceMutex)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        base.OnStartup(e);
        Options = SettingsStore.Load();
        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = "一二和布布 · 点击打开陪伴中心",
            Visible = true
        };
        _tray.MouseClick += (_, click) =>
        {
            if (click.Button == Forms.MouseButtons.Left) OpenCenter();
            if (click.Button == Forms.MouseButtons.Right) OpenTrayMenu();
        };
        ApplyModes();
        if (e.Args.Contains("--library")) Duo.OpenLibrary();
        if (e.Args.Contains("--voice")) Duo.OpenVoice();
        if (e.Args.Contains("--center") || (!Options.DesktopEnabled && !Options.DeskEnabled)) OpenCenter();
    }

    private async Task VerifyModesAsync(string directory)
    {
        var path = Path.GetFullPath(directory);
        if (Directory.Exists(path)) { Shutdown(2); return; }
        Directory.CreateDirectory(path);
        SettingsStore.DirectoryPath = path;
        _duo = new DuoCoordinator(Options, userRoot: Path.Combine(path, "UserLibrary"));
        Shutdown(await ModeVerifier.Run(this, path));
    }

    internal void OpenCenter()
    {
        if (_center is null)
        {
            _center = new CompanionCenter();
            _center.Closed += (_, _) => _center = null;
            _center.Show();
        }
        if (_center.WindowState == WindowState.Minimized) _center.WindowState = WindowState.Normal;
        _center.Activate();
        RefreshCenter();
    }

    internal void RefreshCenter() => _center?.Refresh();

    internal void SetModes(bool desktop, bool desk)
    {
        Problem = null;
        Options.DesktopEnabled = desktop;
        Options.DeskEnabled = desk;
        ApplyModes();
        SaveOptions();
    }

    private void ApplyModes()
    {
        if (Options.DesktopEnabled) Duo.Start();
        else _duo?.Suspend();
        if (Options.DeskEnabled && _desk == null)
        {
            try
            {
                _desk = new DeskWindow(Options.Desk);
                _desk.Closed += (_, _) =>
                {
                    _desk = null;
                    if (_quitting || !Options.DeskEnabled) return;
                    Options.DeskEnabled = false;
                    SaveOptions();
                    RefreshCenter();
                };
                _desk.Show();
            }
            catch (Exception ex) { DeskFailed(ex.Message); }
        }
        else if (!Options.DeskEnabled && _desk != null)
        {
            _desk.Close();
        }
        RefreshCenter();
    }

    internal void DeskFailed(string message)
    {
        SetModes(Options.DesktopEnabled, false);
        Problem = "键鼠陪伴未能启动，请确认已安装 Microsoft Edge WebView2 运行时。\n" + message;
        OpenCenter();
    }

    internal void SaveOptions()
    {
        try { SettingsStore.Save(Options); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = "本次设置未能保存到磁盘。" + ex.Message;
            OpenCenter();
        }
    }

    internal void UpdateDesk()
    {
        _desk?.Apply();
        SaveOptions();
        RefreshCenter();
    }

    internal static void AddItem(ItemsControl menu, string title, Action action, bool? check = null)
    {
        var item = new MenuItem { Header = title, IsCheckable = check.HasValue, IsChecked = check == true };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    internal void AddModeMenu(ContextMenu menu)
    {
        AddItem(menu, "陪伴中心", OpenCenter);
        ((MenuItem)menu.Items[0]).FontWeight = FontWeights.SemiBold;
        AddItem(menu, "双人桌宠", () => SetModes(!Options.DesktopEnabled, Options.DeskEnabled), Options.DesktopEnabled);
        AddItem(menu, "键鼠陪伴", () => SetModes(Options.DesktopEnabled, !Options.DeskEnabled), Options.DeskEnabled);
        ((MenuItem)menu.Items[2]).ToolTip = "开启后同步全局键鼠动作，仅用于本机动画。可在陪伴中心暂停响应。";
    }

    internal void AddDeskMenu(ContextMenu menu)
    {
        var o = Options.Desk;
        AddItem(menu, "暂停键鼠响应", () => { o.InputEnabled = !o.InputEnabled; UpdateDesk(); }, !o.InputEnabled);
        AddItem(menu, "鼠标穿透", () => { o.ClickThrough = !o.ClickThrough; UpdateDesk(); }, o.ClickThrough);
        AddItem(menu, "重置键鼠位置", () => { o.Left = o.Top = null; UpdateDesk(); });
    }

    private void OpenTrayMenu()
    {
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint };
        AddModeMenu(menu);
        if (Options.DeskEnabled)
        {
            menu.Items.Add(new Separator());
            AddDeskMenu(menu);
        }
        menu.Items.Add(new Separator());
        AddItem(menu, "表情与互动", () => Duo.OpenLibrary());
        AddItem(menu, "语音工坊", () => Duo.OpenVoice());
        AddItem(menu, "退出一二和布布", Quit);
        menu.IsOpen = true;
        menu.Focus();
    }

    internal async void Quit()
    {
        if (_quitting) return;
        _quitting = true;
        if (_desk?.Ready == true)
        {
            _desk.Send("pet-exit", null);
            await Task.Delay(2750);
        }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _duo?.Dispose();
        if (_ownsInstanceMutex) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
