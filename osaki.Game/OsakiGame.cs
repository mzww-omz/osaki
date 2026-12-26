using osaki.Game.Configuration;
using osaki.Game.Core;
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
        dependencies.Cache(config = new OsakiConfigManager(storage));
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

    private async void take_screenshot(string shotsDir, string name)
    {
        try
        {
            Directory.CreateDirectory(shotsDir);
            File.AppendAllText(Path.Combine(shotsDir, "diag.txt"),
                $"{name} screen={screenStack.CurrentScreen?.GetType().Name} player={demoPlayer?.DiagnosticInfo ?? "-"}\n");

            var image = await Host.TakeScreenshotAsync();
            string path = Path.Combine(shotsDir, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            image.SaveAsPng(path);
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
