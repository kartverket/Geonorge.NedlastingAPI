using Microsoft.IdentityModel.JsonWebTokens;
using System.Net.Http.Headers;

namespace Geonorge.Download.Services.Auth
{
    /// <summary>Resolves the Ansattporten pid of the calling user.</summary>
    public static class PidResolver
    {
        private const string PidHeader = "zt-pid";
        private const string AllowUnverifiedTokenPidKey = "auth:AllowUnverifiedTokenPid";

        /// <summary>
        /// Gets the pid from the <c>zt-pid</c> header set by ztoperator after validating the token.
        /// When <c>auth:AllowUnverifiedTokenPid</c> is true (local only, without ztoperator), falls back to
        /// reading the <c>pid</c> claim from the bearer token. The token is NOT verified in that case.
        /// </summary>
        public static string? GetPid(this HttpRequest request, IConfiguration config)
        {
            string? pid = request.Headers[PidHeader];
            if (!string.IsNullOrWhiteSpace(pid))
                return pid;

            if (!config.GetValue<bool>(AllowUnverifiedTokenPidKey))
                return null;

            return ReadPidClaim(request.Headers.Authorization.ToString());
        }

        internal static string? ReadPidClaim(string authorizationHeader)
        {
            if (!AuthenticationHeaderValue.TryParse(authorizationHeader, out var auth)
                || !string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(auth.Parameter))
                return null;

            try
            {
                return new JsonWebToken(auth.Parameter).TryGetPayloadValue<string>("pid", out var pid)
                    && !string.IsNullOrWhiteSpace(pid) ? pid : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
