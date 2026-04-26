using System.Net;
using Xunit;

namespace Modules.SampleShipments.Integration.Tests.Shared;

/// <summary>
/// Static helpers for asserting HTTP status codes with descriptive failure messages.
/// Includes the response body in the failure message.
/// </summary>
internal static class HttpAssert
{
    public static Task IsOkAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.OK, response);

    public static Task IsCreatedAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.Created, response);

    public static Task IsNoContentAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.NoContent, response);

    public static Task IsBadRequestAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.BadRequest, response);

    public static Task IsNotFoundAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.NotFound, response);

    public static Task IsConflictAsync(HttpResponseMessage response)
        => AssertStatusAsync(HttpStatusCode.Conflict, response);

    private static async Task AssertStatusAsync(HttpStatusCode expected, HttpResponseMessage response)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail(
                $"Expected {(int)expected} {expected}, got {(int)response.StatusCode} {response.StatusCode}.\n" +
                $"Response: {body}");
        }
    }
}
