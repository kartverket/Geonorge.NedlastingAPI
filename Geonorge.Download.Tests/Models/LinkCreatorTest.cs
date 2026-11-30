using Geonorge.Download.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Geonorge.Download.Tests.Models
{
    public class LinkCreatorTest
    {
        private const string BaseUrl = "https://nedlasting.geonorge.no/";
        private const string MetadataUuid = "041f1e6e-bdbc-4091-b48f-8a5990f3cc5b";
        private static readonly Guid OrderUuid = Guid.Parse("7f9c2a5e-0b1d-4d2c-9a3e-5f6b7c8d9e0f");

        [Fact]
        public void V4CapabilityLinksUseDatasetResourcePaths()
        {
            var links = new LinkCreator().CreateCapabilityLinks(Config(), Request("4", $"/api/v4/datasets/{MetadataUuid}/capabilities"), MetadataUuid);

            Assert.Equal($"{BaseUrl}api/v4/datasets/{MetadataUuid}/capabilities", Href(links, LinkCreator.RelSelf));
            Assert.Equal($"{BaseUrl}api/v4/datasets/{MetadataUuid}/codelists/projection", Href(links, LinkCreator.RelProjection));
            Assert.Equal($"{BaseUrl}api/v4/datasets/{MetadataUuid}/codelists/format", Href(links, LinkCreator.RelFormat));
            Assert.Equal($"{BaseUrl}api/v4/datasets/{MetadataUuid}/codelists/area", Href(links, LinkCreator.RelArea));
            Assert.Equal($"{BaseUrl}api/v4/orders", Href(links, LinkCreator.RelOrder));
            Assert.DoesNotContain(links, l => l.rel == LinkCreator.RelCanDownload);
        }

        [Theory]
        [InlineData("4", "api/v4/orders/restricted")]
        [InlineData("3", "api/v3/order")]
        public void CapabilityOrderLinkForRestrictedDataset(string version, string expectedPath)
        {
            var links = new LinkCreator().CreateCapabilityLinks(Config(), Request(version, "/api/capabilities"), MetadataUuid, isRestricted: true);

            Assert.Equal($"{BaseUrl}{expectedPath}", Href(links, LinkCreator.RelOrder));
        }

        [Theory]
        [InlineData(false, "api/v4/orders/")]
        [InlineData(true, "api/v4/orders/restricted/")]
        public void V4OrderReceiptLinksPointToMatchingOrderEndpoint(bool isRestricted, string expectedPath)
        {
            var links = new LinkCreator().CreateOrderReceiptLinks(Config(), Request("4.0", "/api/v4/orders"), OrderUuid, isRestricted);

            var link = Assert.Single(links);
            Assert.Equal(LinkCreator.RelSelf, link.rel);
            Assert.Equal($"{BaseUrl}{expectedPath}{OrderUuid}", link.href);
        }

        [Theory]
        [InlineData("3", "api/v3/")]
        [InlineData(null, "api/")]
        public void V3LinksKeepExistingPaths(string? version, string expectedBase)
        {
            var request = Request(version, "/" + expectedBase + "order");
            var creator = new LinkCreator();

            var links = creator.CreateLinks(Config(), request);
            Assert.Equal($"{BaseUrl}{expectedBase}codelists/area/{{metadataUuid}}", Href(links, LinkCreator.RelArea));
            Assert.Equal($"{BaseUrl}{expectedBase}capabilities/{{metadataUuid}}", Href(links, LinkCreator.RelCapabilities));
            Assert.Equal($"{BaseUrl}{expectedBase}can-download", Href(links, LinkCreator.RelCanDownload));

            var receiptLinks = creator.CreateOrderReceiptLinks(Config(), request, OrderUuid);
            Assert.Equal($"{BaseUrl}{expectedBase}order/{OrderUuid}", Href(receiptLinks, LinkCreator.RelSelf));
            Assert.Equal($"{BaseUrl}{expectedBase}order/{OrderUuid}", Href(receiptLinks, LinkCreator.RelOrderBundle));
        }

        private static string Href(IEnumerable<Geonorge.NedlastingApi.V3.LinkType> links, string rel)
        {
            return Assert.Single(links, l => l.rel == rel).href;
        }

        private static IConfiguration Config()
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DownloadUrl"] = BaseUrl })
                .Build();
        }

        private static HttpRequest Request(string? version, string path)
        {
            var context = new DefaultHttpContext();
            context.Request.Scheme = "https";
            context.Request.Host = new HostString("nedlasting.geonorge.no");
            context.Request.Path = path;
            if (version != null)
                context.Request.RouteValues["version"] = version;
            return context.Request;
        }
    }
}
