using FitGym.Models;

namespace FitGym.Services
{
    public interface IPaymentService
    {
        Payment RecordPayment(int subscriptionId, decimal amount, string method);

        /// <summary>
        /// One page of payments, newest first, optionally narrowed to one subscription
        /// or to every subscription of one member.
        /// </summary>
        PagedResult<Payment> GetPage(int? subscriptionId, int? memberId, int page, int pageSize);
    }
}
