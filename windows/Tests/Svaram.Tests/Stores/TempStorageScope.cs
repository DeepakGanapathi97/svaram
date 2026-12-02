using Microsoft.Extensions.Time.Testing;
using Svaram.Stores;

namespace Svaram.Tests.Stores;

/// <summary>Creates an isolated temporary storage directory and fake clock for store tests.</summary>
internal sealed class TempStorageScope : IDisposable
{
    public TempStorageScope(DateTimeOffset? initialUtcTime = null)
    {
        RootDirectory = Path.Combine(
            Path.GetTempPath(),
            "svaram_win_tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(RootDirectory);
        Paths = new StoragePaths(RootDirectory);
        Time = new FakeTimeProvider(initialUtcTime ?? new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    }

    public string RootDirectory { get; }

    public StoragePaths Paths { get; }

    public FakeTimeProvider Time { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootDirectory))
            {
                Directory.Delete(RootDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort temp cleanup.
        }
    }
}
