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
                return Unauthorized(new { error = "The token does not identify a member." });
            }

            var active = _subscriptionService.GetActiveSubscription(memberId);
            if (active == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "ACTIVE_SUBSCRIPTION_REQUIRED" });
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
                    "CLASS_FULL" or "SCHEDULE_CONFLICT" => Conflict(new { error = ex.Message }),
                    "CLASS_NOT_FOUND" => NotFound(),
                    _ => BadRequest()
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
                return Unauthorized(new { error = "The token does not identify a member." });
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
