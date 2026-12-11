using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class WorkoutClassesController : ControllerBase
    {
        private static readonly List<WorkoutClass> _classes = new()
        {
            new WorkoutClass { Id = 1, TrainerId = 1, Name = "Morning Yoga", Schedule = DateTime.Now.AddDays(1).Date.AddHours(7), Capacity = 10, EnrolledCount = 0 }
        };

      
        [HttpGet]
        public ActionResult<IEnumerable<WorkoutClass>> GetAll()
        {
            return Ok(_classes);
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
            _classes.Add(workoutClass);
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
