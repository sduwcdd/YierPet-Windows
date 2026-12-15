using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace YierPet.Windows;

public partial class CompanionCenter : Window
{
    private readonly App _app = App.CurrentApp;
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private bool _sync = true;
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupName = "YierPet-Windows";
    private static string StartupCommand => $"\"{Environment.ProcessPath}\"";

    public CompanionCenter()
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Character.ItemsSource = new[] { "一二", "布布" };
        Layout.ItemsSource = new[] { "87", "98", "104", "108" };
        Minutes.ItemsSource = Enumerable.Range(1, 180);
        _save.Tick += (_, _) => Flush();
        Closing += (_, _) => Flush();
        using var startup = Registry.CurrentUser.OpenSubKey(StartupKey);
        Startup.IsChecked = startup?.GetValue(StartupName) as string == StartupCommand;
        Refresh();
    }

    private void Flush()
    {
        if (!_save.IsEnabled) return;
        _save.Stop();
        _app.SaveOptions();
    }

    internal void Refresh()
    {
        _sync = true;
        var s = _app.Options;
        var o = s.Desk;
        Desktop.IsChecked = Recall.IsEnabled = s.DesktopEnabled;
        Desk.IsChecked = s.DeskEnabled;
        Character.SelectedItem = o.Character;
        Layout.SelectedItem = o.KeyboardLayout;
        Scale.Value = o.Scale;
        Alpha.Value = o.Opacity;
        Pinned.IsChecked = o.AlwaysOnTop;
        Projection.IsChecked = o.KeyProjection;
        Reverse.IsChecked = o.DevicesFacePet;
        Pass.IsChecked = o.ClickThrough;
        Pause.IsChecked = !o.InputEnabled;
        Reminder.IsChecked = Minutes.IsEnabled = Fixed.IsEnabled = o.RestEnabled;
        Fixed.IsChecked = o.FixedInterval;
        Minutes.SelectedItem = o.RestMinutes;
        ErrorMessage.Text = _app.Problem;
        ErrorMessage.Visibility = _app.Problem == null ? Visibility.Collapsed : Visibility.Visible;
        Summary.Text = (s.DesktopEnabled, s.DeskEnabled) switch
        {
            (true, true) => "双人桌宠和键鼠陪伴已同时开启。",
            (true, false) => "双人桌宠已开启。也可以让一只熊陪你敲键盘。",
            (false, true) => "只开启了键鼠陪伴。双人桌宠的设置已保留。",
            _ => "两项陪伴都已关闭。随时可以从托盘重新开启。"
        };
        DeskStatus.Text = !s.DeskEnabled ? "开启后跟随你打字、移动鼠标，空闲时自己找乐子。"
            : _app.Desk?.Ready != true ? "正在准备键盘和转椅…"
            : !o.InputEnabled ? "已暂停键鼠响应，恢复后继续同步。"
            : o.ClickThrough ? "已开启鼠标穿透。可从托盘或这里恢复点击。"
            : $"{o.Character}正在值班。右键点播互动，拖动身体或键盘换位置。";
        _sync = false;
    }

    private void ModesClick(object sender, RoutedEventArgs e) =>
        _app.SetModes(Desktop.IsChecked == true, Desk.IsChecked == true);

    private void ChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_sync) return;
        var o = _app.Options.Desk;
        if (Character.SelectedItem is not string character || Layout.SelectedItem is not string layout) { Refresh(); return; }
        o.Character = character;
        o.KeyboardLayout = layout;
        o.RestMinutes = (int)Minutes.SelectedItem;
        _app.UpdateDesk();
    }

    private void OptionClick(object sender, RoutedEventArgs e)
    {
        var o = _app.Options.Desk;
        o.AlwaysOnTop = Pinned.IsChecked == true;
        o.KeyProjection = Projection.IsChecked == true;
        o.DevicesFacePet = Reverse.IsChecked == true;
        o.ClickThrough = Pass.IsChecked == true;
        o.InputEnabled = Pause.IsChecked != true;
        o.RestEnabled = Reminder.IsChecked == true;
        o.FixedInterval = Fixed.IsChecked == true;
        _app.UpdateDesk();
    }

    private void SliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_sync) return;
        var o = _app.Options.Desk;
        o.Scale = (int)Scale.Value;
        o.Opacity = (int)Alpha.Value;
        _app.Desk?.Apply();
        _save.Stop();
        _save.Start();
    }

    private void ResetClick(object sender, RoutedEventArgs e)
    {
        _app.Options.Desk.Left = _app.Options.Desk.Top = null;
        _app.UpdateDesk();
    }

    private void StartupClick(object sender, RoutedEventArgs e)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(StartupKey);
            if (Startup.IsChecked == true) key.SetValue(StartupName, StartupCommand);
            else key.DeleteValue(StartupName, false);
        }
        catch (Exception ex)
        {
            Startup.IsChecked = Startup.IsChecked != true;
            MessageBox.Show(this, ex.Message, "无法修改登录启动设置");
        }
    }

    private void LibraryClick(object sender, RoutedEventArgs e) => _app.Duo.OpenLibrary();
    private void VoiceClick(object sender, RoutedEventArgs e) => _app.Duo.OpenVoice();
    private void RecallClick(object sender, RoutedEventArgs e) => _app.Duo.Recall();
    private void HideClick(object sender, RoutedEventArgs e) => Close();
}
