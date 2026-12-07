using Geonorge.NedlastingApi.V3;
using Geonorge.Download.Models;
using System.Security.Claims;

namespace Geonorge.Download.Services.Interfaces
{
    public interface ICapabilitiesService
    {
        CapabilitiesType GetCapabilities(HttpRequest request, string metadataUuid);
        Dataset GetDataset(string metadataUuid);
        List<ProjectionType> GetProjections(string metadataUuid);
        List<AreaType> GetAreas(string metadataUuid, ClaimsPrincipal principal);

    
        CanOrderResult GeoIdRolesSufficient(HttpRequest request, string metadataUuid);

        List<string> GetGeoIdRoles(HttpRequest request);

        List<AreaType> GetAllAreas(string metadataUuid);
        List<FormatType> GetFormats(string metadataUuid);

        /// <summary>Asks OPA whether the token's user may order the dataset.</summary>
        Task<CanOrderResult> CanOrderAsync(string metadataUuid, string? token, CancellationToken cancellationToken = default);
        void SaveClipperFile(Guid id, string url, bool valid, string message);
    }

    public enum CanOrderResult
    {
        Allowed,
        NotFound,
        Unauthorized,
        Forbidden
    }
}
