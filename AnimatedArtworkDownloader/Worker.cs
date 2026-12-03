using Microsoft.Extensions.Options;
using AnimatedArtworkDownloader.Configuration;
using AnimatedArtworkDownloader.Services;

namespace AnimatedArtworkDownloader;

public class Worker(
    ILogger<Worker> logger,
    LibraryScanner scanner,
    FileScanQueue scanQueue,
    CoverSyncOrchestrator coverSyncOrchestrator,
    IOptions<SyncConfig> config,
    ArtworkApiClient artworkApiClient) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Waiting for artwork API before starting library scan...");
        await artworkApiClient.WaitUntilApiIsReachableAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                logger.LogInformation("Starting library sync run...");
                var queue = scanQueue.Load(config.Value);
                if (queue == null)
                {
                    var albumsWithoutCover = scanner.ScanLibrary().ToList();
                    queue = scanQueue.Create(albumsWithoutCover, config.Value);
                    scanQueue.Save(queue, config.Value.LibraryPath);
                    logger.LogInformation("Saved a library queue with {Count} albums.", albumsWithoutCover.Count);
                }

                logger.LogInformation("Found {Count} albums missing an animated cover.", queue.Albums.Count);
                
                foreach (var album in queue.Albums)
                {
                    logger.LogDebug("Needs Cover: {Artist} - {Album} ({Path}), missing {Variants}", album.ArtistName, album.AlbumName, album.Path, string.Join(", ", album.MissingVariants));
                }

                await coverSyncOrchestrator.ProcessMissingCoversAsync(
                    queue.Albums,
                    stoppingToken,
                    queue.NextAlbumIndex,
                    processedCount =>
                    {
                        queue.NextAlbumIndex = processedCount;
                        scanQueue.Save(queue, config.Value.LibraryPath);
                        return Task.CompletedTask;
                    });

                scanQueue.Delete(config.Value.LibraryPath);
                logger.LogInformation("Completed library queue and removed its checkpoint.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "An error occurred during the sync run.");
            }

            var intervalMinutes = config.Value.RescanIntervalMinutes;

            if (intervalMinutes <= 0)
            {
                logger.LogInformation("Periodic rescanning is disabled (RescanIntervalMinutes <= 0). Stopping...");
                break;
            }
            else
            {
                logger.LogInformation("Sleeping for {IntervalMinutes} minutes until the next scan...", intervalMinutes);
                await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken);
            }
        }
    }
}
