using FitGym.Models;

namespace FitGym.Services
{
    public interface ISubscriptionService
    {
        Subscription CreateSubscription(int memberId, int planId);
        Subscription? GetSubscription(int subscriptionId);
        Subscription? GetActiveSubscription(int memberId);

        /// <summary>
        /// One page of subscriptions, newest first, optionally narrowed to one member
        /// or to one status.
        /// </summary>
        PagedResult<Subscription> GetPage(int? memberId, string? status, int page, int pageSize);
    }
}
