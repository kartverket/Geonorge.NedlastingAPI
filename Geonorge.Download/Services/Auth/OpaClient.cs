using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Geonorge.Download.Services.Auth
{
    /// <param name="ValidToken">Token is active, issued for this API and from an allowed client (otherwise respond 401).</param>
    /// <param name="CanOrder">The Altinn PDP permits the user to download for at least one organisation (otherwise respond 403).</param>
    /// <param name="RoleSufficient">Every required entry has no role or lists the download role.</param>
    /// <param name="Pid">Subject of the token (null if token is invalid).</param>
    public record OpaDecision(
        [property: JsonPropertyName("valid_token")] bool ValidToken,
        [property: JsonPropertyName("can_order")] bool CanOrder,
        [property: JsonPropertyName("role_sufficient")] bool RoleSufficient,
        [property: JsonPropertyName("pid")] string? Pid)
    {
        /// <summary>Indicates whether the token is valid and the user is permitted to order.</summary>
        public bool Allowed => ValidToken && CanOrder && RoleSufficient && Pid != null;
    }


    public record OpaCheckResult(
        [property: JsonPropertyName("valid_token")] bool ValidToken,
        [property: JsonPropertyName("can_order")] bool CanOrder
    );

    public record OpaAllowResult(
        [property: JsonPropertyName("result")] bool Result
    );


    /// <param name="Organizations">Allowed actions per organisation number and sub resource.</param>
    public record OpaPermissions(
        [property: JsonPropertyName("valid_token")] bool ValidToken,
        [property: JsonPropertyName("pid")] string? Pid,
        [property: JsonPropertyName("organizations")] Dictionary<string, Dictionary<string, List<string>>> Organizations);

    public interface IOpaClient
    {
        /// <summary>Evaluates data.download.decision for the token and the roles required by the order.</summary>
        Task<OpaDecision> GetDecisionAsync(string token, IReadOnlyDictionary<string, List<string>>? requiredRoles, CancellationToken cancellationToken = default);

        /// <summary>Evaluates data.download.permissions: what the token's user may do per organisation and sub resource.</summary>
        Task<OpaPermissions> GetPermissionsAsync(string token, CancellationToken cancellationToken = default);


        /// <summary>Evaluates data.download.check for the token, endpoint, and input dataset keys.
        /// The data represent the policies as defined in yaat.
        /// </summary>
        /// <param name="token">The token to evaluate.</param>
        /// <param name="endpoint">The endpoint being accessed. Should match a rego file rule.</param>
        /// <param name="inputDatasetKeys">The dataset keys to check against the policies.</param>
        Task<OpaAllowResult> CheckPolicyAsync(string token, string endpoint, List<string> inputDatasetKeys, CancellationToken cancellationToken = default);
    }

    /// <summary>Thrown when OPA cannot be reached or does not answer successfully.</summary>
    public class OpaUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

    public class OpaClient(HttpClient httpClient, IConfiguration config, ILogger<OpaClient> logger) : IOpaClient
    {
        private const string PolicyPackage = "download";

        private readonly string _baseUrl = (config["OPA_URL"] ?? "http://localhost:3010").TrimEnd('/');
        private readonly string opaEnv = config["OPA_ENV"] ?? "dev";

        public async Task<OpaDecision> GetDecisionAsync(string token, IReadOnlyDictionary<string, List<string>>? requiredRoles, CancellationToken cancellationToken = default) =>
            await QueryAsync<OpaDecision>("decision", new { token, requiredRoles = requiredRoles?.ToDictionary(kv => kv.Key, kv => new { role = kv.Value }) }, cancellationToken)
            ?? throw new OpaUnavailableException("OPA returned no decision");

        public async Task<OpaPermissions> GetPermissionsAsync(string token, CancellationToken cancellationToken = default) =>
            await QueryAsync<OpaPermissions>("permissions", new { token }, cancellationToken)
            ?? throw new OpaUnavailableException("OPA returned no permissions");


        /// <summary>Checks if the token is valid for the given policy and input dataset keys.</summary>
        public async Task<OpaAllowResult> CheckPolicyAsync(string authorization, string endpoint, List<string> inputDatasetKeys, CancellationToken cancellationToken = default)
        {
            var body = new
            {
                input = new
                {
                    authorization = authorization.StartsWith("Bearer ") ? authorization : "Bearer " + authorization,
                    list_id = inputDatasetKeys[0],
                    env = opaEnv
                }
            };

            logger.LogInformation("body to be sent to OPA: {@Body}", body);
            using var response = await httpClient.PostAsync(
                    $"{_baseUrl}/v1/data/{endpoint}", JsonContent.Create(body), cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("OPA endpoint {Endpoint} returned {StatusCode}", endpoint, response.StatusCode);
                throw new OpaUnavailableException($"OPA endpoint {endpoint} returned {(int)response.StatusCode}");
            }
            logger.LogInformation("OPA response received: {@Response}", response);
            var result = await response.Content.ReadFromJsonAsync<OpaAllowResult>(cancellationToken);
            logger.LogInformation("OPA check result parsed: {@Result}", result);

            return new OpaAllowResult(result?.Result ?? false);
        }
        private async Task<T?> QueryAsync<T>(string rule, object input, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await httpClient.PostAsync(
                    $"{_baseUrl}/v1/data/{PolicyPackage}/{rule}", JsonContent.Create(new { input }), cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogError("OPA rule {Rule} returned {StatusCode}", rule, response.StatusCode);
                    throw new OpaUnavailableException($"OPA returned {(int)response.StatusCode}");
                }

                var result = await response.Content.ReadFromJsonAsync<OpaResult<T>>(cancellationToken);
                return result is null ? default : result.Result;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                logger.LogError(ex, "OPA request for rule {Rule} failed", rule);
                throw new OpaUnavailableException("OPA request failed", ex);
            }
        }

        private sealed record OpaResult<T>([property: JsonPropertyName("result")] T? Result);
    }
}
