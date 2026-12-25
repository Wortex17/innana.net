using Innana.Core.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Innana.Core.Tests.Hosting;

public class LaunchpadTests
{
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Smoke_DefaultEmptyRun()
    {
        var args = Array.Empty<string>();
        
        
        var hostBuilder = Launchpad.CreateDefaultHostBuilder(args, out var hostSettings);
        using var host = hostBuilder.Build();
        var logger = Launchpad.GetMainLogger(host);
        var sessionManager = Launchpad.GetSessionManager(host);
        
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        Console.WriteLine($"Profile: {sessionManager.HostRuntimeSession.EngineSession.ProfileName}");
        await host.StartAsync(TestContext.Current.CancellationToken);
        var appSettings = Launchpad.GetShebratSettings(host);
        
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested, "Host shut down early.");
        
        await host.StopAsync(TestContext.Current.CancellationToken);
        logger.LogInformation("Exiting with code {ExitCode}", 0);
        
        var runTask = Launchpad.RunCommonHost(args);
        
        await runTask;
    }
    
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task Smoke_DefaultTestableRun()
    {
        var args = Array.Empty<string>();
        
        
        var hostBuilder = Launchpad.CreateDefaultTestableHostBuilder(args, out var hostSettings);
        using var host = hostBuilder.Build();
        var logger = Launchpad.GetMainLogger(host);
        var sessionManager = Launchpad.GetSessionManager(host);
        
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        Console.WriteLine($"Profile: {sessionManager.HostRuntimeSession.EngineSession.ProfileName}");
        await host.StartAsync(TestContext.Current.CancellationToken);
        var appSettings = Launchpad.GetShebratSettings(host);
        
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested, "Host shut down early.");
        
        await host.StopAsync(TestContext.Current.CancellationToken);
        logger.LogInformation("Exiting with code {ExitCode}", 0);
    }
}