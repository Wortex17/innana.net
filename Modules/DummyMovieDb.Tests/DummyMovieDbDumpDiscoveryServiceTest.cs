using System.IO.Abstractions;
using Innana.Core.DummyData;
using Innana.Testkit.DummyData;

namespace Innana.Module.DummyMovieDb.Tests;

public class DummyMovieDbDumpDiscoveryServiceTest(DummyDataFixture dummyData)
{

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
            Assert.False(bulkStore.IsBuilt);
        }
    }
}