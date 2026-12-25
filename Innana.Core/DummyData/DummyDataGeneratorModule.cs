using Microsoft.Extensions.DependencyInjection;
using Shebrat.Core.Hosting;

namespace Innana.Core.DummyData;

/// <summary>
/// Generates the dummy data on start when the launch asks for it, see <see cref="IDummyDataGeneratorService"/> for the command line options
/// </summary>
public class DummyDataGeneratorModule : IShebratHostModule
{
    public async Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var generatorService = services.GetRequiredService<IDummyDataGeneratorService>();
        if (!generatorService.IsGenerationRequested)
            return;
        if (generatorService.IsForcedGenerationRequested)
            await generatorService.RegenerateAsync(generatorService.RequestedSeed, cancellationToken);
        else
            await generatorService.GenerateIfMissingAsync(generatorService.RequestedSeed, cancellationToken);
    }
}