using FitGym.Data;
using FitGym.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGym.Services
{
    public record LoginResult(string Token, string Role);

    public interface IAuthService
    {
        string Register(string fullName, string email, string password, string? phone, DateTime dateOfBirth);
        LoginResult? Login(string email, string password);
    }

    /// <summary>
    /// Registration and login against the UserAccount table. Passwords are stored
    /// as PBKDF2 hashes; nothing here ever keeps or returns the plain password.
    /// </summary>
    public class AuthService : IAuthService
    {
        private readonly FitGymDbContext _db;
        private readonly ITokenService _tokenService;

        public AuthService(FitGymDbContext db, ITokenService tokenService)
        {
            _db = db;
            _tokenService = tokenService;
        }

        public string Register(string fullName, string email, string password, string? phone, DateTime dateOfBirth)
        {
            var normalized = email.Trim().ToLowerInvariant();

            // The unique index is the real guard; this check turns the failure into a 409.
            var taken = _db.UserAccounts.Any(a => a.Email == normalized) ||
                        _db.Members.Any(m => m.Email.ToLower() == normalized);
            if (taken)
            {
                throw new InvalidOperationException("DUPLICATE_EMAIL");
            }

            var member = new Member
            {
                FullName = fullName.Trim(),
                Email = normalized,
                Phone = phone,
                DateOfBirth = dateOfBirth,
                RegisteredAt = DateTime.UtcNow,
                Status = "Active"
            };
            _db.Members.Add(member);
            _db.SaveChanges();

            _db.UserAccounts.Add(new UserAccount
            {
                Email = normalized,
                PasswordHash = PasswordHasher.Hash(password),
                Role = "Member",
                MemberId = member.Id
            });
            _db.SaveChanges();

            return _tokenService.CreateToken(member.Id, "Member");
        }

        public LoginResult? Login(string email, string password)
        {
            var normalized = email.Trim().ToLowerInvariant();
            var account = _db.UserAccounts.AsNoTracking().FirstOrDefault(a => a.Email == normalized);

            // Same answer for an unknown email and a wrong password, so the endpoint
            // does not tell an attacker which accounts exist.
            if (account == null || !PasswordHasher.Verify(password, account.PasswordHash))
            {
                return null;
            }

            var subject = account.MemberId ?? account.Id;
            return new LoginResult(_tokenService.CreateToken(subject, account.Role), account.Role);
        }
    }
}