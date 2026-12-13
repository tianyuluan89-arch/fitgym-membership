using FitGym.Models;

namespace FitGym.Services
{
    public interface IMemberService
    {
        Member RegisterMember(string fullName, string email, string? phone, DateTime dateOfBirth);
        IEnumerable<Member> GetAll();
        PagedResult<Member> GetPage(int page, int pageSize);
        Member? GetById(int id);

        /// <summary>
        /// Subscriptions, bookings, attendance and totals of one member, or null if the
        /// member does not exist.
        /// </summary>
        MemberHistory? GetHistory(int id);
    }
}
