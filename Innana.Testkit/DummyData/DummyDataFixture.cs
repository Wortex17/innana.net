using System.IO.Abstractions;
using Innana.Core.DummyData;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Innana.Testkit.DummyData;

/// <summary>
/// Generates the dummy data of <see cref="DummyDataGeneratorService.DefaultSeed"/> once, unless it exists already, and provides its folders to tests.
/// The data is the one of the repository, shared by all tests and test runs, so tests may only read it.
/// </summary>
/// <remarks>
/// Meant to be used as an assembly fixture: register it once per test project with
/// <c>[assembly: AssemblyFixture(typeof(DummyDataFixture))]</c>, then take it as a constructor parameter of the test classes.
/// Tests that change data should copy a generation folder into a temporary folder first.
/// Needs Python 3, see <see cref="IDummyDataGeneratorService"/>.
/// </remarks>
public class DummyDataFixture : IAsyncLifetime
{
    /// <returns>The folder holding all generations, see <see cref="GetGenerationFolderPath"/></returns>
    /// <exception cref="InvalidOperationException">When read before the fixture was initialized</exception>
    public string DataFolderPath => _dataFolderPath ?? throw new InvalidOperationException($"The {nameof(DummyDataFixture)} is not initialized yet.");

    /// <returns>The folder holding the given <paramref name="generation"/>, from 1 to <see cref="DummyDataGeneratorService.GenerationCount"/></returns>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="generation"/> is not between 1 and <see cref="DummyDataGeneratorService.GenerationCount"/></exception>
    public string GetGenerationFolderPath(int generation)
    {
        if (generation is < 1 or > DummyDataGeneratorService.GenerationCount)
            throw new ArgumentOutOfRangeException(nameof(generation), generation, $"The dummy data has generations 1 to {DummyDataGeneratorService.GenerationCount}.");
        return Path.Combine(DataFolderPath, $"{DummyDataGeneratorService.GenerationFolderNamePrefix}{generation}");
    }

    /// <returns>The path of the given data file, eg. <c>titles.csv</c>, of the given <paramref name="generation"/></returns>
    public string GetDataFilePath(int generation, string fileName)
    {
        return Path.Combine(GetGenerationFolderPath(generation), fileName);
    }

    public async ValueTask InitializeAsync()
    {
        var generatorService = new DummyDataGeneratorService(new FileSystem(), NullLogger<DummyDataGeneratorService>.Instance, []);
        _dataFolderPath = await generatorService.GenerateIfMissingAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private string? _dataFolderPath;
}