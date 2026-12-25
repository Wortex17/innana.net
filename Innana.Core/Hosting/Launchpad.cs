using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shebrat.Core.Hosting;
using Shebrat.Core.Sessions;
using Shebrat.Core.Settings;
using Shebrat.LP;

namespace Innana.Core.Hosting;

public abstract class Launchpad
{
    public static ShebratHostBuilder CreateDefaultHostBuilder(string[] args, out ShebratHostSettings shebratHostSettings)
    {
        shebratHostSettings = ShebratHostIntegration.CreateDefaultShebratHostSettings();
        return ShebratLaunchpad.CreateCommonBuilder(args, shebratHostSettings)
            .AddInnanaCore(args, shebratHostSettings)
            ;
    }
    
    public static ShebratHostBuilder CreateDefaultTestableHostBuilder(string[] args, out ShebratHostSettings shebratHostSettings)
    {
        shebratHostSettings = ShebratHostIntegration.CreateDefaultShebratHostSettings();
        return ShebratLaunchpad.CreateCommonBuilder(args, shebratHostSettings)
                .AddInnanaTestableCore(args, shebratHostSettings)
            ;
    }

    public static ILogger GetMainLogger(IHost host)
    {
        return host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ShebratHostIntegration.DefaultLoggerName);
    }

    public static IShebratSessionManager GetSessionManager(IHost host)
    {
        return host.Services.GetRequiredService<IShebratSessionManager>();
    }
    
    public static IShebratSettingsService GetShebratSettings(IHost host)
    {
        return host.Services.GetRequiredService<IShebratSettingsService>();
    }
    
    public static async Task RunCommonHost(string[] args)
    {
        var hostBuilder = CreateDefaultHostBuilder(args, out var hostSettings);
        using var host = hostBuilder.Build();
        var logger = GetMainLogger(host);
        Console.WriteLine($"Profile: {host.Services.GetRequiredService<IShebratSessionManager>().HostRuntimeSession.EngineSession.ProfileName}");
        await host.StartAsync();
        var appSettings = host.Services.GetRequiredService<IShebratSettingsService>();
        await host.StopAsync();
        logger.LogInformation("Exiting with code {ExitCode}", 0);
    }
}