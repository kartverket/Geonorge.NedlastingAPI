using Geonorge.NedlastingApi.V3;
using Geonorge.Download.Models;
using Geonorge.Download.Models.Api.Internal;
using System.Security.Claims;

namespace Geonorge.Download.Services.Interfaces
{
    public interface IOrderService
    {
        Task<Order> CreateOrder(OrderType incomingOrder, ClaimsPrincipal principal);

        Task<Order> CreateOrderOpenData(OrderType incomingOrder);

        Task<Order> CreateOrderRestricted(OrderType incomingOrder, string token, string pid);

        Task<Dictionary<string, List<string>>> GetRequiredRolesForOrder(OrderType incomingOrder);

        void UpdateFileStatus(UpdateFileStatusInformation updateFileStatusInformation);

        Order Find(string orderUuid);

        void CheckAccessRestrictions(Order order, ClaimsPrincipal principal);

        OrderItem FindOrderItem(string fileId);

        void UpdateOrder(Order order, OrderType incomingOrder);
        Task UpdateOrderStatus(UpdateOrderStatusRequest orderStatus);
        void AddOrderUsage(DownloadUsage usage);
        Task SendStatusNotification();
        Task SendStatusNotificationNotDeliverable();
        void CheckPackageSize(Order order);
    }
}
