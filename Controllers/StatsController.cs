using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGym.Data;

namespace FitGym.Controllers
{
    /// <summary>
    /// Aggregated counters for the administrator dashboard.
    /// Every number is computed by the database, so the endpoint also proves
    /// that the SQLite storage is really queried and not a fixed list.
    /// </summary>
    [ApiController]
    [Route("api/stats")]
    [Authorize(Roles = "Admin,Receptionist")]
    public class StatsController : ControllerBase
    {
        private readonly FitGymDbContext _db;

        public StatsController(FitGymDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Returns the current counters of the system.
        /// GET: api/stats
        /// </summary>
        /// <remarks>
        /// "activeSubscriptions" counts subscriptions whose status is Active and whose end date is today or later.
        /// "unpaidPayments" counts payments that are still Pending.
        /// </remarks>
        [HttpGet]
        public async Task<ActionResult<object>> Get()
        {
            var today = DateTime.UtcNow.Date;

            var stats = new
            {
                members = await _db.Members.CountAsync(),
                membershipPlans = await _db.MembershipPlans.CountAsync(),
                trainers = await _db.Trainers.CountAsync(),
                workoutClasses = await _db.WorkoutClasses.CountAsync(),
                activeSubscriptions = await _db.Subscriptions
                    .CountAsync(s => s.Status == "Active" && s.EndDate >= today),
                bookings = await _db.Bookings.CountAsync(),
                unpaidPayments = await _db.Payments.CountAsync(p => p.Status == "Pending")
            };

            return Ok(stats);
        }
    }
}
