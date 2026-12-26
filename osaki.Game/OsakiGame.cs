using osaki.Game.Configuration;
using osaki.Game.Core;
using osaki.Game.Debug;
using osaki.Game.Screens;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Platform;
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

    protected override Storage CreateStorage(GameHost host, Storage defaultStorage) => storage = defaultStorage;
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
        if (Environment.GetEnvironmentVariable("OSAKI_DEMO") != "1")
            return;

        string shotsDir = Environment.GetEnvironmentVariable("OSAKI_SHOTS") ?? Path.Combine(Environment.CurrentDirectory, "docs", "screenshots");

        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "00-main-menu"), 600);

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
                screenStack.Push(new SongSelectScreen());
            }
            catch (Exception e)
            {
                Directory.CreateDirectory(shotsDir);
                File.WriteAllText(Path.Combine(shotsDir, "demo-error.txt"), e.ToString());
                Host.Exit();
            }
        }, 900);

        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "01-song-select"), 2100);

        Scheduler.AddDelayed(() =>
        {
            if (demoBeatmap == null)
                return;

            demoPlayer = new PlayerScreen(demoBeatmap, DifficultyPresets.Normal) { Autopilot = true };
            screenStack.Push(demoPlayer);
        }, 2700);

        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "02-gameplay-early"), 6500);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "03-gameplay-mid"), 10500);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "04-gameplay-late"), 14000);
        Scheduler.AddDelayed(() => take_screenshot(shotsDir, "05-results"), 22500);
        Scheduler.AddDelayed(() => Host.Exit(), 25000);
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
