namespace FitGym.Models
{
    /// <summary>
    /// Everything the reception desk needs about one member in a single call:
    /// the subscriptions, the bookings with the class they belong to, the attendance
    /// records and the totals that would otherwise need four separate queries.
    /// </summary>
    public class MemberHistory
    {
        public int MemberId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public List<SubscriptionSummary> Subscriptions { get; set; } = new();
        public List<BookingSummary> Bookings { get; set; } = new();
        public List<AttendanceSummary> Attendance { get; set; } = new();
        public MemberTotals Totals { get; set; } = new();
    }

    public class SubscriptionSummary
    {
        public int Id { get; set; }
        public int PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class BookingSummary
    {
        public int Id { get; set; }
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public DateTime Schedule { get; set; }
        public DateTime BookedAt { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class AttendanceSummary
    {
        public int Id { get; set; }
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public DateTime CheckedInAt { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class MemberTotals
    {
        public int PaymentsCount { get; set; }
        public decimal PaidTotal { get; set; }
        public int ActiveBookings { get; set; }
        public int AttendedCount { get; set; }
    }
}