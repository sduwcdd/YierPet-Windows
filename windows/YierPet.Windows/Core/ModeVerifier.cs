using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Wpf;
using Screen = System.Windows.Forms.Screen;

namespace YierPet.Windows.Core;

internal static class ModeVerifier
{
    // Exercise the real windows and renderer, with isolated settings and synthetic input only.
    internal static async Task<int> Run(App app, string path)
    {
        string report = Path.Combine(path, "result.txt");
        void Check(bool pass, string test)
        {
            if (!pass) throw new InvalidOperationException(test + " " + app.Problem);
            File.AppendAllText(report, "OK " + test + Environment.NewLine);
        }
        void Capture(Window window, string name)
        {
            var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);
            if (window is DeskWindow)
            {
                byte[] pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0);
                Check(pixel[3] == 0, "transparent window corner");
            }
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(path, name + ".png"));
            png.Save(file);
        }
        try
        {
            File.WriteAllText(Path.Combine(path, "settings.json"), """{"BubuVisible":false}""");
            var old = SettingsStore.Load();
            Check(old.DesktopEnabled && !old.DeskEnabled && !old.BubuVisible, "previous settings");
            var s = app.Options;
            s.RandomBehaviourEnabled = s.AutomaticInteractionsEnabled = false;
            app.SetModes(true, false);
            Check(app.Duo.Yier.IsVisible && app.Duo.Bubu.IsVisible && app.Desk == null, "desktop only");
            var secondary = Screen.AllScreens.FirstOrDefault(screen => !screen.Primary);
            if (secondary != null) await VerifySecondary(app, secondary, Check);
            else File.AppendAllText(report, "SKIP no secondary display" + Environment.NewLine);
            app.OpenCenter();
            await Task.Delay(300);
            var center = app.Windows.OfType<CompanionCenter>().Single();
            Capture(center, "center");
            center.Pause.IsChecked = true;
            center.Pause.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(!s.Desk.InputEnabled, "pause from control center");
            app.Duo.OpenLibrary();
            var library = app.Windows.OfType<StickerLibraryWindow>().Single();
            await Task.Delay(300);
            Capture(library, "library");
            library.SearchBox.Text = "WX-0154";
            await Task.Delay(350);
            Check(library.Tiles.Children.Count == 1 && library.SelectionMeta.Text.StartsWith("wx-0154"), "exact sticker search");
            library.SearchBox.Text = "missing-id-for-test";
            await Task.Delay(350);
            Check(library.Tiles.Children.Count == 0, "empty sticker search");
            library.Close();
            app.SetModes(true, true);
            for (int i = 0; i < 200 && app.Desk is { Ready: false }; i++) await Task.Delay(100);
            Check(app.Desk?.Ready == true && app.Duo.Yier.IsVisible, "both modes");
            var desk = app.Desk!;
            var web = ((WebView2CompositionControl)desk.Content).CoreWebView2;
            await Task.Delay(2800);
            Capture(desk, "desk");
            string pixels = await web.ExecuteScriptAsync("""
              (()=>{const c=document.querySelector('canvas'),ctx=c.getContext('2d');
              const d=ctx.getImageData(0,0,c.width,c.height).data;
              return d[3]===0 && d.some((a,i)=>i%4===3 && a>200)})()
              """);
            Check(pixels == "true", "transparent scene and visible canvas pixels");
            app.SetModes(false, true);
            Check(!app.Duo.Yier.IsVisible && !app.Duo.Bubu.IsVisible && app.Desk == desk, "keyboard only");
            s.Desk.InputEnabled = true;
            desk.Apply();
            bool registered = desk.ReceivingInput;
            s.Desk.InputEnabled = false;
            desk.Apply();
            Check(registered && !desk.ReceivingInput, "input registration and pause");
            desk.Send("pet-input-enabled", true);
            desk.Send("pet-input", new { kind = "backgroundKey", code = "KeyA", down = true });
            await Task.Delay(100);
            string status = await web.ExecuteScriptAsync("document.querySelector('#press-status').textContent.includes('A')");
            Check(status == "true", "synthetic key down");
            desk.Send("pet-input", new { kind = "backgroundKey", code = "KeyA", down = false });
            desk.Send("pet-input", new { kind = "mouseButton", button = "right", down = true });
            await Task.Delay(100);
            Check(await web.ExecuteScriptAsync("document.querySelector('#press-status').textContent.includes('右键')") == "true", "mouse response");
            desk.Send("pet-input-enabled", false);
            s.Desk.Character = "布布";
            s.Desk.KeyboardLayout = "108";
            s.Desk.ClickThrough = true;
            s.Desk.Scale = 75;
            app.UpdateDesk();
            await Task.Delay(5200);
            Check(await web.ExecuteScriptAsync("document.querySelector('canvas').ariaLabel.includes('布布')") == "true"
                && desk.Width == 252, "character change and resize");
            desk.Send("pet-interact", "noodle");
            await Task.Delay(350);
            Check(await web.ExecuteScriptAsync("document.querySelector('canvas').ariaLabel.includes('面')") == "true", "manual interaction");
            app.SetModes(false, false);
            var saved = SettingsStore.Load();
            Check(app.Desk == null && !app.Duo.Yier.IsVisible && !app.Duo.Pair.IsVisible && !saved.DeskEnabled &&
                !saved.DesktopEnabled && saved.Desk.KeyboardLayout == "108" && saved.Desk.ClickThrough, "both off and persisted");
            app.SetModes(true, false);
            Check(app.Duo.Yier.IsVisible && app.Duo.Bubu.IsVisible, "restore");
            var duo = app.Duo;
            var additions = duo.Library.AvailableInteractions
                .Where(r => r.AssetIds.Any(id => id.StartsWith("tn-", StringComparison.Ordinal))).ToArray();
            Check(additions.Length >= 10, "Tenor interactions available");
            foreach (var rule in additions)
            {
                Check(duo.RequestManualInteraction(rule), "start " + rule.Id);
                for (int i = 0; i < 300 && duo.Phase == InteractionPhase.Approaching; i++) duo.Advance(.05);
                Check(rule.IsLinked ? duo.Phase == InteractionPhase.Linked : duo.Pair.IsVisible, "play " + rule.Id);
                for (int i = 0; i < 300 && duo.IsInteracting; i++) duo.Advance(.05);
                Check(!duo.IsInteracting && duo.Yier.IsVisible && duo.Bubu.IsVisible, "finish " + rule.Id);
            }
            Check(app.Duo.RequestPair(PairAction.Hug), "start pair interaction");
            for (int i = 0; i < 300 && !app.Duo.Pair.IsVisible; i++) app.Duo.Advance(0.05);
            Check(app.Duo.Pair.IsVisible, "shared pair window");
            app.SetModes(false, false);
            Check(!app.Duo.Pair.IsVisible && !app.Duo.IsInteracting, "stop during pair interaction");
            s.BubuVisible = false;
            app.SetModes(true, false);
            Check(app.Duo.Yier.IsVisible && !app.Duo.Bubu.IsVisible, "remember individual visibility");
            app.SetModes(false, true);
            app.SetModes(false, false);
            await Task.Delay(350);
            Check(app.Desk == null && app.Problem == null, "cancel during initialization");
            return 0;
        }
        catch (Exception ex)
        {
            File.AppendAllText(report, ex.ToString());
            return 1;
        }
    }

    private static async Task VerifySecondary(App app, Screen screen, Action<bool, string> check)
    {
        var duo = app.Duo;
        var yier = duo.Yier;
        var bubu = duo.Bubu;
        var area = screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(yier);
        bool OnScreen(Window window) => window.IsVisible &&
            Screen.FromHandle(new WindowInteropHelper(window).Handle).Equals(screen);
        bool BothOnScreen() => OnScreen(yier) && OnScreen(bubu);
        yier.Left = (area.Left + area.Width / 2.0) / dpi.DpiScaleX - yier.Width / 2;
        yier.Top = (area.Top + area.Height / 2.0) / dpi.DpiScaleY - yier.Height / 2;
        await Task.Delay(100);
        check(OnScreen(yier) && !OnScreen(bubu), $"split displays {screen.DeviceName} {area}");
        duo.Settings.BubuFollowsYier = true;
        double previous = bubu.Left;
        duo.Advance(0.2);
        check(bubu.Left == previous && !duo.RequestPair(PairAction.Hug), "no cross-display drift");
        duo.Recall(yier);
        check(BothOnScreen(), "recall onto secondary");
        previous = bubu.Left;
        duo.Advance(0.2);
        check(BothOnScreen() && bubu.Left > previous, "follow on secondary");
        duo.Settings.BubuFollowsYier = false;
        previous = yier.Left;
        yier.StartWalking(-1);
        await Task.Delay(240);
        check(BothOnScreen() && yier.Left < previous, "walk on secondary");
        yier.ResumeIndependent();
        yier.StartThrow(new Vector(900, 500));
        for (int i = 0; i < 50 && yier.IsUserBusy; i++) await Task.Delay(50);
        var feet = yier.PointToScreen(new Point(yier.Width / 2, yier.Height));
        check(BothOnScreen() && !yier.IsUserBusy && Math.Abs(feet.Y - area.Bottom) <= 2,
            $"throw lands above secondary taskbar at {feet.Y}");
        yier.Left = bubu.Left;
        yier.Top = bubu.Top - 30;
        yier.StartThrow(new Vector(0, 600));
        for (int i = 0; i < 20 && !duo.Pair.IsVisible; i++) await Task.Delay(50);
        check(OnScreen(duo.Pair), "catch on secondary");
        duo.CancelInteraction();
        duo.Recall(yier);
        var chase = duo.Library.AvailableInteractions.First(rule => rule.Mode == "chase");
        check(duo.RequestManualInteraction(chase), "start chase on secondary");
        for (int i = 0; i < 100 && duo.Phase == InteractionPhase.Approaching; i++) duo.Advance(0.05);
        previous = yier.Left;
        duo.Advance(0.1);
        check(duo.Phase == InteractionPhase.Linked && yier.Left != previous && BothOnScreen(), "chase on secondary");
        duo.CancelInteraction();
        check(duo.RequestPair(PairAction.Hug), "start shared animation on secondary");
        for (int i = 0; i < 100 && !duo.Pair.IsVisible; i++) duo.Advance(0.05);
        check(OnScreen(duo.Pair), "shared window on secondary");
        duo.CancelInteraction();
        check(BothOnScreen(), "return from shared animation on secondary");
        app.SetModes(false, false);
        app.SetModes(true, false);
        check(BothOnScreen(), "restore on secondary");
        duo.Recall();
        check(!OnScreen(yier) && !OnScreen(bubu), "explicit primary recall");
    }
}
