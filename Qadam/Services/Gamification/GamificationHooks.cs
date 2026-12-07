namespace Qadam.Services.Gamification;

/// <summary>
/// Жетістіктер — XP ledger мен оқу деректерінен туындайтын (derived) күй. Оларды бағалау негізгі оқу транзакциясы
/// commit болғаннан кейін орындалады; сәтсіз болса оқу әрекеті жоғалмайды, ал келесі бағалау (студент беті,
/// reconciliation) жетпей қалғанын idempotent түрде толтырады.
/// </summary>
public static class GamificationHooks
{
    public static async Task EvaluateQuietlyAsync(IAchievementService achievements, string studentId, CancellationToken cancellationToken)
    {
        try { await achievements.EvaluateAsync(studentId, cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Trace.TraceWarning($"Achievement evaluation failed for {studentId}: {ex.Message}");
        }
    }
}
