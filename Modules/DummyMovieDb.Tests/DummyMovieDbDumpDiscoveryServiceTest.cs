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
            Assert.Equal(DummyMovieDbBulkSourceDiscoverer.ProviderId, bulkSource.ProviderId);
            Assert.Equal(DummyMovieDbBulkSourceDiscoverer.DiscovererId, bulkSource.DiscovererId);
        }
    }
}