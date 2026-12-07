using Qadam.Services.Common;

namespace Qadam.Tests.Infrastructure;

public static class BusinessAssert
{
    /// <summary>Сервис күтілетін бизнес-ереже қатесін (белгіленген InvalidOperationException) лақтырғанын тексереді.</summary>
    public static async Task<InvalidOperationException> AssertBusinessRuleAsync(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(action);
        Assert.True(exception.IsBusinessRule(), $"Business-rule белгісі жоқ: {exception.Message}");
        return exception;
    }
}
