namespace Qadam.Services.Common;

public static class UrlSafety
{
    /// <summary>Тек абсолютті http/https сілтемелерге рұқсат береді (javascript:, data:, file: т.б. бөгеледі).</summary>
    public static bool IsSafeHttpUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
