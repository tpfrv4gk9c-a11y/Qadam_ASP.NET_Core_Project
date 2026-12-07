namespace Qadam.Services.Interfaces;

public interface IAnalyticsService
{
    /// <summary>
    /// Оқиғаны DbContext-ке қосады, бірақ сақтамайды. Негізгі оқу әрекетімен бір SaveChanges ішінде
    /// commit болуы үшін қолданылады. EventKey бұрын бар болса, false қайтарады (идемпотентті).
    /// </summary>
    Task<bool> StageAsync(string eventKey, string userId, string eventType, string sourceType, string sourceId, object? metadata = null, CancellationToken cancellationToken = default);

    /// <summary>Жеке (audit) оқиғаны бірден сақтайды. EventKey қайталанса, ештеңе жазбайды.</summary>
    Task RecordAsync(string eventKey, string userId, string eventType, string sourceType, string sourceId, object? metadata = null, CancellationToken cancellationToken = default);
}
