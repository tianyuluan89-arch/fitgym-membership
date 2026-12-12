using FitGym.Models;

namespace FitGym.Services
{
    public interface IMemberService
    {
        Member RegisterMember(string fullName, string email, string? phone, DateTime dateOfBirth);
        IEnumerable<Member> GetAll();
        PagedResult<Member> GetPage(int page, int pageSize);
        Member? GetById(int id);
    }
}
