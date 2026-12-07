using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Geonorge.Download.Services.Auth
{
    public interface IBaatRoleService
    {
        /// <summary>Gets the Geonorge roles (prefixed "nd.") the user has in BAAT.</summary>
        Task<IReadOnlyList<string>> GetRolesAsync(string username, CancellationToken cancellationToken = default);
    }

    /// <summary>Thrown when BAAT is not configured, cannot be reached or does not answer successfully.</summary>
    public class BaatUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

    public class BaatRoleService(HttpClient httpClient, IConfiguration config, ILogger<BaatRoleService> logger) : IBaatRoleService
    {
        private const string GeonorgeRoleNamePrefix = "nd.";

        public async Task<IReadOnlyList<string>> GetRolesAsync(string username, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(username);

            var baseUrl = config["auth__baat__BaatAuthzApiUrl"];
            var credentials = config["auth__baat__BaatAuthzApiCredentials"];
            if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(credentials))
                throw new BaatUnavailableException("BAAT is not configured");

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl.TrimEnd('/')}/authzlist/{Uri.EscapeDataString(username)}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes(credentials)));

            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogError("BAAT role lookup returned {StatusCode}", response.StatusCode);
                    throw new BaatUnavailableException($"BAAT returned {(int)response.StatusCode}");
                }

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

                if (json.RootElement.ValueKind != JsonValueKind.Object
                    || !json.RootElement.TryGetProperty("services", out var services))
                {
                    throw new BaatUnavailableException("BAAT response is missing services");
                }

                // BAAT returns "services": false instead of an empty list when the user has no roles.
                if (services.ValueKind == JsonValueKind.False)
                    return [];

                if (services.ValueKind != JsonValueKind.Array)
                    throw new BaatUnavailableException("BAAT services must be an array or false");

                return services.EnumerateArray()
                    .Where(s => s.ValueKind == JsonValueKind.String)
                    .Select(s => s.GetString()!)
                    .Where(role => role.StartsWith(GeonorgeRoleNamePrefix, StringComparison.Ordinal))
                    .Distinct()
                    .ToList();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                logger.LogError(ex, "BAAT role lookup failed");
                throw new BaatUnavailableException("BAAT request failed", ex);
            }
        }
    }
}
