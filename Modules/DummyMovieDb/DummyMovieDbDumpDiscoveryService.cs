using System.IO.Abstractions;

namespace Innana.Module.DummyMovieDb;

public class DummyMovieDbBulkSource
{
    /// <summary>
    /// The displayable name of this source
    /// </summary>
    public required string Name { get; set; }
    /// <summary>
    /// The resource/file path of this source
    /// </summary>
    public required string Path { get; set; }
    /// <summary>
    /// The canonical id of the metadata provider behind this source, ie. 'tmdb' or 'soundcloud'
    /// </summary>
    public required string DataProviderId { get; set; }
    /// <summary>
    /// The canonical id of the module/disocvery service that found this source, ie. 'innana.dummymoviedb'
    /// </summary>
    public required string DiscovererId { get; set; }
}

/// <summary>
/// A store containing queryable data from a bulk source, once built
/// </summary>
public class DummyMovieDbBulkStore
{
    /// <summary>
    /// The displayable name of this store
    /// </summary>
    public required string Name { get; set; }
    public required DummyMovieDbBulkSource Source { get; set; }
    /// <summary>
    /// The canonical id of the metadata provider behind this store, ie. 'tmdb' or 'soundcloud'
    /// </summary>
    public required string ProviderId { get; set; }
    /// <summary>
    /// The fully qualified id of the store builder behind this store, usually with a version specifier
    /// ie. 'innana.moviedb.movies.v1'
    /// </summary>
    public required string StoreBuilderId { get; set; }
    /// <summary>
    /// True if this store was built and is loadable
    /// </summary>
    public bool IsBuilt { get; set; } = false;
}

public class DummyMovieDbBulkSourceDiscoverer(IFileSystem fileSystem, string discoveryRoot)
{
    public const string DataProviderId = "dummymoviedb";
    public const string DiscovererId = "innana.dummymoviedb";
    
    public async Task<List<DummyMovieDbBulkSource>> DiscoverBulkSources()
    {
        List<DummyMovieDbBulkSource> discoveredSources = new List<DummyMovieDbBulkSource>();
        var discoveryRootDir = fileSystem.DirectoryInfo.New(discoveryRoot);
        if (discoveryRootDir.Exists)
        {
            foreach (var potentialBulkSourceDir in discoveryRootDir.GetDirectories()
                         .OrderBy(directory => directory.Name, StringComparer.Ordinal))
            {
                discoveredSources.Add(new DummyMovieDbBulkSource()
                {
                    Name = potentialBulkSourceDir.Name,
                    Path = potentialBulkSourceDir.FullName,
                    DataProviderId = "dummymoviedb",
                    DiscovererId = "innana.dummymoviedb",
                });
            }
        }
        return discoveredSources;
    }
}

/// <summary>
/// Discovers potential readable dumps in a search directory.
/// </summary>
public class DummyMovieDbDumpDiscoveryService(IFileSystem fileSystem)
{
    public void ConfigureDiscoveryRoot(string discoveryRoot)
    {
        _discoveryRoot = discoveryRoot;
    }
    
    public async Task<List<DummyMovieDbBulkSource>> DiscoverBulkSources()
    {
        if (string.IsNullOrEmpty(_discoveryRoot))
            return [];
        var discoverer = new DummyMovieDbBulkSourceDiscoverer(fileSystem, _discoveryRoot);
        return await discoverer.DiscoverBulkSources();
    }
    
    private string? _discoveryRoot = null;
}

public class DummyMovieDbBulkStoreProvider(IFileSystem fileSystem)
{
    public const string DataProviderId = "dummymoviedb";
    public const string StoreBuilderVersion = "v0";
    public const string StoreBuilderId = "innana.dummymoviedb.bulkstore."+StoreBuilderVersion;
    
    public async Task<List<DummyMovieDbBulkStore>> DiscoverBulkStores(List<DummyMovieDbBulkSource> bulkSources)
    {
        if(bulkSources.Count == 0)
            return [];
        
        var result = new List<DummyMovieDbBulkStore>();
        foreach (var bulkSource in bulkSources)
        {
            var bulkStore = await DiscoverBulkStoreForSource(bulkSource);
            if(bulkStore != null)
                result.Add(bulkStore);
        }
        return result;
    }

    protected async Task<DummyMovieDbBulkStore?> DiscoverBulkStoreForSource(DummyMovieDbBulkSource bulkSource)
    {
        if(!MayBeResponsibleForSource(bulkSource))
            return null; // Not something this class is repsonsible for
            
        //Check if path exists
        var bulkSourceDir = fileSystem.DirectoryInfo.New(bulkSource.Path);
        if(!bulkSourceDir.Exists)
            return null; // No usable source exists
            
        //Check existing source files
        var sourceTitlesFile = bulkSourceDir.File("titles.csv");
        var sourceActorsFile = bulkSourceDir.File("actors.csv");
        var sourceEpisodesFile = bulkSourceDir.File("episodes.csv");
        
        if(!sourceTitlesFile.Exists && !sourceActorsFile.Exists && !sourceEpisodesFile.Exists)
            return null; // No usable source exists
            
        //Extract bulk store that may already exist
        var storeDir = bulkSourceDir.SubDirectory(StoreBuilderId);
        if (storeDir.Exists)
        {
            var storeManifestFile = storeDir.File("manifest.json");
            if (storeManifestFile.Exists)
            {
                //TODO: Verify hashes
                return new DummyMovieDbBulkStore()
                {
                    ProviderId = DataProviderId,
                    StoreBuilderId = StoreBuilderId,
                    Name = bulkSource.Name,
                    Source = bulkSource,
                    IsBuilt = true
                };
            }
        }
        else
        {
            //Define a new unbuilt one
            return new DummyMovieDbBulkStore()
            {
                ProviderId = DataProviderId,
                StoreBuilderId = StoreBuilderId,
                Name = bulkSource.Name,
                Source = bulkSource,
                IsBuilt = false
            };
        }
        return null;
    }

    protected bool MayBeResponsibleForSource(DummyMovieDbBulkSource bulkSource)
    {
        return bulkSource.DataProviderId == DataProviderId &&
               bulkSource.DiscovererId == DummyMovieDbBulkSourceDiscoverer.DiscovererId;
    }
}