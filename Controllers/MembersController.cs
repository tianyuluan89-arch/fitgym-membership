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

        /// <summary>
        /// Subscriptions, bookings, attendance and totals of one member.
        /// GET: api/members/{id}/history
        /// </summary>
        /// <remarks>
        /// A member may only read their own history; staff may read anyone's. Without this
        /// rule the endpoint would expose the payment history of every member by id.
        /// </remarks>
        [HttpGet("{id}/history")]
        public ActionResult<MemberHistory> GetHistory(int id)
        {
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out var selfId))
                {
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
                }
                if (selfId != id)
                {
                    return Forbid();
                }
            }

            var history = _memberService.GetHistory(id);
            if (history == null)
            {
                return NotFound();
            }
            return Ok(history);
        }
    }
}


