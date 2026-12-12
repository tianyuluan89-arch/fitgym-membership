using FitGym.Data;
using FitGym.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGym.Services
{
    public class MemberService : IMemberService
    {
        private readonly FitGymDbContext _db;

        public MemberService(FitGymDbContext db)
        {
            _db = db;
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
    }
}
