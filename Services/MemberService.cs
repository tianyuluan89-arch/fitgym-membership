using FitGym.Data;
using FitGym.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitGym.Services
{
    public class MemberService : IMemberService
    {
        private readonly FitGymDbContext _db;
        private readonly ILogger<MemberService> _logger;

        // The logger is optional so the service tests can keep constructing the class
        // with a database only; the DI container always supplies the real one.
        public MemberService(FitGymDbContext db, ILogger<MemberService>? logger = null)
        {
            _db = db;
            _logger = logger ?? NullLogger<MemberService>.Instance;
        }

        public Member RegisterMember(string fullName, string email, string? phone, DateTime dateOfBirth)
        {
            // Reject duplicate email (HTTP 409 mapped by the controller)
            var normalised = email.Trim().ToLower();
            if (_db.Members.Any(m => m.Email.ToLower() == normalised))
            {
                throw new InvalidOperationException("DUPLICATE_EMAIL");
            }

            var member = new Member
            {
                FullName = fullName,
                Email = email.Trim(),
                Phone = phone,
                DateOfBirth = dateOfBirth,
                RegisteredAt = DateTime.UtcNow,
                Status = "Active"
            };
            _db.Members.Add(member);
            _db.SaveChanges();

            // Structured arguments, so the id can be searched in the log later.
            _logger.LogInformation("Member {MemberId} registered with email {Email}", member.Id, member.Email);
            return member;
        }

        public IEnumerable<Member> GetAll()
        {
            return _db.Members.OrderBy(m => m.Id).ToList();
        }

        /// <summary>
        /// One page of members, ordered by id so the pages are stable between calls.
        /// Counting first keeps `totalCount` correct even when the page is past the end.
        /// </summary>
        public PagedResult<Member> GetPage(int page, int pageSize)
        {
            var query = _db.Members.AsNoTracking().OrderBy(m => m.Id);
            var totalCount = query.Count();
            var items = query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<Member>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public Member? GetById(int id)
        {
            return _db.Members.FirstOrDefault(m => m.Id == id);
        }

        /// <summary>
        /// Builds the member's history with four projected queries instead of loading the
        /// navigation properties, which would pull the whole subscription graph with it.
        /// </summary>
        public MemberHistory? GetHistory(int id)
        {
            var member = _db.Members.AsNoTracking().FirstOrDefault(m => m.Id == id);
            if (member == null)
            {
                return null;
            }

            var subscriptions = _db.Subscriptions.AsNoTracking()
                .Where(s => s.MemberId == id)
                .OrderByDescending(s => s.StartDate)
                .Select(s => new SubscriptionSummary
                {
                    Id = s.Id,
                    PlanId = s.PlanId,
                    PlanName = s.Plan != null ? s.Plan.Name : string.Empty,
                    StartDate = s.StartDate,
                    EndDate = s.EndDate,
                    Status = s.Status
                })
                .ToList();

            var bookings = _db.Bookings.AsNoTracking()
                .Where(b => b.MemberId == id)
                .OrderByDescending(b => b.BookedAt)
                .Select(b => new BookingSummary
                {
                    Id = b.Id,
                    ClassId = b.ClassId,
                    ClassName = b.WorkoutClass != null ? b.WorkoutClass.Name : string.Empty,
                    Schedule = b.WorkoutClass != null ? b.WorkoutClass.Schedule : default,
                    BookedAt = b.BookedAt,
                    Status = b.Status
                })
                .ToList();

            var attendance = _db.Attendances.AsNoTracking()
                .Where(a => a.MemberId == id)
                .OrderByDescending(a => a.CheckedInAt)
                .Select(a => new AttendanceSummary
                {
                    Id = a.Id,
                    ClassId = a.ClassId,
                    ClassName = a.WorkoutClass != null ? a.WorkoutClass.Name : string.Empty,
                    CheckedInAt = a.CheckedInAt,
                    Status = a.Status
                })
                .ToList();

            // Only successful payments count towards the total; a pending payment has not
            // bought anything yet.
            var payments = _db.Payments.AsNoTracking()
                .Where(p => p.Subscription != null && p.Subscription.MemberId == id && p.Status == "Success");

            return new MemberHistory
            {
                MemberId = member.Id,
                FullName = member.FullName,
                Subscriptions = subscriptions,
                Bookings = bookings,
                Attendance = attendance,
                Totals = new MemberTotals
                {
                    PaymentsCount = payments.Count(),
                    PaidTotal = payments.Sum(p => (decimal?)p.Amount) ?? 0m,
                    ActiveBookings = bookings.Count(b => b.Status == "Booked"),
                    AttendedCount = attendance.Count
                }
            };
        }
    }
}

