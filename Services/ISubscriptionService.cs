using FitGym.Models;

namespace FitGym.Services
{
    public interface ISubscriptionService
    {
        Subscription CreateSubscription(int memberId, int planId);
        Subscription? GetSubscription(int subscriptionId);
        Subscription? GetActiveSubscription(int memberId);
    }
}

