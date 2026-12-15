using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Wpf;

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
}
