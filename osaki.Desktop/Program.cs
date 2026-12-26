using osaki.Game;
using osu.Framework;
using osu.Framework.Platform;

namespace osaki.Desktop;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using (GameHost host = Host.GetSuitableDesktopHost(@"osaki"))
        using (var game = new OsakiGame())
            host.Run(game);
    }
}
