using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;

namespace Qadam.Tests.Infrastructure;

/// <summary>Параллель (concurrency) тесттер үшін файлдық SQLite: әр DbContext өз байланысын ашады.</summary>
public sealed class FileTestDatabase : IAsyncDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"qadam-concurrency-{Guid.NewGuid():N}.db");
    public string ConnectionString => $"Data Source={_path};Default Timeout=30";

    public ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _path, _path + "-shm", _path + "-wal" })
        {
            try { if (File.Exists(file)) File.Delete(file); } catch (IOException) { }
        }
        return ValueTask.CompletedTask;
    }
}
