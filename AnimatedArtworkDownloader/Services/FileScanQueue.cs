using System.Text.Json;
using System.Text.Json.Serialization;
using AnimatedArtworkDownloader.Configuration;
using AnimatedArtworkDownloader.Models;

namespace AnimatedArtworkDownloader.Services;

public sealed class FileScanQueue(ILogger<FileScanQueue> logger)
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private const int CurrentSchemaVersion = 1;
    private const string QueueFileName = "library-queue.json";

    public ScanQueueSnapshot? Load(SyncConfig config)
    {
        var path = GetQueueFilePath(config.LibraryPath);
        if (!File.Exists(path))
        {
            return null;
        }

        ScanQueueSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<ScanQueueSnapshot>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read saved library queue. A fresh scan will be started.");
            DeleteQueueFile(path);
            return null;
        }

        if (snapshot == null || !IsCompatible(snapshot, config))
        {
            logger.LogInformation("Saved library queue is expired or incompatible with the current configuration. Starting a fresh scan.");
            DeleteQueueFile(path);
            return null;
        }

        logger.LogInformation(
            "Resuming saved library queue at album {Next}/{Total}, created {CreatedAtUtc}.",
            snapshot.NextAlbumIndex + 1,
            snapshot.Albums.Count,
            snapshot.CreatedAtUtc);
        return snapshot;
    }

    public ScanQueueSnapshot Create(IEnumerable<AlbumDirectory> albums, SyncConfig config)
    {
        return new ScanQueueSnapshot
        {
            SchemaVersion = CurrentSchemaVersion,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            LibraryPath = Path.GetFullPath(string.IsNullOrWhiteSpace(config.LibraryPath) ? AppContext.BaseDirectory : config.LibraryPath),
            ArtworkVariants = config.ArtworkVariants,
            OutputFileName = config.OutputFileName,
            TallOutputFileName = config.TallOutputFileName,
            Albums = albums.ToList()
        };
    }

    public void Save(ScanQueueSnapshot snapshot, string libraryPath)
    {
        var path = GetQueueFilePath(libraryPath);
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        var temporaryPath = path + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(snapshot, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public void Delete(string libraryPath)
    {
        DeleteQueueFile(GetQueueFilePath(libraryPath));
    }

    private bool IsCompatible(ScanQueueSnapshot snapshot, SyncConfig config)
    {
        var age = DateTimeOffset.UtcNow - snapshot.CreatedAtUtc;
        if (snapshot.SchemaVersion != CurrentSchemaVersion
            || snapshot.CreatedAtUtc == default
            || age < TimeSpan.FromMinutes(-5)
            || age > MaxAge
            || snapshot.NextAlbumIndex < 0
            || snapshot.Albums == null
            || snapshot.Albums.Count == 0
            || snapshot.NextAlbumIndex >= snapshot.Albums.Count)
        {
            return false;
        }

        try
        {
            var configuredLibraryPath = string.IsNullOrWhiteSpace(config.LibraryPath) ? AppContext.BaseDirectory : config.LibraryPath;
            return PathsEqual(snapshot.LibraryPath, configuredLibraryPath)
                   && snapshot.ArtworkVariants == config.ArtworkVariants
                   && string.Equals(snapshot.OutputFileName, config.OutputFileName, StringComparison.OrdinalIgnoreCase)
                   && string.Equals(snapshot.TallOutputFileName, config.TallOutputFileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not validate saved library queue paths.");
            return false;
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        var normalizedLeft = Path.TrimEndingDirectorySeparator(Path.GetFullPath(left));
        var normalizedRight = Path.TrimEndingDirectorySeparator(Path.GetFullPath(right));
        return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetQueueFilePath(string libraryPath)
    {
        var basePath = string.IsNullOrWhiteSpace(libraryPath) ? AppContext.BaseDirectory : libraryPath;
        return Path.Combine(basePath, ".animatedartworkdownloader", QueueFileName);
    }

    private void DeleteQueueFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Could not delete saved library queue at {Path}.", path);
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogWarning(ex, "Could not delete saved library queue at {Path}.", path);
        }
    }
}
