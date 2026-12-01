using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Cors;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Geonorge.Download.Services.Interfaces;
using Geonorge.Download.Services.Auth;

namespace Geonorge.Download.Controllers.Api.V4
{
    /// <summary>
    /// For downloading files related to orders. Endpoints to download bundles of files or individual files associated with an order, as well as validate user authentication.
    /// Both open and restricted datasets are handled, ensuring that appropriate access controls are enforced based on user authentication status.
    /// </summary>
    [ApiController]
    [ApiVersion("4.0")]
    [ApiVersionHeader("4.0")]
    [Route("api/v{version:apiVersion}/orders")]
    [EnableCors("AllowKartkatalog")]
    [AllowAnonymous]
    public class DownloadController(IConfiguration config, IDownloadService downloadService, IOrderService orderService, IHMACService hmacService, IOpaClient opaClient) : ControllerBase
    {

        /// <summary>
        /// Get file to download for order
        /// </summary>
        /// <param name="orderUuid">The reference number returned from the order</param>
        /// <param name="fileId">The fileId to download from order</param>
        [HttpGet("{orderUuid}/{fileId}")]
        //[Produces("application/octet-stream")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/octet-stream")]
        [ProducesResponseType(StatusCodes.Status302Found)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/json", "application/xml")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/json", "application/xml")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/json", "application/xml")]
        public async Task<IActionResult> GetFile([FromRoute] string orderUuid, [FromRoute] string fileId)
        {
            if (!IsValidUuid(orderUuid))
                return BadRequest("orderUuid is not a valid uuid.");

            if (!IsValidUuid(fileId))
                return BadRequest("fileId is not a valid uuid.");

            var order = orderService.Find(orderUuid);
            if (order == null)
                return NotFound();

            if (order.ContainsRestrictedDatasets())
                return Forbid();

            var item = order.GetItemWithFileId(fileId);

            if (item == null || !item.IsReadyForDownload() || item.DownloadUrl == null)
                return NotFound();

            if (item.AccessConstraint.IsRestricted())
                return Forbid();

            var downloadUrl = item.DownloadUrl.Replace("http://", "https://");
            return Redirect(downloadUrl);

        }

        /// <summary>
        /// Get file to download for order
        /// </summary>
        /// <param name="orderUuid">The reference number returned from the order</param>
        /// <param name="fileId">The fileId to download from order</param>
        [HttpGet("restricted/{orderUuid}/{fileId}")]
        //[Produces("application/octet-stream")]
        [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "application/octet-stream")]
        [ProducesResponseType(StatusCodes.Status302Found)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/json", "application/xml")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/json", "application/xml")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/json", "application/xml")]
        public async Task<IActionResult> GetRestrictedFile([FromRoute] string orderUuid, [FromRoute] string fileId)
        {
            string? ztPid = Request.Headers["zt-pid"];
            if (string.IsNullOrWhiteSpace(ztPid))
                return Unauthorized();
            string? authHeader = Request.Headers["Authorization"];
            if (string.IsNullOrWhiteSpace(authHeader))
                return Unauthorized();

            string token = authHeader.StartsWith("Bearer ") ? authHeader.Substring("Bearer ".Length) : authHeader;


            if (!IsValidUuid(orderUuid))
                return BadRequest("orderUuid is not a valid uuid.");

            if (!IsValidUuid(fileId))
                return BadRequest("fileId is not a valid uuid.");

            var order = orderService.Find(orderUuid);
            if (order == null)
                return NotFound();

            var ownershipVerificationStatus = hmacService.Verify(order.username, ztPid);
            if (order.ContainsRestrictedDatasets() && !ownershipVerificationStatus)
                return Forbid();

            var item = order.GetItemWithFileId(fileId);

            if (item == null || !item.IsReadyForDownload() || item.DownloadUrl == null)
                return NotFound();


            var requiredRoles = item.AccessConstraint.RequiredRoles;
            var opaDecision = await opaClient.GetDecisionAsync(token, new Dictionary<string, List<string>> { { fileId, requiredRoles } });
            if (!opaDecision.Allowed)
                return Forbid();

            var downloadUrl = item.DownloadUrl.Replace("http://", "https://");

            await downloadService.StreamRemoteFileToResponseAsync(HttpContext, downloadUrl);

            return new EmptyResult(); 
        }


        internal static bool IsValidUuid(string input)
        {
            Guid result;
            return Guid.TryParse(input, out result);
        }
    }
}
