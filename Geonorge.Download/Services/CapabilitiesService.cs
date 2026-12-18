using Geonorge.Download.Models;
using Geonorge.Download.Services.Auth;
using Geonorge.Download.Services.Interfaces;
using Geonorge.NedlastingApi.V3;
using System.Security.Claims;

namespace Geonorge.Download.Services
{
    public class CapabilitiesService(ILogger<CapabilitiesService> logger, IConfiguration config, DownloadContext dbContext, IRegisterFetcher registerFetcher, IEiendomService eiendomService, IOpaClient opaClient, IYaatPolicyService yaatPolicyService) : ICapabilitiesService
    {

        public CapabilitiesType GetCapabilities(HttpRequest request, string metadataUuid)
        {
            var dataset = GetDataset(metadataUuid);

            if (dataset == null) return null;

            return new CapabilitiesType
            {
                supportsAreaSelection = dataset.SupportsAreaSelection.GetValueOrDefault(),
                supportsFormatSelection = dataset.SupportsFormatSelection.GetValueOrDefault(),
                supportsPolygonSelection = dataset.SupportsPolygonSelection.GetValueOrDefault(),
                supportsProjectionSelection = dataset.SupportsProjectionSelection.GetValueOrDefault(),
                maxArea = dataset.MaxArea,
                supportsDownloadBundling = IsBundlingEnabled(),
                mapSelectionLayer = dataset.MapSelectionLayer,
                accessConstraintRequiredRole = dataset.AccessConstraintRequiredRole,
                distributedBy = config["DistributedBy"],
                _links = new LinkCreator().CreateCapabilityLinks(config, request, metadataUuid,
                    isRestricted: !string.IsNullOrWhiteSpace(dataset.AccessConstraint) || !string.IsNullOrWhiteSpace(dataset.AccessConstraintRequiredRole)).ToArray()
            };
        }

        private bool IsBundlingEnabled()
        {
            string configValue = config["BundlingEnabled"];
            if (!bool.TryParse(configValue, out bool result))
                logger.LogWarning("Invalid configuration variable [BundlingEnabled]. Unable to parse boolean from value [" + configValue + "]");
            return result;
        }

        public Dataset GetDataset(string metadataUuid)
        {
            return dbContext.Capabilities.FirstOrDefault(x => x.MetadataUuid == metadataUuid);
        }

        public List<ProjectionType> GetProjections(string metadataUuid)
        {
            var files = dbContext.FileList
                .Where(p => p.Dataset.MetadataUuid == metadataUuid)
                .Select(p => new { p.Projection, p.Format })
                .Distinct()
                .ToList();

            var projections = files
                .GroupBy(f => f.Projection)
                .Select(g =>
                {
                    var projInfo = registerFetcher.GetProjection(g.Key);
                    return new ProjectionType
                    {
                        code = g.Key,
                        codespace = projInfo.codespace,
                        name = projInfo.name,
                        formats = g
                            .Select(f => f.Format)
                            .Distinct()
                            .Select(format => new FormatType { name = format })
                            .ToArray()
                    };
                })
                .ToList();


            if (projections.Count == 0 && metadataUuid == "b49478fd-038e-4c2c-ae28-dda1958a8048")
            {
                //Todo get default projections
                projections = GetProjections("595e47d9-d201-479c-a77d-cbc1f573a76b");
            }

            return projections;
        }


        public List<AreaType> GetAreas(string metadataUuid, ClaimsPrincipal principal)
        {
            string? limitMunicipalityCode = "";

            var areasQuery = GetAreaFiles(dbContext.FileList.Where(p => p.Dataset.MetadataUuid == metadataUuid));

            var dataset = (from d in dbContext.FileList
                           where d.Dataset.MetadataUuid == metadataUuid
                           select d.Dataset).FirstOrDefault();

            if (dataset != null && !string.IsNullOrEmpty(dataset.AccessConstraintRequiredRole)
                && (dataset.AccessConstraintRequiredRole.Contains(AuthConfig.DatasetOnlyOwnMunicipalityRole)
                || dataset.AccessConstraintRequiredRole.Contains(AuthConfig.DatasetAgriculturalPartyRole)))
            {

                if (principal == null)
                    throw new UnauthorizedAccessException("Bruker har ikke tilgang");

                if (dataset.AccessConstraintRequiredRole.Contains(AuthConfig.DatasetAgriculturalPartyRole) &&
                    principal.IsInRole(AuthConfig.DatasetAgriculturalPartyRole))
                {

                    List<Eiendom> eiendoms = eiendomService.GetEiendoms(principal);

                    if (eiendoms == null)
                        eiendoms = new List<Eiendom>();

                    return GetAreasEiendoms(eiendoms, metadataUuid);



                }
                else if (dataset.AccessConstraintRequiredRole.Contains(AuthConfig.DatasetOnlyOwnMunicipalityRole) &&
                    principal.IsInRole(AuthConfig.DatasetOnlyOwnMunicipalityRole))
                {
                    limitMunicipalityCode = principal.MunicipalityCode();
                    if (!string.IsNullOrEmpty(limitMunicipalityCode))
                    {
                        areasQuery = GetAreaFiles(dbContext.FileList.Where(p => p.Dataset.MetadataUuid == metadataUuid
                            && p.Division == "kommune" && p.DivisionKey == limitMunicipalityCode));
                    }
                }
            }

            var areas = CreateAreasWithProjectionsAndFormats(areasQuery);

            if (areas.Count == 0 && metadataUuid == "b49478fd-038e-4c2c-ae28-dda1958a8048")
            {
                //Todo handle only clipping
                areas = new List<AreaType> { new AreaType { code = "", name = "" } };
            }

            return areas;
        }

