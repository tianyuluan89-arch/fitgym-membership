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
        private readonly ILogger<WorkoutClassesController> _logger;

        public WorkoutClassesController(FitGymDbContext db, ILogger<WorkoutClassesController> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// Get one page of scheduled classes, soonest first.
        /// GET: api/workout-classes?page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// page starts at 1, pageSize is limited to 100. The response carries totalCount,
        /// totalPages, hasNext and hasPrevious, so the caller never has to fetch everything
        /// to find out how many classes exist. Cancelled classes are hidden unless
        /// status=Cancelled or status=All is passed, because a cancelled class is no longer
        /// something a member can book.
        /// </remarks>
        [HttpGet]
        [AllowAnonymous]
        public ActionResult<PagedResult<WorkoutClass>> GetAll(
            [FromQuery] string? status,
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            var query = _db.WorkoutClasses.AsNoTracking();

            if (string.IsNullOrWhiteSpace(status) || status.Equals("Scheduled", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(c => c.Status != "Cancelled");
            }
            else if (!status.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(c => c.Status == status);
            }

            var ordered = query.OrderBy(c => c.Schedule).ThenBy(c => c.Id);
            var totalCount = ordered.Count();
            var items = ordered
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

        /// <summary>
        /// Change a scheduled class: trainer, name, time or capacity.
        /// PUT: api/workout-classes/{id}
        /// </summary>
        /// <remarks>
        /// The capacity cannot drop below the number of seats already taken, otherwise the
        /// class would be overbooked and the counter would never come back down.
        /// </remarks>
        [HttpPut("{id}")]
        [Authorize(Roles = "Trainer,Admin")]
        public ActionResult<WorkoutClass> Update(int id, CreateClassRequest request)
        {
            var workoutClass = _db.WorkoutClasses.FirstOrDefault(c => c.Id == id);
            if (workoutClass == null)
            {
                return Problem(detail: "Workout class not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }

            if (!_db.Trainers.Any(t => t.Id == request.TrainerId))
            {
                return Problem(detail: "Trainer not found.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid request");
            }

            // A cancelled class is history; changing its time would make the bookings that
            // were cancelled look as if they were cancelled for no reason.
            if (workoutClass.Status == "Cancelled")
            {
                return Problem(
                    detail: "The class is cancelled and can no longer be changed.",
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Class cancelled",
                    extensions: new Dictionary<string, object?> { ["code"] = "CLASS_CANCELLED" });
            }

            if (request.Capacity < workoutClass.EnrolledCount)
            {
                return Problem(
                    detail: $"The class already has {workoutClass.EnrolledCount} members booked.",
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Capacity below enrolled",
                    extensions: new Dictionary<string, object?> { ["code"] = "CAPACITY_BELOW_ENROLLED" });
            }

            workoutClass.TrainerId = request.TrainerId;
            workoutClass.Name = request.Name;
            workoutClass.Schedule = request.Schedule;
            workoutClass.Capacity = request.Capacity;
            _db.SaveChanges();

            _logger.LogInformation(
                "Class {ClassId} updated: {Name} with trainer {TrainerId} at {Schedule}, capacity {Capacity}",
                workoutClass.Id, workoutClass.Name, workoutClass.TrainerId, workoutClass.Schedule, workoutClass.Capacity);
            return Ok(workoutClass);
        }

        /// <summary>
        /// Cancel a scheduled class and free the seats its bookings hold.
        /// DELETE: api/workout-classes/{id}
        /// </summary>
        /// <remarks>
        /// The row is kept with Status = Cancelled instead of being removed: bookings and
        /// attendance records point at it, and the foreign keys are Restrict, so a real
        /// delete would either fail or wipe the history. Cancelling twice is a 409.
        /// </remarks>
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public IActionResult Delete(int id)
        {
            var workoutClass = _db.WorkoutClasses.FirstOrDefault(c => c.Id == id);
            if (workoutClass == null)
            {
                return Problem(detail: "Workout class not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }

            if (workoutClass.Status == "Cancelled")
            {
                return Problem(
                    detail: "The class is already cancelled.",
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Already cancelled",
                    extensions: new Dictionary<string, object?> { ["code"] = "CLASS_ALREADY_CANCELLED" });
            }

            // Everyone who held a seat loses it, and the counter goes back to zero.
            var bookings = _db.Bookings.Where(b => b.ClassId == id && b.Status == "Booked").ToList();
            foreach (var booking in bookings)
            {
                booking.Status = "Cancelled";
            }
            workoutClass.EnrolledCount = 0;
            workoutClass.Status = "Cancelled";
            _db.SaveChanges();

            _logger.LogInformation(
                "Class {ClassId} cancelled; {BookingCount} bookings were cancelled with it",
                id, bookings.Count);
            return NoContent();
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




