using FitGym.Data;
using FitGym.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitGym.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly FitGymDbContext _db;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(FitGymDbContext db, ILogger<PaymentService>? logger = null)
        {
            _db = db;
            _logger = logger ?? NullLogger<PaymentService>.Instance;
        }

        public void SeedSubscription(Subscription s)
        {
            var existing = _db.Subscriptions.FirstOrDefault(x => x.Id == s.Id);
            if (existing == null)
            {
                _db.Subscriptions.Add(s);
            }
            else
            {
                existing.MemberId = s.MemberId;
                existing.PlanId = s.PlanId;
                existing.StartDate = s.StartDate;
                existing.EndDate = s.EndDate;
                existing.Status = s.Status;
            }
            _db.SaveChanges();
        }

        public Subscription? GetSubscription(int subscriptionId)
        {
            return _db.Subscriptions.AsNoTracking().FirstOrDefault(s => s.Id == subscriptionId);
        }

        public Payment RecordPayment(int subscriptionId, decimal amount, string method)
        {
            if (amount <= 0)
            {
                throw new InvalidOperationException("INVALID_AMOUNT");
            }

            var subscription = _db.Subscriptions.FirstOrDefault(s => s.Id == subscriptionId);
            if (subscription == null)
            {
                throw new InvalidOperationException("SUBSCRIPTION_NOT_FOUND");
            }

            // A successful payment activates the linked subscription
            var payment = new Payment
            {
                SubscriptionId = subscriptionId,
                Amount = amount,
                PaidAt = DateTime.UtcNow,
                Method = method,
                Status = "Success"
            };
            _db.Payments.Add(payment);
            subscription.Status = "Active";
            _db.SaveChanges();

            _logger.LogInformation(
                "Payment {PaymentId} of {Amount} {Method} recorded for subscription {SubscriptionId}; the subscription is now Active",
                payment.Id, amount, method, subscriptionId);
            return payment;
        }
    }
}


