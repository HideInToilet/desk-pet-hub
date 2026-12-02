using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskPetHub.Models;
using DeskPetHub.Rendering;

namespace DeskPetHub;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--render-preview", StringComparison.OrdinalIgnoreCase))
        {
            RenderQaPreviews(e.Args[1]);
            Shutdown(0);
            return;
        }

        _singleInstanceMutex = new Mutex(true, "DeskPetHub_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "百变桌宠已经在运行啦！\n请查看屏幕角落，或点击右下角系统托盘图标打开选项设置。",
                "百变桌宠",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void RenderQaPreviews(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var sprites = new SpriteBank();
        var stage = new PetStageControl(sprites);

        var scenarios = new (string File, PetTheme Theme, PetSlot Slot, string Key)[]
        {
            ("preview_01_hp_harry.png", PetTheme.HarryPotter, PetSlot.Char1, "single_tap"),
            ("preview_02_hp_hermione.png", PetTheme.HarryPotter, PetSlot.Char2, "single_tap"),
            ("preview_03_hp_draco.png", PetTheme.HarryPotter, PetSlot.Char3, "single_tap"),
            ("preview_04_hp_trio.png", PetTheme.HarryPotter, PetSlot.Trio, "trio_live"),
            ("preview_05_hp_cheer.png", PetTheme.HarryPotter, PetSlot.Trio, "trio_cheer"),
            ("preview_06_fr_trio.png", PetTheme.Friends, PetSlot.Trio, "trio_live"),
            ("preview_07_tj_trio.png", PetTheme.TomAndJerry, PetSlot.Trio, "trio_live"),
            ("preview_09_sleep_fr.png", PetTheme.Friends, PetSlot.Trio, "trio_sleep"),
            ("preview_10_sleep_hp.png", PetTheme.HarryPotter, PetSlot.Trio, "trio_sleep"),
            ("preview_11_sleep_tj.png", PetTheme.TomAndJerry, PetSlot.Trio, "trio_sleep"),
            ("preview_12_fr_cheer.png", PetTheme.Friends, PetSlot.Trio, "trio_cheer"),
        };

        foreach (var (file, theme, slot, key) in scenarios)
        {
            stage.SetPreviewScenario(theme, slot, key);
            var w = stage.LogicalWidth;
            var h = stage.LogicalHeight;
            stage.Measure(new Size(w, h));
            stage.Arrange(new Rect(0, 0, w, h));
            stage.UpdateLayout();

            const double scale = 2.0;
            var rtb = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 42, 58)), null, new Rect(0, 0, w, h));
            rtb.Render(dv);
            rtb.Render(stage);

            SavePng(rtb, Path.Combine(outputDir, file));
        }

        // Also render the dedicated SettingsWindow UI itself for visual layout audit!
        var settingsWin = new SettingsWindow(sprites, new PetSettings { Theme = PetTheme.HarryPotter, Slot = PetSlot.Trio });
        settingsWin.Measure(new Size(540, 800));
        var desired = settingsWin.DesiredSize;
        var rootEl = (FrameworkElement)settingsWin.Content;
        rootEl.Measure(new Size(540, 800));
        rootEl.Arrange(new Rect(0, 0, 540, rootEl.DesiredSize.Height));
        rootEl.UpdateLayout();

        const double uiScale = 1.5;
        int uw = (int)(540 * uiScale);
        int uh = (int)(Math.Ceiling(rootEl.DesiredSize.Height) * uiScale);
        var uiRtb = new RenderTargetBitmap(uw, uh, 96 * uiScale, 96 * uiScale, PixelFormats.Pbgra32);
        var bgDv = new DrawingVisual();
        using (var dc = bgDv.RenderOpen())
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(20, 26, 36)), null, new Rect(0, 0, 540, rootEl.DesiredSize.Height));
        uiRtb.Render(bgDv);
        uiRtb.Render(rootEl);
        SavePng(uiRtb, Path.Combine(outputDir, "preview_08_settings_ui.png"));
    }

    private static void SavePng(BitmapSource bmp, string path)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
