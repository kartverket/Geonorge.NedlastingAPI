using Geonorge.NedlastingApi.V3;

namespace Geonorge.Download.Models
{
    /// <summary>
    /// Creates hypermedia links (_links) for API responses. The URL layout differs between API versions,
    /// so each version is described by its own <see cref="IApiRoutes"/> implementation.
    /// Links to endpoints that do not exist in the requested version are omitted.
    /// </summary>
    public class LinkCreator
    {
        public const string RelSelf = "self";
        public const string RelCapabilities = "http://rel.geonorge.no/download/capabilities";
        public const string RelProjection = "http://rel.geonorge.no/download/projection";
        public const string RelFormat = "http://rel.geonorge.no/download/format";
        public const string RelArea = "http://rel.geonorge.no/download/area";
        public const string RelOrder = "http://rel.geonorge.no/download/order";
        public const string RelCanDownload = "http://rel.geonorge.no/download/can-download";
        public const string RelOrderBundle = "http://rel.geonorge.no/download/order/bundle";

        private const string MetadataUuidTemplate = "{metadataUuid}";

        public string GetDefaultApiVersion()
        {
            return "3";
        }

        /// <param name="isRestricted">Whether the dataset is access restricted. In v4 the order link then points to the restricted order endpoint.</param>
        public List<LinkType> CreateCapabilityLinks(IConfiguration config, HttpRequest request, string metadataUuid, bool isRestricted = false)
        {
            var links = CreateLinks(config, request, metadataUuid, isRestricted);

            var capabilityLink = links.FirstOrDefault(l => l.rel == RelCapabilities);
            if (capabilityLink != null)
                capabilityLink.rel = RelSelf;

            return links;
        }

        public List<LinkType> CreateLinks(IConfiguration config, HttpRequest request)
        {
            return CreateLinks(config, request, null, false);
        }

        private static List<LinkType> CreateLinks(IConfiguration config, HttpRequest request, string metadataUuid, bool isRestricted)
        {
            var routes = GetRoutes(config, request);
            var uuid = string.IsNullOrWhiteSpace(metadataUuid) ? MetadataUuidTemplate : metadataUuid;

            return Links(
                (RelProjection, routes.Projections(uuid)),
                (RelFormat, routes.Formats(uuid)),
                (RelArea, routes.Areas(uuid)),
                (RelOrder, routes.Orders(isRestricted)),
                (RelCapabilities, routes.Capabilities(uuid, request)),
                (RelCanDownload, routes.CanDownload()));
        }

        public LinkType[] CreateOrderReceiptLinks(IConfiguration config, HttpRequest request, Guid orderUuid, bool isRestricted = false)
        {
            var routes = GetRoutes(config, request);

            return Links(
                (RelSelf, routes.Order(orderUuid, isRestricted)),
                (RelOrderBundle, routes.OrderBundle(orderUuid))).ToArray();
        }

        private static List<LinkType> Links(params (string rel, string? href)[] links)
        {
            return links
                .Where(l => l.href != null)
                .Select(l => new LinkType { rel = l.rel, href = l.href })
                .ToList();
        }

        private static IApiRoutes GetRoutes(IConfiguration config, HttpRequest request)
        {
            var apiBaseUrl = config["DownloadUrl"] + "api/";
            var majorVersion = GetRequestedMajorVersion(request);

            return majorVersion switch
            {
                4 => new V4Routes(apiBaseUrl + "v4/"),
                3 => new V3Routes(apiBaseUrl + "v3/"),
                // Unversioned routes (api/...) are served by the default version (v3).
                _ => new V3Routes(apiBaseUrl),
            };
        }

        private static int? GetRequestedMajorVersion(HttpRequest request)
        {
            // Matches the {version:apiVersion} segment of versioned routes, e.g. "4" or "4.0".
            var version = request.RouteValues["version"]?.ToString();
            if (string.IsNullOrWhiteSpace(version))
                return null;

            return int.TryParse(version.Split('.')[0], out var major) ? major : null;
        }

        private interface IApiRoutes
        {
            string Capabilities(string metadataUuid, HttpRequest request);
            string Projections(string metadataUuid);
            string Formats(string metadataUuid);
            string Areas(string metadataUuid);
            string Orders(bool isRestricted);
            string Order(Guid orderUuid, bool isRestricted);
            string? OrderBundle(Guid orderUuid);
            string? CanDownload();
        }

        /// <summary>
        /// api/[v3/]capabilities/{uuid}, api/[v3/]codelists/{type}/{uuid}, api/[v3/]order/{uuid}, ...
        /// </summary>
        private sealed class V3Routes(string baseUrl) : IApiRoutes
        {
            public string Capabilities(string metadataUuid, HttpRequest request)
            {
                var currentUrl = $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}{request.QueryString}";
                if (currentUrl.Contains("capabilities"))
                    return currentUrl;
                return $"{baseUrl}capabilities/{metadataUuid}";
            }

            public string Projections(string metadataUuid) => $"{baseUrl}codelists/projection/{metadataUuid}";
            public string Formats(string metadataUuid) => $"{baseUrl}codelists/format/{metadataUuid}";
            public string Areas(string metadataUuid) => $"{baseUrl}codelists/area/{metadataUuid}";
            public string Orders(bool isRestricted) => $"{baseUrl}order";
            public string Order(Guid orderUuid, bool isRestricted) => $"{baseUrl}order/{orderUuid}";
            public string? OrderBundle(Guid orderUuid) => $"{baseUrl}order/{orderUuid}";
            public string? CanDownload() => $"{baseUrl}can-download";
        }

        /// <summary>
        /// api/v4/datasets/{uuid}/capabilities, api/v4/datasets/{uuid}/codelists/{type},
        /// api/v4/orders[/restricted]/{uuid}. Bundling and can-download are not part of v4.
        /// </summary>
        private sealed class V4Routes(string baseUrl) : IApiRoutes
        {
            public string Capabilities(string metadataUuid, HttpRequest request) => $"{Dataset(metadataUuid)}/capabilities";
            public string Projections(string metadataUuid) => $"{Dataset(metadataUuid)}/codelists/projection";
            public string Formats(string metadataUuid) => $"{Dataset(metadataUuid)}/codelists/format";
            public string Areas(string metadataUuid) => $"{Dataset(metadataUuid)}/codelists/area";
            public string Orders(bool isRestricted) => $"{baseUrl}orders{(isRestricted ? "/restricted" : "")}";
            public string Order(Guid orderUuid, bool isRestricted) => $"{baseUrl}orders/{(isRestricted ? "restricted/" : "")}{orderUuid}";
            public string? OrderBundle(Guid orderUuid) => null;
            public string? CanDownload() => null;

            private string Dataset(string metadataUuid) => $"{baseUrl}datasets/{metadataUuid}";
        }
    }
}
