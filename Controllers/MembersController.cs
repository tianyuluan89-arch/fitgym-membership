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
        /// Get the list of all members. Admin or Receptionist only.
        /// GET: api/members
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "Admin,Receptionist")]
        public ActionResult<IEnumerable<Member>> GetAll()
        {
            return Ok(_memberService.GetAll());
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

