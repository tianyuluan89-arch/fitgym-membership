using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Trainer,Admin")]
    public class AttendanceController : ControllerBase
    {
        private readonly IAttendanceService _attendanceService;

        public AttendanceController(IAttendanceService attendanceService)
        {
            _attendanceService = attendanceService;
        }

        /// <summary>
        /// Record check-in for a member in a class.
        /// POST: api/attendance
        /// </summary>
        [HttpPost]
        public ActionResult<Attendance> CheckIn(CheckInRequest request)
        {
            try
            {
                var attendance = _attendanceService.CheckIn(request.MemberId, request.ClassId);
                return CreatedAtAction(nameof(CheckIn), attendance);
            }
            catch (InvalidOperationException ex) when (ex.Message == "ALREADY_CHECKED_IN")
            {
                return Problem(detail: "Member is already checked in for this class.", statusCode: StatusCodes.Status409Conflict, title: "Conflict");
            }
            catch (InvalidOperationException ex) when (ex.Message == "CLASS_NOT_FOUND")
            {
                return Problem(detail: "Workout class not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found");
            }
        }
    }

    public class CheckInRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "MemberId must be a positive id.")]
        public int MemberId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "ClassId must be a positive id.")]
        public int ClassId { get; set; }
    }
}



