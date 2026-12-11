using FitGym.Data;
using FitGym.Models;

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

        public Member? GetById(int id)
        {
            return _db.Members.FirstOrDefault(m => m.Id == id);
        }
    }
}