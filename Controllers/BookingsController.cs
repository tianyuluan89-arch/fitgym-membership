using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class BookingsController : ControllerBase
    {
        private readonly IBookingService _bookingService;
        private readonly ISubscriptionService _subscriptionService;

        public BookingsController(IBookingService bookingService, ISubscriptionService subscriptionService)
        {
            _bookingService = bookingService;
            _subscriptionService = subscriptionService;
        }

        /// <summary>
        /// Get one page of bookings, newest first.
        /// GET: api/bookings?memberId=1&amp;classId=2&amp;status=Booked&amp;page=1&amp;pageSize=20
        /// </summary>
        /// <remarks>
        /// A member always sees their own bookings, whatever memberId they send; asking for
        /// somebody else's list is a 403. Staff see every member. All filters are optional,
        /// so the reception desk can answer "who is booked in this class" as well.
        /// </remarks>
        [HttpGet]
        public ActionResult<PagedResult<Booking>> GetAll(
            [FromQuery] int? memberId,
            [FromQuery] int? classId,
            [FromQuery] string? status,
            [FromQuery, Range(1, int.MaxValue)] int page = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20)
        {
            if (User.IsInRole("Member"))
            {
                var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(claim, out var selfId))
                {
                    return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
                }
                if (memberId.HasValue && memberId.Value != selfId)
                {
                    return Forbid();
                }
                memberId = selfId;
            }

            return Ok(_bookingService.GetPage(memberId, classId, status, page, pageSize));
        }

        /// <summary>
        /// Book a class for the current member.
        /// POST: api/workout-classes/{classId}/book
        /// </summary>
        [HttpPost("/api/workout-classes/{classId}/book")]
        [Authorize(Roles = "Member")]
        public ActionResult<Booking> Book(int classId)
        {
            // The member id comes from the token, so a member can only book for themselves.
            var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(claim, out var memberId))
            {
                return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
            }

            var active = _subscriptionService.GetActiveSubscription(memberId);
            if (active == null)
            {
                return Problem(
                    detail: "An active subscription is required to book a class.",
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Active subscription required",
                    extensions: new Dictionary<string, object?> { ["code"] = "ACTIVE_SUBSCRIPTION_REQUIRED" });
            }
            try
            {
                var booking = _bookingService.BookClass(memberId, classId);
                return CreatedAtAction(nameof(Book), booking);
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message switch
                {
                    "CLASS_FULL" => Problem(detail: "The class is full.", statusCode: StatusCodes.Status409Conflict, title: "Class full",
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Message }),
                    "SCHEDULE_CONFLICT" => Problem(detail: "The member already has a booking at that time.", statusCode: StatusCodes.Status409Conflict, title: "Schedule conflict",
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Message }),
                    "CLASS_NOT_FOUND" => Problem(detail: "Workout class not found.", statusCode: StatusCodes.Status404NotFound, title: "Not found",
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Message }),
                    "CLASS_CANCELLED" => Problem(detail: "The class has been cancelled.", statusCode: StatusCodes.Status409Conflict, title: "Class cancelled",
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Message }),
                    _ => Problem(detail: "The booking could not be created.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid booking",
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Message })
                };
            }
        }

        /// <summary>
        /// Cancel a booking.
        /// DELETE: api/bookings/{id}/cancel
        /// </summary>
        [HttpDelete("{id}/cancel")]
        public ActionResult Cancel(int id)
        {
            var booking = _bookingService.GetBooking(id);
            if (booking == null)
            {
                return NotFound();
            }

            // A member may only cancel their own booking; staff may cancel any.
            var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(claim, out var callerId))
            {
                return Problem(detail: "The token does not identify a member.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
            }

            if (User.IsInRole("Member") && booking.MemberId != callerId)
            {
                return Forbid();
            }

            var cancelled = _bookingService.CancelBooking(id);
            if (!cancelled)
            {
                return NotFound();
            }
            return Ok();
        }
    }
}

