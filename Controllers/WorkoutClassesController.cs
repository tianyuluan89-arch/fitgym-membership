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
        public ActionResult<IEnumerable<WorkoutClass>> GetAll()
        {
            return Ok(_db.WorkoutClasses.AsNoTracking().OrderBy(c => c.Schedule).ToList());
        }

        [HttpPost]
        [Authorize(Roles = "Trainer,Admin")]
        public ActionResult<WorkoutClass> Create(CreateClassRequest request)
        {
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
        public int TrainerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime Schedule { get; set; }
        public int Capacity { get; set; }
    }
}

