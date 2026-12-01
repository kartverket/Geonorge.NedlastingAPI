using Geonorge.Download.Models;
using Microsoft.Extensions.Configuration;

namespace Geonorge.Download.Tests.Models
{
    public class DownloadUrlBuilderV4Test
    {
        private const string BaseUrl = "https://nedlasting.geonorge.no/";
        private static readonly Guid OrderUuid = Guid.Parse("7f9c2a5e-0b1d-4d2c-9a3e-5f6b7c8d9e0f");
        private static readonly Guid FileId = Guid.Parse("1a2b3c4d-5e6f-4a1b-8c2d-3e4f5a6b7c8d");

        [Theory]
        [InlineData(false, "api/v4/orders/")]
        [InlineData(true, "api/v4/orders/restricted/")]
        public void FileUrlPointsToMatchingDownloadEndpoint(bool restricted, string expectedPath)
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DownloadUrl"] = BaseUrl })
                .Build();

            var url = new DownloadUrlBuilderV4(config).OrderId(OrderUuid).FileId(FileId).Restricted(restricted).Build();

            Assert.Equal($"{BaseUrl}{expectedPath}{OrderUuid}/{FileId}", url);
        }
        [Fact]
        public void SingleFileRestricted()
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DownloadUrl"] = BaseUrl })
                .Build();

            var orderItem = new OrderItem
            {
                Uuid = FileId,
                AccessConstraint = new AccessConstraint("", ["nd.filnedlasting"])
            };

            var url = new DownloadUrlBuilderV4(config).OrderId(OrderUuid).FileId(FileId).Restricted(orderItem.AccessConstraint?.IsRestricted() == true).Build();

            Assert.Equal($"{BaseUrl}api/v4/orders/restricted/{OrderUuid}/{FileId}", url);
        }
    }
}
