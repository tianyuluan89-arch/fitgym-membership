using FitGym.Data;
using FitGym.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitGym.Services
{
    public class AttendanceService : IAttendanceService
    {
        private readonly FitGymDbContext _db;
        private readonly ILogger<AttendanceService> _logger;

        public AttendanceService(FitGymDbContext db, ILogger<AttendanceService>? logger = null)
        {
            _db = db;
            _logger = logger ?? NullLogger<AttendanceService>.Instance;
        }

        public void SeedAttendance(Attendance a)
        {
            if (!_db.Attendances.Any(x => x.Id == a.Id))
            {
                _db.Attendances.Add(a);
                _db.SaveChanges();
            }
        }

        public Attendance CheckIn(int memberId, int classId)
        {
            // Without this check a wrong class id ends up as a foreign key error and a 500.
            if (!_db.WorkoutClasses.Any(c => c.Id == classId))
            {
                throw new InvalidOperationException("CLASS_NOT_FOUND");
            }

            // Reject duplicate check-in for the same member and class (HTTP 409 mapped by controller)
            var alreadyCheckedIn = _db.Attendances.Any(a =>
                a.MemberId == memberId &&
                a.ClassId == classId &&
                a.Status == "Present");
            if (alreadyCheckedIn)
            {
                throw new InvalidOperationException("ALREADY_CHECKED_IN");
            }

            var attendance = new Attendance
            {
                MemberId = memberId,
                ClassId = classId,
                CheckedInAt = DateTime.UtcNow,
                Status = "Present"
            };
            _db.Attendances.Add(attendance);
            _db.SaveChanges();

            _logger.LogInformation(
                "Member {MemberId} checked in to class {ClassId} (attendance {AttendanceId})",
                memberId, classId, attendance.Id);
            return attendance;
        }
    }
}
