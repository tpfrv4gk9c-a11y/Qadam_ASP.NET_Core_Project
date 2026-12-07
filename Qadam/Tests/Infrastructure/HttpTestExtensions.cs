using System.Net;
using System.Text.RegularExpressions;

namespace Qadam.Tests.Infrastructure;

/// <summary>Нақты браузер сияқты: бетті ашып, anti-forgery token алып, форманы жібереді.</summary>
public static partial class HttpTestExtensions
{
    public static async Task<string> GetTokenAsync(this HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryRegex().Match(html);
        Assert.True(match.Success, $"{path} бетінде anti-forgery token табылмады.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>tokenPage бетінен token алып, action-ға форма жібереді.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string tokenPage, string action, IDictionary<string, string> fields)
    {
        var token = await client.GetTokenAsync(tokenPage);
        var data = new List<KeyValuePair<string, string>>(fields) { new("__RequestVerificationToken", token) };
        return await client.PostAsync(action, new FormUrlEncodedContent(data));
    }

    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string tokenPage, string action, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var token = await client.GetTokenAsync(tokenPage);
        var data = new List<KeyValuePair<string, string>>(fields) { new("__RequestVerificationToken", token) };
        return await client.PostAsync(action, new FormUrlEncodedContent(data));
    }

    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = TestUsers.Password)
    {
        var response = await client.PostFormAsync("/Account/Login", "/Account/Login", new Dictionary<string, string> { ["Email"] = email, ["Password"] = password });
        return response;
    }

    public static async Task LoginOrFailAsync(this HttpClient client, string email, string password = TestUsers.Password)
    {
        var response = await client.LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public static async Task LogoutAsync(this HttpClient client)
    {
        var response = await client.PostFormAsync("/Profile", "/Account/Logout", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public static string? Location(this HttpResponseMessage response) => response.Headers.Location?.OriginalString;

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();
}
