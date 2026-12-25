using System.IO.Abstractions;
using Innana.Core.DummyData;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
            ;
        return builder;
    }
    
    public static THostBuilder AddInnanaTestableCore<THostBuilder>(this THostBuilder builder, IReadOnlyList<string> args, ShebratHostSettings buildSettings)
        where THostBuilder : IHostApplicationBuilder
    {
        builder.AddInnanaCore(args, buildSettings)
            .AddShebratHostModule<DummyDataGeneratorModule>()
            ;
        builder.Services.TryAddSingleton<IDummyDataGeneratorService>(services => new DummyDataGeneratorService(
            services.GetRequiredService<IFileSystem>(),
            services.GetRequiredService<ILogger<DummyDataGeneratorService>>(),
            args));
        return builder;
    }
}