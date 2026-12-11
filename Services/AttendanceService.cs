using FitGym.Data;
using FitGym.Models;

namespace FitGym.Services
{
    public class AttendanceService : IAttendanceService
    {
        private readonly FitGymDbContext _db;

        public AttendanceService(FitGymDbContext db)
        {
            _db = db;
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
            return attendance;
        }
    }
}
