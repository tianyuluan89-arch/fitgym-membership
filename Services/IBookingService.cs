using FitGym.Models;

namespace FitGym.Services
{
    public interface IBookingService
    {
        Booking BookClass(int memberId, int classId);
        Booking? GetBooking(int bookingId);
        bool CancelBooking(int bookingId);
    }
}

