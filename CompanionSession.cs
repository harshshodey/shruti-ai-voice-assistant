using System;
using System.Net.Http;

// Per-launch local authentication, separate from external provider credentials.
// It is passed in process environments only and must never be logged.
internal static class CompanionSession {
    internal static void Authenticate(HttpRequestMessage request) {
        string value=Environment.GetEnvironmentVariable("SHRUTI_SESSION_TOKEN");
        if(!string.IsNullOrWhiteSpace(value))request.Headers.Add("X-Shruti-Session",value);
    }
    internal static void Authenticate(HttpClient client) {
        string value=Environment.GetEnvironmentVariable("SHRUTI_SESSION_TOKEN");
        if(!string.IsNullOrWhiteSpace(value))client.DefaultRequestHeaders.Add("X-Shruti-Session",value);
    }
}
