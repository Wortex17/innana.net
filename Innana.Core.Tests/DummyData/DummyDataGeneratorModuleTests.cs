using System.IO.Abstractions;
using Innana.Core.DummyData;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innana.Core.Tests.DummyData;

/// <summary>
/// Runs the real generator with Python, writing into a temporary root folder of each test.
/// </summary>
public class DummyDataGeneratorModuleTests : IDisposable
{
    public DummyDataGeneratorModuleTests()
    {
        _dataRootPath = Path.Combine(Path.GetTempPath(), $"innana-tests-dummydata-{Guid.NewGuid():N}");
        _dataRootPathOption = $"{DummyDataGeneratorService.DataRootPathOption}={_dataRootPath}";
    }

    public void Dispose()
    {
        if (Directory.Exists(_dataRootPath))
            Directory.Delete(_dataRootPath, true);
    }

    [Fact]
    public async Task StartAsync_WithoutOption_GeneratesNothing()
    {
        await StartModuleAsync(_dataRootPathOption);

        Assert.False(Directory.Exists(_dataRootPath));
    }

    [Fact]
    public async Task StartAsync_GenerateOption_GeneratesDefaultSeed()
    {
        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
        Assert.Equal([GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed)], Directory.GetDirectories(_dataRootPath));
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithSeed_GeneratesThatSeed()
    {
        await StartModuleAsync("--gen-dummy-data=7", _dataRootPathOption);

        AssertGeneratedData(7);
        Assert.Equal([GetSeedFolderPath(7)], Directory.GetDirectories(_dataRootPath));
    }

    [Fact]
    public async Task StartAsync_GenerateOptionsWithDifferentSeeds_GenerateDifferentData()
    {
        await StartModuleAsync("--gen-dummy-data=7", _dataRootPathOption);
        await StartModuleAsync("--gen-dummy-data=9", _dataRootPathOption);

        Assert.NotEqual(ReadTitles(7), ReadTitles(9));
    }

    [Fact]
    public async Task StartAsync_GenerateOptionGivenTwice_GeneratesLaterSeed()
    {
        await StartModuleAsync("--gen-dummy-data=7", "--gen-dummy-data=9", _dataRootPathOption);

        Assert.Equal([GetSeedFolderPath(9)], Directory.GetDirectories(_dataRootPath));
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithInvalidSeed_GeneratesDefaultSeed()
    {
        await StartModuleAsync("--gen-dummy-data=abc", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithExistingData_KeepsData()
    {
        AddExistingData(DummyDataGeneratorService.DefaultSeed);

        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertExistingData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithIncompleteData_ReplacesData()
    {
        AddExistingData(DummyDataGeneratorService.DefaultSeed);
        File.Delete(Path.Combine(GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed), "actors.csv"));

        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_ForceOptionWithExistingData_ReplacesData()
    {
        AddExistingData(DummyDataGeneratorService.DefaultSeed);
        var leftoverFilePath = Path.Combine(GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed), "leftover.txt");
        File.WriteAllText(leftoverFilePath, "not generated");

        await StartModuleAsync("--force-gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
        Assert.False(File.Exists(leftoverFilePath), "The folder was not wiped before the data was generated again.");
    }

    [Fact]
    public async Task StartAsync_ForceOptionWithSeed_ReplacesOnlyThatSeed()
    {
        AddExistingData(DummyDataGeneratorService.DefaultSeed);
        AddExistingData(7);

        await StartModuleAsync("--gen-dummy-data=7", "--force-gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(7);
        AssertExistingData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_PathOptionAlone_GeneratesNothing()
    {
        await StartModuleAsync(_dataRootPathOption);

        Assert.False(Directory.Exists(_dataRootPath));
    }

    private async Task StartModuleAsync(params string[] args)
    {
        var services = new ServiceCollection()
            .AddSingleton<IDummyDataGeneratorService>(new DummyDataGeneratorService(
                new FileSystem(), NullLogger<DummyDataGeneratorService>.Instance, args))
            .BuildServiceProvider();
        await new DummyDataGeneratorModule().StartAsync(services, TestContext.Current.CancellationToken);
    }

    private void AddExistingData(int seed)
    {
        Directory.CreateDirectory(GetSeedFolderPath(seed));
        foreach (var fileName in DummyDataGeneratorService.DataFileNames)
            File.WriteAllText(Path.Combine(GetSeedFolderPath(seed), fileName), ExistingFileContent);
    }

    private void AssertExistingData(int seed)
    {
        foreach (var fileName in DummyDataGeneratorService.DataFileNames)
            Assert.Equal(ExistingFileContent, File.ReadAllText(Path.Combine(GetSeedFolderPath(seed), fileName)));
    }

    private void AssertGeneratedData(int seed)
    {
        foreach (var fileName in DummyDataGeneratorService.DataFileNames)
        {
            var filePath = Path.Combine(GetSeedFolderPath(seed), fileName);
            Assert.True(File.Exists(filePath), $"Missing {filePath}");
            var content = File.ReadAllText(filePath);
            Assert.NotEqual(ExistingFileContent, content);
            Assert.True(content.Split('\n').Length > 2, $"{filePath} holds no rows besides its header.");
        }
    }

    private string ReadTitles(int seed) => File.ReadAllText(Path.Combine(GetSeedFolderPath(seed), "titles.csv"));

    private string GetSeedFolderPath(int seed) => Path.Combine(_dataRootPath, $"seed{seed}");

    private const string ExistingFileContent = "existing data";

    private readonly string _dataRootPath;
    private readonly string _dataRootPathOption;
}