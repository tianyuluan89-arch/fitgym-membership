using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using FitGym.Data;
using FitGym.Models;

namespace FitGym.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly FitGymDbContext _db;
        private readonly ILogger<SubscriptionService> _logger;

        public SubscriptionService(FitGymDbContext db, ILogger<SubscriptionService>? logger = null)
        {
            _db = db;
            _logger = logger ?? NullLogger<SubscriptionService>.Instance;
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
            if (!_db.Members.Any(m => m.Id == memberId))
            {
                throw new InvalidOperationException("MEMBER_NOT_FOUND");
            }

            var plan = _db.MembershipPlans.FirstOrDefault(p => p.Id == planId);
            if (plan == null)
            {
                throw new InvalidOperationException("PLAN_NOT_FOUND");
            }

            var now = DateTime.UtcNow;
            var subscription = new Subscription
            {
                MemberId = memberId,
                PlanId = planId,
                StartDate = now,
                EndDate = now.AddMonths(plan.DurationMonths),
                Status = "Pending"
            };
            _db.Subscriptions.Add(subscription);
            _db.SaveChanges();

            _logger.LogInformation(
                "Subscription {SubscriptionId} created for member {MemberId} on plan {PlanId}; it becomes Active after a payment",
                subscription.Id, memberId, planId);
            return subscription;
        }

        public Subscription? GetSubscription(int subscriptionId)
        {
            return _db.Subscriptions.AsNoTracking().FirstOrDefault(s => s.Id == subscriptionId);
        }

        public PagedResult<Subscription> GetPage(int? memberId, string? status, int page, int pageSize)
        {
            var query = _db.Subscriptions.AsNoTracking().AsQueryable();

            if (memberId.HasValue)
            {
                query = query.Where(s => s.MemberId == memberId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                // Status is compared as stored ("Pending", "Active", "Expired") so the
                // filter matches what the API returns instead of hiding case mistakes.
                query = query.Where(s => s.Status == status);
            }

            var ordered = query.OrderByDescending(s => s.Id);
            var totalCount = ordered.Count();
            var items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<Subscription>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public Subscription? GetActiveSubscription(int memberId)
        {
            var now = DateTime.UtcNow;

            // Nothing runs in the background here, so expired subscriptions are closed
            // the first time somebody asks about them. This keeps the stored status
            // truthful instead of leaving rows "Active" months after their end date.
            var overdue = _db.Subscriptions
                .Where(s => s.MemberId == memberId && s.Status == "Active" && s.EndDate <= now)
                .ToList();

            if (overdue.Count > 0)
            {
                foreach (var expired in overdue)
                {
                    expired.Status = "Expired";
                }
                _db.SaveChanges();
            }

            return _db.Subscriptions.FirstOrDefault(s =>
                s.MemberId == memberId &&
                s.Status == "Active" &&
                s.EndDate > now);
        }
    }
}

