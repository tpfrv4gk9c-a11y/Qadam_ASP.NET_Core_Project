using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Qadam.Data;
using Qadam.Models.Analytics;
using Qadam.Services.Interfaces;

namespace Qadam.Services.Implementations;

public sealed class AnalyticsService(ApplicationDbContext db) : IAnalyticsService
{
    public async Task<bool> StageAsync(string eventKey, string userId, string eventType, string sourceType, string sourceId, object? metadata = null, CancellationToken cancellationToken = default)
    {
        if (db.AnalyticsEvents.Local.Any(x => x.EventKey == eventKey)) return false;
        if (await db.AnalyticsEvents.AnyAsync(x => x.EventKey == eventKey, cancellationToken)) return false;
        db.AnalyticsEvents.Add(new AnalyticsEvent
        {
            EventKey = eventKey,
            UserId = userId,
            EventType = eventType,
            SourceType = sourceType,
            SourceId = sourceId,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            OccurredAt = DateTime.UtcNow
        });
        return true;
    }

    public async Task RecordAsync(string eventKey, string userId, string eventType, string sourceType, string sourceId, object? metadata = null, CancellationToken cancellationToken = default)
    {
        if (!await StageAsync(eventKey, userId, eventType, sourceType, sourceId, metadata, cancellationToken)) return;
        var entity = db.AnalyticsEvents.Local.Single(x => x.EventKey == eventKey);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException)
        {
            db.Entry(entity).State = EntityState.Detached;
            if (!await db.AnalyticsEvents.AnyAsync(x => x.EventKey == eventKey, cancellationToken)) throw;
        }
    }
}
