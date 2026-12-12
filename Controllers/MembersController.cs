using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class MembersController : ControllerBase
    {
        private readonly IMemberService _memberService;

        public MembersController(IMemberService memberService)
        {
            _memberService = memberService;
        }

        /// <summary>
        /// Get one page of members. Admin or Receptionist only.
        /// GET: api/members?page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// page starts at 1, pageSize is limited to 100 so a single call cannot pull the
        /// whole table. The response carries totalCount, totalPages, hasNext and hasPrevious.
        /// </remarks>
        [HttpGet]
        [Authorize(Roles = "Admin,Receptionist")]
        public ActionResult<PagedResult<Member>> GetAll(
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            return Ok(_memberService.GetPage(page, pageSize));
        }

        /// <summary>
        /// Get a member by id. Any authenticated user can access.
        /// GET: api/members/{id}
        /// </summary>
        [HttpGet("{id}")]
        public ActionResult<Member> GetById(int id)
        {
            var member = _memberService.GetById(id);
            if (member == null)
            {
                return NotFound();
            }
            return Ok(member);
        }
    }
}


