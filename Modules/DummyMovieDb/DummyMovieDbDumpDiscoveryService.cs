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
    public required string ProviderId { get; set; }
    /// <summary>
    /// The canonical id of the module/disocvery service that found this source, ie. 'innana.dummymoviedb'
    /// </summary>
    public required string DiscovererId { get; set; }
}

public class DummyMovieDbBulkSourceDiscoverer(IFileSystem fileSystem, string discoveryRoot)
{
    public const string ProviderId = "dummymoviedb";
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
                    ProviderId = "dummymoviedb",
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