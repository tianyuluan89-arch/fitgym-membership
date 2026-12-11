using FitGym.Data;
using FitGym.Models;

namespace FitGym.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly FitGymDbContext _db;

        public SubscriptionService(FitGymDbContext db)
        {
            _db = db;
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

        public void ClearSubscriptions()
        {
            _db.Payments.RemoveRange(_db.Payments);
            _db.Subscriptions.RemoveRange(_db.Subscriptions);
            _db.SaveChanges();
        }

        public Subscription CreateSubscription(int memberId, int planId)
        {
            var plan = _db.MembershipPlans.FirstOrDefault(p => p.Id == planId);
            var months = plan?.DurationMonths ?? 1;

            var subscription = new Subscription
            {
                MemberId = memberId,
                PlanId = planId,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddMonths(months),
                Status = "Pending"
            };
            _db.Subscriptions.Add(subscription);
            _db.SaveChanges();
            return subscription;
        }

        public Subscription? GetActiveSubscription(int memberId)
        {
            var now = DateTime.UtcNow;
            return _db.Subscriptions.FirstOrDefault(s =>
                s.MemberId == memberId &&
                s.Status == "Active" &&
                s.EndDate > now);
        }
    }
}
