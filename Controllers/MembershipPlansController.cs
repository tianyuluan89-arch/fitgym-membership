using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGym.Data;
using FitGym.Models;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/membership-plans")]
    public class MembershipPlansController : ControllerBase
    {
        private readonly FitGymDbContext _db;

        public MembershipPlansController(FitGymDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Get the list of membership plans. Accessible to all authenticated users.
        /// GET: api/membership-plans
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public ActionResult<IEnumerable<MembershipPlan>> GetAll()
        {
            return Ok(_db.MembershipPlans.AsNoTracking().OrderBy(p => p.Id).ToList());
        }
    }
}


