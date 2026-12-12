using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGym.Data;
using FitGym.Models;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/workout-classes")]
    [Authorize]
    public class WorkoutClassesController : ControllerBase
    {
        private readonly FitGymDbContext _db;

        public WorkoutClassesController(FitGymDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Get one page of scheduled classes, soonest first.
        /// GET: api/workout-classes?page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// page starts at 1, pageSize is limited to 100. The response carries totalCount,
        /// totalPages, hasNext and hasPrevious, so the caller never has to fetch everything
        /// to find out how many classes exist.
        /// </remarks>
        [HttpGet]
        [AllowAnonymous]
        public ActionResult<PagedResult<WorkoutClass>> GetAll(
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            var query = _db.WorkoutClasses.AsNoTracking().OrderBy(c => c.Schedule).ThenBy(c => c.Id);
            var totalCount = query.Count();
            var items = query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Ok(new PagedResult<WorkoutClass>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            });
        }

        [HttpPost]
        [Authorize(Roles = "Trainer,Admin")]
        public ActionResult<WorkoutClass> Create(CreateClassRequest request)
        {
            // A class cannot be attached to a trainer that does not exist; without this
            // check the foreign key fails and the caller sees a 500 instead of a 400.
            if (!_db.Trainers.Any(t => t.Id == request.TrainerId))
            {
                return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid request");
            }

            var workoutClass = new WorkoutClass
            {
                TrainerId = request.TrainerId,
                Name = request.Name,
                Schedule = request.Schedule,
                Capacity = request.Capacity,
                EnrolledCount = 0
            };
            _db.WorkoutClasses.Add(workoutClass);
            _db.SaveChanges();
            return CreatedAtAction(nameof(GetAll), workoutClass);
        }
    }

    public class CreateClassRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "TrainerId must be a positive id.")]
        public int TrainerId { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Name { get; set; } = string.Empty;

        public DateTime Schedule { get; set; }

        [Range(1, 200, ErrorMessage = "Capacity must be between 1 and 200.")]
        public int Capacity { get; set; }
    }
}




