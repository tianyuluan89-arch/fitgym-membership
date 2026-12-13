using FitGym.Models;

namespace FitGym.Services
{
    public interface IBookingService
    {
        Booking BookClass(int memberId, int classId);
        Booking? GetBooking(int bookingId);
        bool CancelBooking(int bookingId);

        /// <summary>
        /// One page of bookings, newest first, optionally filtered by member, class or status.
        /// </summary>
        PagedResult<Booking> GetPage(int? memberId, int? classId, string? status, int page, int pageSize);
    }
}

