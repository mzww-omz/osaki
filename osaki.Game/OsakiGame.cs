using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Debug;
using osaki.Game.Screens;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Platform;
using osu.Framework;
using osu.Framework.Screens;
using FrameworkGame = osu.Framework.Game;
using SixLabors.ImageSharp;

namespace osaki.Game;

public partial class OsakiGame : FrameworkGame
{
    private Storage storage = null!;
    private ScreenStack screenStack = null!;
    private OsakiBeatmapLibrary beatmaps = null!;
    private OsakiSession session = null!;
    private PlayerScreen? demoPlayer;
    private Core.Import.ImportedBeatmap? demoBeatmap;

    protected override Storage CreateStorage(GameHost host, Storage defaultStorage)
    {
        // Platform-appropriate persistent data directory:
        // macOS keeps the platform convention (~/Library/Application Support/osaki)
        // instead of the XDG default .NET would choose on Unix.
        if (RuntimeInfo.OS == RuntimeInfo.Platform.macOS)
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Application Support", "osaki");

            return storage = new NativeStorage(path, host);
        }

        return storage = defaultStorage;
    }
    protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
    {
        var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
        dependencies.Cache(new OsakiConfigManager(storage));
        dependencies.Cache(beatmaps = new OsakiBeatmapLibrary(storage));
        dependencies.Cache(session = new OsakiSession(storage));
        return dependencies;
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        Window.Title = "osaki";

        // Local file drag-drop imports beatmaps from anywhere on the system.
        Window.DragDrop += path =>
        {
            if (!Core.Import.BeatmapImporter.IsSupportedFile(path))
                return;

            Schedule(() =>
            {
                try
                {
                    beatmaps.Import(path);
                    screenStack.Push(new ImportScreen(importedNotice: $"Imported: {Path.GetFileName(path)}"));
                }
                catch (Exception e)
                {
                    screenStack.Push(new ImportScreen(importedNotice: $"Import failed: {e.Message}"));
                }
            });
        };

        Add(screenStack = new ScreenStack
        {
            RelativeSizeAxes = Axes.Both
        });

        screenStack.Push(new MainMenuScreen());

        run_demo_if_requested();
    }

    /// <summary>
    /// Scripted native run for verification and screenshots (OSAKI_DEMO=1):
    /// imports an original demo chart, plays it with the autopilot harness,
    /// captures screenshots of gameplay and the result screen, then exits.
    /// </summary>
    private void run_demo_if_requested()
    {
        string mode = Environment.GetEnvironmentVariable("OSAKI_DEMO") ?? string.Empty;
        if (mode != "1" && mode != "visualizer")
            return;

        string shotsDir = Environment.GetEnvironmentVariable("OSAKI_SHOTS") ?? Path.Combine(Environment.CurrentDirectory, "docs", "screenshots");
        bool visualizer = mode == "visualizer";

        Scheduler.AddDelayed(() =>
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "osaki-demo");
                Directory.CreateDirectory(dir);

                string wavPath = Path.Combine(dir, "demo.wav");
                DemoContent.WriteSilentWav(wavPath);

                string osuPath = Path.Combine(dir, "demo.osu");
                File.WriteAllText(osuPath, DemoContent.GenerateDemoOsu());

                demoBeatmap = beatmaps.Import(osuPath);

                if (visualizer)
                {
                    demoPlayer = new PlayerScreen(demoBeatmap, DifficultyPresets.Normal, visualizerMode: true);
                    screenStack.Push(demoPlayer);
                }
                else
                {
                    screenStack.Push(new SongSelectScreen());
                }
            }
            catch (Exception e)
            {
                Directory.CreateDirectory(shotsDir);
                File.WriteAllText(Path.Combine(shotsDir, "demo-error.txt"), e.ToString());
                Host.Exit();
            }
        }, 900);

        if (visualizer)
        {
            Scheduler.AddDelayed(() => take_screenshot(shotsDir, "10-visualizer-early"), 5000);
            Scheduler.AddDelayed(() => take_screenshot(shotsDir, "11-visualizer-late"), 12000);
            Scheduler.AddDelayed(() => Host.Exit(), 16000);
            return;
        }

        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "00-main-menu"), 600);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "01-song-select"), 2100);

        Scheduler.AddDelayed(() => screenStack.Push(new SettingsScreen()), 2400);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "02-settings"), 3300);
        Scheduler.AddDelayed(() => screenStack.Exit(), 3600);

        Scheduler.AddDelayed(() => screenStack.Push(new ImportScreen()), 3900);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "03-import"), 4800);
        Scheduler.AddDelayed(() => screenStack.Exit(), 5100);

        Scheduler.AddDelayed(() =>
        {
            if (demoBeatmap == null)
                return;

            demoPlayer = new PlayerScreen(demoBeatmap, DifficultyPresets.Normal) { Autopilot = true };
            screenStack.Push(demoPlayer);
        }, 5400);

        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "04-gameplay-early"), 9000);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "05-gameplay-mid"), 13000);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "06-gameplay-late"), 16500);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "07-results"), 26500);
        Scheduler.AddDelayed(() => Host.Exit(), 29000);
    }

    private async void take_screenshot(string shotsDir, string name)
    {
        try
        {
            Directory.CreateDirectory(shotsDir);
            File.AppendAllText(Path.Combine(shotsDir, "diag.txt"),
                $"{name} screen={screenStack.CurrentScreen?.GetType().Name} player={demoPlayer?.DiagnosticInfo ?? "-"}\n");

            var image = await Host.TakeScreenshotAsync();
            image.SaveAsPng(Path.Combine(shotsDir, name + ".png"));
        }
        catch (Exception e)
        {
            try
            {
                Directory.CreateDirectory(shotsDir);
                File.AppendAllText(Path.Combine(shotsDir, "demo-error.txt"), $"{name}: {e.Message}\n");
            }
            catch
            {
                // ignore
            }
        }
    }
}
