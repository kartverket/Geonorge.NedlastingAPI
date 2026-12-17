using Geonorge.Download.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using System.Text;

namespace Geonorge.Download.Tests.Services
{
    public class PidResolverTest
    {
        private static readonly string Token =
            $"{B64("{\"alg\":\"RS256\"}")}.{B64("{\"pid\":\"15819099887\"}")}.c2ln";

        private static string B64(string json) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(json));

        private static IConfiguration Config(bool allowFallback) => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["auth:AllowUnverifiedTokenPid"] = allowFallback.ToString() })
            .Build();

        private static HttpRequest Request(string? ztPid = null, string? authorization = null)
        {
            var ctx = new DefaultHttpContext();
            if (ztPid != null) ctx.Request.Headers["zt-pid"] = ztPid;
            if (authorization != null) ctx.Request.Headers.Authorization = authorization;
            return ctx.Request;
        }

        [Fact]
        public void PrefersZtPidHeader() =>
            Assert.Equal("header-pid", Request("header-pid", $"Bearer {Token}").GetPid(Config(true)));

        [Fact]
        public void IgnoresTokenWhenFallbackDisabled() =>
            Assert.Null(Request(authorization: $"Bearer {Token}").GetPid(Config(false)));

        [Fact]
        public void ReadsPidFromTokenWhenFallbackEnabled() =>
            Assert.Equal("15819099887", Request(authorization: $"Bearer {Token}").GetPid(Config(true)));

        [Theory]
        [InlineData(null)]
        [InlineData("Bearer not-a-jwt")]
        [InlineData("Basic abc")]
        public void ReturnsNullForMissingOrInvalidToken(string? authorization) =>
            Assert.Null(Request(authorization: authorization).GetPid(Config(true)));
    }
}
