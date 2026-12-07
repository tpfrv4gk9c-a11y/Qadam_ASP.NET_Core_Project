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
}
