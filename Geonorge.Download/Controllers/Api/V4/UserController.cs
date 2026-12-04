using Asp.Versioning;
using Geonorge.Download.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;

namespace Geonorge.Download.Controllers.Api.V4
{
    /// <summary>
    /// Endpoints with information about the logged in Ansattporten user.
    /// </summary>
    [ApiController]
    [ApiVersion("4.0")]
    [ApiVersionHeader("4.0")]
    [Route("api/v{version:apiVersion}/user")]
    [EnableCors("AllowKartkatalog_2")]
    [AllowAnonymous]
    public class UserController(ILogger<UserController> logger, IOpaClient opaClient) : ControllerBase
    {
        /// <summary>
        /// Gets the actions the user may perform per represented organisation and sub resource in Altinn.
        /// Requires the Ansattporten access token as bearer token.
        /// </summary>
        /// <response code="200">Allowed actions per organisation number and sub resource (omitted when nothing is allowed)</response>
        /// <response code="401">Missing or invalid access token</response>
        /// <response code="503">Authorization service unavailable</response>
        [HttpGet("permissions")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(Dictionary<string, Dictionary<string, List<string>>>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> GetPermissions(CancellationToken cancellationToken)
        {
            if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization.ToString(), out var auth)
                || !string.Equals(auth.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(auth.Parameter))
            {
                return Unauthorized();
            }

            try
            {
                var permissions = await opaClient.GetPermissionsAsync(auth.Parameter, cancellationToken);
                return permissions.ValidToken ? Ok(permissions.Organizations) : Unauthorized();
            }
            catch (OpaUnavailableException ex)
            {
                logger.LogError(ex, "Could not get permissions from OPA");
                return StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        }
    }
}
