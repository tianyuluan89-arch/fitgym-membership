namespace FitGym.Models
{
    /// <summary>
    /// Credentials of a person who can call the API. A member account points at the
    /// Member row it belongs to; staff accounts (trainer, receptionist, admin) do not.
    /// </summary>
    public class UserAccount
    {
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "Member";

        // Null for staff accounts
        public int? MemberId { get; set; }
        public Member? Member { get; set; }
    }
}