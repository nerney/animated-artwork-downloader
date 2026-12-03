namespace AnimatedArtworkDownloader.Models;

public sealed class ScanQueueSnapshot
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset CreatedAtUtc { get; init; }
    public string LibraryPath { get; init; } = string.Empty;
    public ArtworkVariant ArtworkVariants { get; init; }
    public string OutputFileName { get; init; } = string.Empty;
    public string TallOutputFileName { get; init; } = string.Empty;
    public List<AlbumDirectory> Albums { get; init; } = [];
    public int NextAlbumIndex { get; set; }
}
