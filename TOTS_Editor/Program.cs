using TOTS_Editor.Services;

namespace TOTS_Editor;

internal static class Program
{
    /// <summary>
    /// Entry point. Registers the assembly resolver FIRST (before any game/mod type is touched),
    /// then hands off to <see cref="AppRunner"/> which is JIT-compiled only after the resolver is
    /// in place. Keep this method free of references to game/mod types.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        AssemblyResolver.Register();
        return AppRunner.Run(args);
    }
}
