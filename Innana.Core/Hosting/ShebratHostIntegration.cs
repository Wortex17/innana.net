using Shebrat.Core.Hosting;

namespace Innana.Core.Hosting;

public static class ShebratHostIntegration
{
    public const string ShebratEngineName = "Infrablack.Innana";
    public const string ShebratHostPrefix = "Infrablack.Innana";
    public const string DefaultLoggerName = "Innana.Core";

    public static ShebratHostSettings CreateDefaultShebratHostSettings()
    {
        return new ShebratHostSettings(ShebratEngineName);
    } 
}