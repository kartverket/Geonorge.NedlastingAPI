using Asp.Versioning;
using Geonorge.Download.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Geonorge.Download.Controllers.Api.V3
{
    /// <summary>
    /// Endpoints with information about the logged in GeoID user.
    /// </summary>
    [ApiController]
    [ApiVersion("3.0")]
    [ApiVersionHeader("3.0")]
    [ApiExplorerSettings(GroupName = "latest")]
    [Route("api")]
    [Route("api/v{version:apiVersion}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class UserController(ILogger<UserController> logger, ICapabilitiesService capabilitiesService) : ControllerBase
    {
        /// <summary>
        /// Gets the Geonorge roles registered in BAAT for the user identified by the GeoID token.
        /// </summary>
        /// <response code="200">The user's roles</response>
        /// <response code="401">Missing or invalid GeoID token, or the token has no preferred_username</response>
        /// <response code="503">BAAT is unavailable</response>
        [HttpGet("user/roles")]
        [Produces("application/json")]
        [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public IActionResult GetRoles()
        {
            if (User?.Identity?.IsAuthenticated == false || User == null)
                return Unauthorized();
            try
            {
                var roles = capabilitiesService.GetGeoIdRoles(Request);
                return Ok(roles);   
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not get roles");
                return StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        }
    }
}