        public List<string> GetGeoIdRoles(HttpRequest request)
        {
            var principal = request.HttpContext.User;

            if (principal?.Identity?.IsAuthenticated == false || principal == null)
                return new List<string>();

            return principal.Claims
                .Where(c => c.Type == ClaimTypes.Role)
                .Select(c => c.Value)
                .ToList();
        }

        public CanOrderResult GeoIdRolesSufficient(HttpRequest request, string metadataUuid)
        {
            var dataset = GetDataset(metadataUuid);

            if (dataset == null)
                return CanOrderResult.NotFound;

            var datasetRequiredRolesList = dataset.AccessConstraintRequiredRole?.Split(",", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList() ?? new List<string>();

            if (datasetRequiredRolesList.Count == 0)
            {
                logger.LogInformation("No specific roles required for dataset.");
                return CanOrderResult.Allowed;
            }

            var principal = request.HttpContext.User;

            if (principal?.Identity?.IsAuthenticated == false || principal == null)
                return CanOrderResult.Unauthorized;

            var userRolesFromClaims = GetGeoIdRoles(request);

            var roleSufficient = datasetRequiredRolesList.Any(userRolesFromClaims.Contains);

            if (roleSufficient)
            {
                return CanOrderResult.Allowed;
            }

            return CanOrderResult.Forbidden;
        }

        public List<AreaType> GetAllAreas(string metadataUuid)
        {
            var areasQuery = GetAreaFiles(dbContext.FileList.Where(p => p.Dataset.MetadataUuid == metadataUuid));

            return CreateAreasWithProjectionsAndFormats(areasQuery);
        }

        public async Task<CanOrderResult> CanOrderAsync(string metadataUuid, string? token, CancellationToken cancellationToken = default)
        {
            var dataset = GetDataset(metadataUuid);
            if (dataset == null)
                return CanOrderResult.NotFound;

            try
            {
                var metadataPolicy = yaatPolicyService.GetMetadataPolicy(metadataUuid);

                if (metadataPolicy.Policies != null && metadataPolicy.Policies.Count > 0)
                {
                    if (string.IsNullOrWhiteSpace(token))
                        return CanOrderResult.Unauthorized;
                    foreach (var p in metadataPolicy.Policies)
                    {
                        var checkResult = await opaClient.CheckPolicyAsync(token, p.Endpoint, p.DataLists, cancellationToken);
                        if (!checkResult.Result)
                            return CanOrderResult.Forbidden;
                    }
                }
                else
                {
                    if(dataset.AccessConstraintRequiredRole != null || dataset.AccessConstraintRequiredRole != "")
                    {
                        return CanOrderResult.Forbidden;
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error while checking metadata policy for metadata UUID: {MetadataUuid}", metadataUuid);
                return CanOrderResult.Forbidden;
            }

            return CanOrderResult.Allowed;
        }

        private sealed record AreaFile(string? Division, string? DivisionKey, string? Projection, string? Format);

        private static List<AreaFile> GetAreaFiles(IQueryable<Models.File> files)
        {
            return files
                .Select(p => new { p.Division, p.DivisionKey, p.Projection, p.Format })
                .Distinct()
                .AsEnumerable()
                .Select(p => new AreaFile(p.Division, p.DivisionKey, p.Projection, p.Format))
                .ToList();
        }

        /// <summary>
        /// Groups files by area and lists, for each area, the available projections (with their formats)
        /// and formats (with their projections). Areas are ordered by type and name.
        /// </summary>
        private List<AreaType> CreateAreasWithProjectionsAndFormats(List<AreaFile> files)
        {
            return files
                .GroupBy(f => new { f.Division, f.DivisionKey })
                .Select(area => new AreaType
                {
                    type = area.Key.Division,
                    code = area.Key.DivisionKey,
                    name = registerFetcher.GetArea(area.Key.Division, area.Key.DivisionKey).name,
                    projections = area
                        .GroupBy(f => f.Projection)
                        .Select(projection => CreateProjection(projection.Key, projection.Select(f => f.Format).Distinct()
                            .Select(format => new FormatType { name = format }).ToArray()))
                        .ToArray(),
                    formats = area
                        .GroupBy(f => f.Format)
                        .Select(format => new FormatType
                        {
                            name = format.Key,
                            projections = format.Select(f => f.Projection).Distinct()
                                .Select(projection => CreateProjection(projection, null)).ToArray()
                        })
                        .ToArray()
                })
                .OrderBy(a => a.type)
                .ThenBy(a => a.name)
                .ToList();
        }

        private ProjectionType CreateProjection(string? code, FormatType[]? formats)
        {
            var projection = registerFetcher.GetProjection(code);
            return new ProjectionType
            {
                code = code,
                codespace = projection.codespace,
                name = projection.name,
                formats = formats
            };
        }

        public List<FormatType> GetFormats(string metadataUuid)
        {

            var query = (from p in dbContext.FileList
                         where p.Dataset.MetadataUuid == metadataUuid
                         select new { projeksjon = p.Projection, format = p.Format }).Distinct().ToList();

            var formatsQuery = (from p in query
                                select p.format).Distinct();

            List<FormatType> formats = new List<FormatType>();

            foreach (var format in formatsQuery)
            {
                FormatType f1 = new FormatType();
                f1.name = format;

                var formatProjections = query.Where(p => p.format == format).Select(a => new { a.projeksjon }).Distinct();

                List<ProjectionType> projectionList = new List<ProjectionType>();
                foreach (var projection in formatProjections)
                    projectionList.Add(new ProjectionType
                    {
                        code = projection.projeksjon,
                        codespace = registerFetcher.GetProjection(projection.projeksjon).codespace,
                        name = registerFetcher.GetProjection(projection.projeksjon).name,
                    });

                f1.projections = projectionList.ToArray();

                formats.Add(f1);
            }

            if (formats.Count == 0 && metadataUuid == "b49478fd-038e-4c2c-ae28-dda1958a8048")
            {
                //Todo get default formats
                formats = GetFormats("595e47d9-d201-479c-a77d-cbc1f573a76b");
            }

            return formats;
        }

        private List<AreaType> GetAreasEiendoms(List<Eiendom> eiendoms, string metadataUuid)
        {
            var municipalities = eiendoms.Select(e => e.kommunenr).Distinct().ToArray();
            var areasQuery = GetAreaFiles(dbContext.FileList.Where(p => p.Dataset.MetadataUuid == metadataUuid
                && p.Division == "kommune" && municipalities.Contains(p.DivisionKey)));

            var areas = CreateAreasWithProjectionsAndFormats(areasQuery);

            List<AreaType> areaEiendoms = new List<AreaType>();

            foreach (var eiendom in eiendoms)
            {

                var area = areas.Where(a => a.code == eiendom.kommunenr).FirstOrDefault();

                if (area != null)
                {
                    AreaType a1 = new AreaType();
                    a1.type = "Eiendommer";
                    a1.code = $"{eiendom.kommunenr}/{eiendom.gaardsnr}/{eiendom.bruksnr}/{eiendom.festenr}";
                    a1.name = $"{registerFetcher.GetArea("kommune", eiendom.kommunenr).name}-{eiendom.gaardsnr}/{eiendom.bruksnr}/{eiendom.festenr}";
                    a1.projections = area?.projections;
                    a1.formats = area?.formats;
                    areaEiendoms.Add(a1);
                }
                else
                {
                    logger.LogWarning("Municipality: " + eiendom.kommunenr + " not found in dataset area for nibio eiendoms");
                }
            }

            foreach (var municipality in eiendoms.Select(k => k.kommunenr).Distinct())
            {

                var area = areas.Where(a => a.code == municipality).FirstOrDefault();

                if (area != null)
                {
                    AreaType a1 = new AreaType();
                    a1.type = "Kommuner";
                    a1.code = municipality;
                    a1.name = $"{registerFetcher.GetArea("kommune", municipality).name}";
                    a1.projections = area?.projections;
                    a1.formats = area?.formats;
                    areaEiendoms.Add(a1);
                }
                else
                {
                    logger.LogWarning("Municipality: " + municipality + " not found in dataset area for nibio eiendoms");
                }
            }

            AreaType aNational = new AreaType();
            aNational.type = "Nasjonalt";
            aNational.code = "0000";
            aNational.name = "Alle eiendommer";
            aNational.projections = areas.FirstOrDefault().projections;
            aNational.formats = areas.FirstOrDefault().formats;
            areaEiendoms.Add(aNational);

            return areaEiendoms.OrderBy(o => o.name).ToList();
        }

        public void SaveClipperFile(Guid id, string url, bool valid, string message)
        {
            ClipperFile clipperFile = new ClipperFile();
            clipperFile.Id = id;
            clipperFile.DateUploaded = DateTime.UtcNow;
            clipperFile.File = url;
            clipperFile.Valid = valid;
            clipperFile.Message = message;

            dbContext.ClipperFiles.Add(clipperFile);
            dbContext.SaveChanges();
        }
    }
}