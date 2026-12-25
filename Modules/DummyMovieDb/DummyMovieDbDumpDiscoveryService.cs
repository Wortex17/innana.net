using System.IO.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;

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
    /// <summary>
    /// The database file of this store, once built
    /// </summary>
    public string? DatabaseFilePath { get; set; }
    /// <summary>
    /// The manifest file of this store, once built
    /// </summary>
    public string? ManifestFilePath { get; set; }
}

/// <summary>
/// Describes a built bulk store and the source files it was built from.
/// Written into the store folder as the last step of building, so a store folder without one is unfinished.
/// </summary>
public record DummyMovieDbBulkStoreManifest(
    string StoreBuilderId,
    string ProviderId,
    string SourceName,
    DateTimeOffset BuiltAt,
    string DatabaseFileName,
    IReadOnlyList<DummyMovieDbBulkStoreManifest.SourceFile> SourceFiles)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <param name="Name">The file name within the bulk source folder</param>
    /// <param name="Exists">Whether the file was there when the store was built</param>
    /// <param name="Length">The length of the file in bytes, 0 if it is missing</param>
    /// <param name="QuickHash">SHA-256 of the length, the first and the last 64 KiB of the file, null if it is missing</param>
    public record SourceFile(string Name, bool Exists, long Length, string? QuickHash);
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
    public const string StoreManifestFileName = "manifest.json";
    public const string StoreDatabaseFileName = "store.db";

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

    public async Task BuildBulkStore(DummyMovieDbBulkStore bulkStore, CancellationToken cancellationToken = default)
    {
        if(bulkStore.IsBuilt)
            return;
        if(bulkStore.StoreBuilderId != StoreBuilderId)
            return;
        
        var bulkSourceDir = fileSystem.DirectoryInfo.New(bulkStore.Source.Path);
        
        //Check existing source files
        var sourceTitlesFile = bulkSourceDir.File("titles.csv");
        var sourceActorsFile = bulkSourceDir.File("actors.csv");
        var sourceEpisodesFile = bulkSourceDir.File("episodes.csv");
        
        if(!sourceTitlesFile.Exists && !sourceActorsFile.Exists && !sourceEpisodesFile.Exists)
            return; // No usable source exists

        var sourceFiles = new List<DummyMovieDbBulkStoreManifest.SourceFile>();
        foreach (var sourceFile in new[] { sourceTitlesFile, sourceActorsFile, sourceEpisodesFile })
            sourceFiles.Add(await DescribeSourceFile(sourceFile, cancellationToken));

        // Leftovers of a build that did not finish
        var storeDir = bulkSourceDir.SubDirectory(StoreBuilderId);
        if (storeDir.Exists)
            storeDir.Delete(recursive: true);
        storeDir.Create();

        // Empty for now, until the records go into it
        var databaseFile = storeDir.File(StoreDatabaseFileName);
        await using (databaseFile.Create())
        {
        }

        var manifest = new DummyMovieDbBulkStoreManifest(
            StoreBuilderId, DataProviderId, bulkStore.Source.Name, DateTimeOffset.UtcNow, StoreDatabaseFileName, sourceFiles);
        var manifestFile = storeDir.File(StoreManifestFileName);
        await using (var manifestStream = manifestFile.Create())
            await JsonSerializer.SerializeAsync(manifestStream, manifest, DummyMovieDbBulkStoreManifest.JsonOptions, cancellationToken);

        bulkStore.DatabaseFilePath = databaseFile.FullName;
        bulkStore.ManifestFilePath = manifestFile.FullName;
        bulkStore.IsBuilt = true;
    }

    private static async Task<DummyMovieDbBulkStoreManifest.SourceFile> DescribeSourceFile(IFileInfo file, CancellationToken cancellationToken)
    {
        if (!file.Exists)
            return new(file.Name, Exists: false, Length: 0, QuickHash: null);
        return new(file.Name, Exists: true, file.Length, await ComputeQuickHash(file, cancellationToken));
    }

    /// <summary>
    /// Hashes only the length, the first and the last 64 KiB of the file, so even large dumps hash fast.
    /// Good enough to notice a replaced dump; an edit in the middle of a file goes unnoticed.
    /// </summary>
    private static async Task<string> ComputeQuickHash(IFileInfo file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenRead();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(stream.Length));

        var buffer = new byte[QuickHashSampleSize];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        hash.AppendData(buffer, 0, read);
        if (stream.Length > QuickHashSampleSize)
        {
            stream.Seek(Math.Max(QuickHashSampleSize, stream.Length - QuickHashSampleSize), SeekOrigin.Begin);
            read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
            hash.AppendData(buffer, 0, read);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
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
        var storeDatabaseFile = storeDir.File(StoreDatabaseFileName);
        var storeManifestFile = storeDir.File(StoreManifestFileName);
        if (storeManifestFile.Exists && storeDatabaseFile.Exists)
        {
            //TODO: Verify hashes
            return new DummyMovieDbBulkStore()
            {
                ProviderId = DataProviderId,
                StoreBuilderId = StoreBuilderId,
                Name = bulkSource.Name,
                Source = bulkSource,
                IsBuilt = true,
                DatabaseFilePath = storeDatabaseFile.FullName,
                ManifestFilePath = storeManifestFile.FullName,
            };
        }

        //Define a new unbuilt one, also for a store folder without manifest, whose build did not finish
        return new DummyMovieDbBulkStore()
        {
            ProviderId = DataProviderId,
            StoreBuilderId = StoreBuilderId,
            Name = bulkSource.Name,
            Source = bulkSource,
            IsBuilt = false
        };
    }

    protected bool MayBeResponsibleForSource(DummyMovieDbBulkSource bulkSource)
    {
        return bulkSource.DataProviderId == DataProviderId &&
               bulkSource.DiscovererId == DummyMovieDbBulkSourceDiscoverer.DiscovererId;
    }
    
    private const int QuickHashSampleSize = 64 * 1024;
}