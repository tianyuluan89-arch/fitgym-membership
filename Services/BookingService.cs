using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using FitGym.Data;
using FitGym.Models;

namespace FitGym.Services
{
    public class BookingService : IBookingService
    {
        private readonly FitGymDbContext _db;
        private readonly ILogger<BookingService> _logger;

        public BookingService(FitGymDbContext db, ILogger<BookingService>? logger = null)
        {
            _db = db;
            _logger = logger ?? NullLogger<BookingService>.Instance;
        }

        // Used by the integration tests to place a class in the database.
        public void SeedClass(WorkoutClass c)
        {
            var existing = _db.WorkoutClasses.FirstOrDefault(x => x.Id == c.Id);
            if (existing == null)
            {
                _db.WorkoutClasses.Add(c);
            }
            else
            {
                existing.TrainerId = c.TrainerId;
                existing.Name = c.Name;
                existing.Schedule = c.Schedule;
                existing.Capacity = c.Capacity;
                existing.EnrolledCount = c.EnrolledCount;
            }
            _db.SaveChanges();
        }

        public void SeedBooking(Booking b)
        {
            if (!_db.Bookings.Any(x => x.Id == b.Id))
            {
                // The class is already stored, so only the foreign key is needed here.
                b.WorkoutClass = null;
                _db.Bookings.Add(b);
                _db.SaveChanges();
            }
        }

        public Booking BookClass(int memberId, int classId)
        {
            // The capacity check and the counter update must not interleave with another
            // booking for the same class, otherwise two members can take the last seat.
            using var transaction = _db.Database.BeginTransaction();

            var workoutClass = _db.WorkoutClasses.FirstOrDefault(c => c.Id == classId);
            if (workoutClass == null)
            {
                throw new InvalidOperationException("CLASS_NOT_FOUND");
            }

            // Rule 1: class is full -> HTTP 409 (mapped by controller)
            if (workoutClass.EnrolledCount >= workoutClass.Capacity)
            {
                throw new InvalidOperationException("CLASS_FULL");
            }

            // Rule 2: member already has an active booking overlapping the same schedule -> HTTP 409
            var schedule = workoutClass.Schedule;
            var hasConflict = _db.Bookings.Any(b =>
                b.MemberId == memberId &&
                b.Status == "Booked" &&
                b.WorkoutClass != null &&
                b.WorkoutClass.Schedule == schedule);
            if (hasConflict)
            {
                throw new InvalidOperationException("SCHEDULE_CONFLICT");
            }

            // Rule 3: member subscription missing or expired -> HTTP 403 (checked by the controller)
            var booking = new Booking
            {
                MemberId = memberId,
                ClassId = classId,
                BookedAt = DateTime.UtcNow,
                Status = "Booked"
            };
            _db.Bookings.Add(booking);
            workoutClass.EnrolledCount++;
            _db.SaveChanges();
            transaction.Commit();

            _logger.LogInformation(
                "Booking {BookingId} created: member {MemberId} took a seat in class {ClassId}",
                booking.Id, memberId, classId);
            return booking;
        }

        public Booking? GetBooking(int bookingId)
        {
            return _db.Bookings.AsNoTracking().FirstOrDefault(b => b.Id == bookingId);
        }

        public bool CancelBooking(int bookingId)
        {
            var booking = _db.Bookings.FirstOrDefault(b => b.Id == bookingId);
            if (booking == null || booking.Status != "Booked")
            {
                return false;
            }

            booking.Status = "Cancelled";

            // A cancelled booking frees the seat it occupied; without this the class
            // stays "full" forever after a single cancellation.
            var workoutClass = _db.WorkoutClasses.FirstOrDefault(c => c.Id == booking.ClassId);
            if (workoutClass != null && workoutClass.EnrolledCount > 0)
            {
                workoutClass.EnrolledCount--;
            }

            _db.SaveChanges();
            _logger.LogInformation(
                "Booking {BookingId} cancelled: the seat in class {ClassId} is free again",
                booking.Id, booking.ClassId);
            return true;
        }
    }
}


