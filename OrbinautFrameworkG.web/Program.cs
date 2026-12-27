using Godot;
using Engine = twodog.Engine;

namespace OrbinautFrameworkG.Web;

/// <summary>
///     Entry point for the browser WebAssembly host.
/// </summary>
public static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.WriteLine("OrbinautFrameworkG (web) starting...");

        Engine.RegisterWebPluginsInitializer(TwoDogWebBoot.PluginsInitializer());

        var engine = new Engine("OrbinautFrameworkG", args: args);
        try
        {
            engine.Start();
            GD.Print("2dog is running in the browser!");
            GD.Print("Scene Root: ", engine.Tree.CurrentScene.Name);
            engine.Run();
        }
        catch
        {
            await engine.DisposeAsync();
            throw;
        }

        return 0;
    }
}
