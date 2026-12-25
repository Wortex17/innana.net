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
    public async Task StartAsync_GenerateOption_GeneratesAllGenerationsOfDefaultSeed()
    {
        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
        Assert.Equal([GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed)], Directory.GetDirectories(_dataRootPath));
    }

    [Fact]
    public async Task StartAsync_GenerateOption_GeneratesChangesBetweenGenerations()
    {
        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        for (var generation = 2; generation <= DummyDataGeneratorService.GenerationCount; generation++)
        {
            var previousTitleIds = ReadFirstColumn(DummyDataGeneratorService.DefaultSeed, generation - 1, "titles.csv").ToHashSet();
            var titleIds = ReadFirstColumn(DummyDataGeneratorService.DefaultSeed, generation, "titles.csv").ToHashSet();
            var changedTitleIds = File.ReadAllLines(GetDataFilePath(DummyDataGeneratorService.DefaultSeed, generation, DummyDataGeneratorService.ChangesFileName))
                .Skip(1)
                .Select(line => line.Split(','))
                .GroupBy(columns => columns[1], columns => columns[0])
                .ToDictionary(group => group.Key, group => group.ToHashSet());

            Assert.Equal(DummyDataGeneratorService.AddedTitlesPerGeneration, changedTitleIds["added"].Count);
            Assert.Equal(DummyDataGeneratorService.ModifiedTitlesPerGeneration, changedTitleIds["modified"].Count);
            Assert.Equal(DummyDataGeneratorService.RemovedTitlesPerGeneration, changedTitleIds["removed"].Count);
            Assert.Equal(titleIds.Except(previousTitleIds).Order(), changedTitleIds["added"].Order());
            Assert.Equal(previousTitleIds.Except(titleIds).Order(), changedTitleIds["removed"].Order());
            Assert.Subset(previousTitleIds.Intersect(titleIds).ToHashSet(), changedTitleIds["modified"]);
        }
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

        Assert.NotEqual(File.ReadAllText(GetDataFilePath(7, 1, "titles.csv")), File.ReadAllText(GetDataFilePath(9, 1, "titles.csv")));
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
        await AddExistingDataAsync(DummyDataGeneratorService.DefaultSeed);

        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertExistingData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithIncompleteData_ReplacesData()
    {
        await AddExistingDataAsync(DummyDataGeneratorService.DefaultSeed);
        File.Delete(GetDataFilePath(DummyDataGeneratorService.DefaultSeed, 2, "actors.csv"));

        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_GenerateOptionWithDataOfOtherCounts_ReplacesData()
    {
        await AddExistingDataAsync(DummyDataGeneratorService.DefaultSeed);
        var manifestPath = Path.Combine(GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed), DummyDataGeneratorService.ManifestFileName);
        File.WriteAllText(manifestPath, File.ReadAllText(manifestPath).Replace("\"added\": 10", "\"added\": 3"));

        await StartModuleAsync("--gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
    }

    [Fact]
    public async Task StartAsync_ForceOptionWithExistingData_ReplacesData()
    {
        await AddExistingDataAsync(DummyDataGeneratorService.DefaultSeed);
        var leftoverFilePath = Path.Combine(GetSeedFolderPath(DummyDataGeneratorService.DefaultSeed), "leftover.txt");
        File.WriteAllText(leftoverFilePath, "not generated");

        await StartModuleAsync("--force-gen-dummy-data", _dataRootPathOption);

        AssertGeneratedData(DummyDataGeneratorService.DefaultSeed);
        Assert.False(File.Exists(leftoverFilePath), "The folder was not wiped before the data was generated again.");
    }

    [Fact]
    public async Task StartAsync_ForceOptionWithSeed_ReplacesOnlyThatSeed()
    {
        await AddExistingDataAsync(DummyDataGeneratorService.DefaultSeed);
        await AddExistingDataAsync(7);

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

    // Generates the data, then marks its first titles file, so it can be told apart from data generated later
    private async Task AddExistingDataAsync(int seed)
    {
        await StartModuleAsync($"--gen-dummy-data={seed}", _dataRootPathOption);
        File.WriteAllText(GetDataFilePath(seed, 1, "titles.csv"), ExistingDataMarker);
    }

    private void AssertExistingData(int seed)
    {
        Assert.Equal(ExistingDataMarker, File.ReadAllText(GetDataFilePath(seed, 1, "titles.csv")));
    }

    private void AssertGeneratedData(int seed)
    {
        for (var generation = 1; generation <= DummyDataGeneratorService.GenerationCount; generation++)
        {
            var fileNames = generation == 1
                ? DummyDataGeneratorService.DataFileNames
                : DummyDataGeneratorService.DataFileNames.Append(DummyDataGeneratorService.ChangesFileName);
            foreach (var fileName in fileNames)
            {
                var filePath = GetDataFilePath(seed, generation, fileName);
                Assert.True(File.Exists(filePath), $"Missing {filePath}");
                Assert.True(File.ReadAllLines(filePath).Length > 1, $"{filePath} holds no rows besides its header.");
            }
        }
        Assert.True(File.Exists(Path.Combine(GetSeedFolderPath(seed), DummyDataGeneratorService.ManifestFileName)), "Missing the manifest");
    }

    // The ids come first and never hold commas, unlike later columns
    private IEnumerable<string> ReadFirstColumn(int seed, int generation, string fileName)
    {
        return File.ReadAllLines(GetDataFilePath(seed, generation, fileName)).Skip(1).Select(line => line.Split(',')[0]);
    }

    private string GetDataFilePath(int seed, int generation, string fileName) => Path.Combine(GetSeedFolderPath(seed), $"gen{generation}", fileName);

    private string GetSeedFolderPath(int seed) => Path.Combine(_dataRootPath, $"seed{seed}");

    private const string ExistingDataMarker = "existing data";

    private readonly string _dataRootPath;
    private readonly string _dataRootPathOption;
}