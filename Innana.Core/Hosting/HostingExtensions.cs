using Microsoft.Extensions.Hosting;
using Shebrat.Core.Hosting;
using Shebrat.Core.Logging;
using Shebrat.Core.Settings;

namespace Innana.Core.Hosting;

public static class HostingExtensions
{
    public static THostBuilder AddInnanaCore<THostBuilder>(this THostBuilder builder, IReadOnlyList<string> args, ShebratHostSettings buildSettings)
        where THostBuilder : IHostApplicationBuilder
    {
        builder.AddShebratLogging(args, buildSettings)
            .AddShebratSettingsSetup(args, buildSettings)
            .AddShebratSessionSetup(args, buildSettings)
            .AddShebratHostModuleSetup(out _)
            //.AddShebratHostModule<HelloWorldModule>();
            ;
        return builder;
    }
}