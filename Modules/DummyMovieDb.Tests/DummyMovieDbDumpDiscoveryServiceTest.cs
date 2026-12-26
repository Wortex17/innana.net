using System.IO.Abstractions;
using System.Text.Json;
using Innana.Core.DummyData;
using Innana.Testkit.DummyData;

namespace Innana.Module.DummyMovieDb.Tests;

public class DummyMovieDbDumpDiscoveryServiceTest(DummyDataFixture dummyData) : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "innana-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public async Task DiscoverBulkSources()
    {
        var fs = new FileSystem();
        var discovery = new DummyMovieDbDumpDiscoveryService(fs);
        discovery.ConfigureDiscoveryRoot(dummyData.DataFolderPath);
        
        var bulkSources = await discovery.DiscoverBulkSources();
        
        Assert.Equal(DummyDataGeneratorService.GenerationCount, bulkSources.Count);
        for(int i = 0; i < bulkSources.Count; i++)
        {
            var bulkSource = bulkSources[i];
            Assert.Equal(dummyData.GetGenerationFolderPath(i+1), bulkSource.Path);
            Assert.Equal(DummyMovieDbBulkSourceDiscoverer.DataProviderId, bulkSource.DataProviderId);
            Assert.Equal(DummyMovieDbBulkSourceDiscoverer.DiscovererId, bulkSource.DiscovererId);
        }
    }

    [Fact]
    public async Task DiscoverBulkStores()
    {
        var fs = new FileSystem();
        var sourceDiscovery = new DummyMovieDbDumpDiscoveryService(fs);
        sourceDiscovery.ConfigureDiscoveryRoot(dummyData.DataFolderPath);
        var bulkSources = await sourceDiscovery.DiscoverBulkSources();
        var storeProvider = new DummyMovieDbBulkStoreProvider(fs);
        
        var bulkStores = await storeProvider.DiscoverBulkStores(bulkSources);
        
        //For now this would disocver our stubbed dummy store, 1 per source
        Assert.Equal(bulkSources.Count, bulkStores.Count);
        for(int i = 0; i < bulkStores.Count; i++)
        {
            var bulkStore = bulkStores[i];
            var bulkSource = bulkSources[i];
            Assert.Same(bulkSource, bulkStore.Source);
            Assert.Equal(DummyMovieDbBulkStoreProvider.DataProviderId, bulkStore.ProviderId);
            Assert.Equal(DummyMovieDbBulkStoreProvider.StoreBuilderId, bulkStore.StoreBuilderId);
            Assert.Equal(DummyMovieDbBulkStoreBuildState.Unbuilt, bulkStore.BuildState);
        }
    }

    [Fact]
    public async Task BuildBulkStore()
    {
        var fs = new FileSystem();
        CopyGeneration(2);
        var bulkStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));

        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(bulkStore, TestContext.Current.CancellationToken);

        Assert.Equal(DummyMovieDbBulkStoreBuildState.Built, bulkStore.BuildState);
        var storeDir = Path.Combine(bulkStore.Source.Path, DummyMovieDbBulkStoreProvider.StoreBuilderId);
        Assert.Equal(Path.Combine(storeDir, DummyMovieDbBulkStoreProvider.StoreDatabaseFileName), bulkStore.DatabaseFilePath);
        Assert.Equal(Path.Combine(storeDir, DummyMovieDbBulkStoreProvider.StoreManifestFileName), bulkStore.ManifestFilePath);
        Assert.True(File.Exists(bulkStore.DatabaseFilePath));

        var manifest = JsonSerializer.Deserialize<DummyMovieDbBulkStoreManifest>(
            await File.ReadAllTextAsync(bulkStore.ManifestFilePath!, TestContext.Current.CancellationToken),
            DummyMovieDbBulkStoreManifest.JsonOptions);
        Assert.NotNull(manifest);
        Assert.Equal(DummyMovieDbBulkStoreProvider.StoreBuilderId, manifest.StoreBuilderId);
        Assert.Equal(DummyMovieDbBulkStoreProvider.DataProviderId, manifest.ProviderId);
        Assert.Equal(bulkStore.Source.Name, manifest.SourceName);
        Assert.Equal(DummyMovieDbBulkStoreProvider.StoreDatabaseFileName, manifest.DatabaseFileName);
        Assert.Equal(
            [DummyMovieDbDumpReader.TitlesFileName, DummyMovieDbDumpReader.ActorsFileName, DummyMovieDbDumpReader.EpisodesFileName],
            manifest.SourceFiles.Select(sourceFile => sourceFile.Name));
        foreach (var sourceFile in manifest.SourceFiles)
        {
            Assert.True(sourceFile.Exists);
            Assert.Equal(new FileInfo(Path.Combine(bulkStore.Source.Path, sourceFile.Name)).Length, sourceFile.Length);
            Assert.Matches("^[0-9a-f]{64}$", sourceFile.QuickHash);
        }
        Assert.Equal(manifest.SourceFiles.Count, manifest.SourceFiles.Select(sourceFile => sourceFile.QuickHash).Distinct().Count());
    }

    [Fact]
    public async Task DiscoverBuiltBulkStore()
    {
        var fs = new FileSystem();
        CopyGeneration(2);
        var builtStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(builtStore, TestContext.Current.CancellationToken);

        var bulkStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));

        Assert.NotSame(builtStore, bulkStore);
        Assert.Equal(DummyMovieDbBulkStoreBuildState.Built, bulkStore.BuildState);
        Assert.Equal(builtStore.Source.Path, bulkStore.Source.Path);
        Assert.Equal(DummyMovieDbBulkStoreProvider.StoreBuilderId, bulkStore.StoreBuilderId);
        Assert.Equal(builtStore.DatabaseFilePath, bulkStore.DatabaseFilePath);
        Assert.Equal(builtStore.ManifestFilePath, bulkStore.ManifestFilePath);
    }

    [Fact]
    public async Task RebuildUnfinishedBulkStore()
    {
        var fs = new FileSystem();
        CopyGeneration(2);
        var builtStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(builtStore, TestContext.Current.CancellationToken);
        File.Delete(builtStore.ManifestFilePath!);
        var leftoverFilePath = Path.Combine(Path.GetDirectoryName(builtStore.DatabaseFilePath)!, "leftover.tmp");
        await File.WriteAllTextAsync(leftoverFilePath, "", TestContext.Current.CancellationToken);

        var bulkStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        Assert.Equal(DummyMovieDbBulkStoreBuildState.Unbuilt, bulkStore.BuildState);
        Assert.Null(bulkStore.ManifestFilePath);

        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(bulkStore, TestContext.Current.CancellationToken);

        Assert.Equal(DummyMovieDbBulkStoreBuildState.Built, bulkStore.BuildState);
        Assert.True(File.Exists(bulkStore.ManifestFilePath));
        Assert.True(File.Exists(bulkStore.DatabaseFilePath));
        Assert.False(File.Exists(leftoverFilePath));
    }

    [Theory]
    [InlineData("changed source file")]
    [InlineData("removed source file")]
    [InlineData("added source file")]
    [InlineData("other store builder version")]
    [InlineData("unreadable manifest")]
    public async Task DiscoverOutOfSyncBulkStore(string change)
    {
        var fs = new FileSystem();
        var cancellationToken = TestContext.Current.CancellationToken;
        CopyGeneration(2);
        var sourceDir = Path.Combine(_tempRoot, "gen2");
        // Built without episodes, so adding them is a change as well
        File.Delete(Path.Combine(sourceDir, DummyMovieDbDumpReader.EpisodesFileName));
        var builtStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(builtStore, cancellationToken);

        switch (change)
        {
            case "changed source file":
                await ChangeFirstRecord(Path.Combine(sourceDir, DummyMovieDbDumpReader.TitlesFileName), cancellationToken);
                break;
            case "removed source file":
                File.Delete(Path.Combine(sourceDir, DummyMovieDbDumpReader.ActorsFileName));
                break;
            case "added source file":
                File.Copy(dummyData.GetDataFilePath(2, DummyMovieDbDumpReader.EpisodesFileName), Path.Combine(sourceDir, DummyMovieDbDumpReader.EpisodesFileName));
                break;
            case "other store builder version":
                var manifestText = await File.ReadAllTextAsync(builtStore.ManifestFilePath!, cancellationToken);
                await File.WriteAllTextAsync(builtStore.ManifestFilePath!,
                    manifestText.Replace(DummyMovieDbBulkStoreProvider.StoreBuilderId, "innana.dummymoviedb.bulkstore.v-1"), cancellationToken);
                break;
            case "unreadable manifest":
                await File.WriteAllTextAsync(builtStore.ManifestFilePath!, "{ not json", cancellationToken);
                break;
        }

        var bulkStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));

        Assert.Equal(DummyMovieDbBulkStoreBuildState.OutOfSync, bulkStore.BuildState);
        Assert.Equal(builtStore.DatabaseFilePath, bulkStore.DatabaseFilePath);
        Assert.Equal(builtStore.ManifestFilePath, bulkStore.ManifestFilePath);
    }

    [Fact]
    public async Task RebuildOutOfSyncBulkStore()
    {
        var fs = new FileSystem();
        CopyGeneration(2);
        var titlesFilePath = Path.Combine(_tempRoot, "gen2", DummyMovieDbDumpReader.TitlesFileName);
        var builtStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(builtStore, TestContext.Current.CancellationToken);
        await ChangeFirstRecord(titlesFilePath, TestContext.Current.CancellationToken);
        var bulkStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        Assert.Equal(DummyMovieDbBulkStoreBuildState.OutOfSync, bulkStore.BuildState);

        await new DummyMovieDbBulkStoreProvider(fs).BuildBulkStore(bulkStore, TestContext.Current.CancellationToken);

        Assert.Equal(DummyMovieDbBulkStoreBuildState.Built, bulkStore.BuildState);
        var rediscoveredStore = Assert.Single(await DiscoverBulkStoresOfTempRoot(fs));
        Assert.Equal(DummyMovieDbBulkStoreBuildState.Built, rediscoveredStore.BuildState);
    }

    /// <summary>
    /// Changes the id of the first record, the way a newer dump would differ, and keeps the file valid.
    /// </summary>
    private static async Task ChangeFirstRecord(string filePath, CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync(filePath, cancellationToken);
        lines[1] = lines[1].Insert(lines[1].IndexOf(','), "b");
        await File.WriteAllLinesAsync(filePath, lines, cancellationToken);
    }

    /// <summary>
    /// Copies one generation of the dummy data into the temp root.
    /// Stores are built in a copy so the shared dummy data stays unbuilt for the other tests.
    /// </summary>
    private void CopyGeneration(int generation)
    {
        var sourceDir = dummyData.GetGenerationFolderPath(generation);
        var targetDir = Directory.CreateDirectory(Path.Combine(_tempRoot, Path.GetFileName(sourceDir))).FullName;
        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)));
    }

    private async Task<List<DummyMovieDbBulkStore>> DiscoverBulkStoresOfTempRoot(IFileSystem fs)
    {
        var sourceDiscovery = new DummyMovieDbDumpDiscoveryService(fs);
        sourceDiscovery.ConfigureDiscoveryRoot(_tempRoot);
        return await new DummyMovieDbBulkStoreProvider(fs).DiscoverBulkStores(await sourceDiscovery.DiscoverBulkSources());
    }
}