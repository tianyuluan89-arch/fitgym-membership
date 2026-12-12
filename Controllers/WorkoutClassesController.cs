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
        /// Get every scheduled class, soonest first.
        /// GET: api/workout-classes
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        public ActionResult<IEnumerable<WorkoutClass>> GetAll()
        {
            return Ok(_db.WorkoutClasses.AsNoTracking().OrderBy(c => c.Schedule).ToList());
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



