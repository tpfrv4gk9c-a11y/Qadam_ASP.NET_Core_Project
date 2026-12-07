using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Qadam.Services.Common;

namespace Qadam.Infrastructure;

/// <summary>
/// Күтілетін бизнес қателерін (BusinessRule.Violation, UnauthorizedAccessException) HTTP 500-ге айналдырмай,
/// пайдаланушыға түсінікті қазақша хабарға немесе 403-ке түрлендіреді. Контроллерлер негізгі жағдайларды өздері
/// өңдейді; бұл фильтр — қорғаныш желісі.
/// </summary>
public sealed class BusinessExceptionFilter(ITempDataDictionaryFactory tempDataFactory, ILogger<BusinessExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (IsDatabaseBusy(context.Exception))
        {
            // SQLite бос емес (SQLITE_BUSY/LOCKED) — busy timeout-тан кейін де құлып босамаса, 500 емес, 503 + қайталау кеңесі.
            logger.LogWarning("Деректер базасы бос емес: {Path}", context.HttpContext.Request.Path);
            var busyData = tempDataFactory.GetTempData(context.HttpContext);
            busyData["Error"] = "Сервер қазір бос емес. Бірнеше секундтан кейін қайталап көріңіз — әрекетіңіз екі рет есептелмейді.";
            context.HttpContext.Response.Headers.RetryAfter = "2";
            context.Result = new ViewResult { ViewName = "~/Views/Home/BusinessError.cshtml", StatusCode = StatusCodes.Status503ServiceUnavailable, TempData = busyData };
            context.ExceptionHandled = true;
            return;
        }

        switch (context.Exception)
        {
            case UnauthorizedAccessException ex:
                logger.LogWarning("Рұқсатсыз әрекет: {Path} — {Message}", context.HttpContext.Request.Path, ex.Message);
                context.Result = new ForbidResult();
                context.ExceptionHandled = true;
                break;
            case InvalidOperationException ex when ex.IsBusinessRule():
                var tempData = tempDataFactory.GetTempData(context.HttpContext);
                tempData["Error"] = ex.Message;
                var referer = context.HttpContext.Request.Headers.Referer.ToString();
                var isLocal = Uri.TryCreate(referer, UriKind.Absolute, out var uri)
                              && string.Equals(uri.Authority, context.HttpContext.Request.Host.Value, StringComparison.OrdinalIgnoreCase);
                context.Result = HttpMethods.IsGet(context.HttpContext.Request.Method) || !isLocal
                    ? new ViewResult { ViewName = "~/Views/Home/BusinessError.cshtml", StatusCode = StatusCodes.Status400BadRequest, TempData = tempData }
                    : new RedirectResult(uri!.PathAndQuery);
                context.ExceptionHandled = true;
                break;
        }
    }

    public static bool IsDatabaseBusy(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 }) return true;
        return false;
    }
}
