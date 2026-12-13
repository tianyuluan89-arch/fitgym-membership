namespace FitGym.Models
{
    public class WorkoutClass
    {
        public int Id { get; set; }
        public int TrainerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime Schedule { get; set; }
        public int Capacity { get; set; }
        public int EnrolledCount { get; set; }

        /// <summary>
        /// Scheduled or Cancelled. A cancelled class keeps its row, so the bookings and the
        /// attendance that point at it still have something to point at.
        /// </summary>
        public string Status { get; set; } = "Scheduled";

        // Navigation properties
        public Trainer? Trainer { get; set; }
        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    }
}
