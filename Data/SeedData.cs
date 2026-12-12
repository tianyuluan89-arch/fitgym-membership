using FitGym.Models;

namespace FitGym.Data
{
    /// <summary>
    /// Creates the demo data the API is expected to serve on a fresh database:
    /// two trainers, two membership plans, five scheduled classes and one demo member.
    /// </summary>
    public static class SeedData
    {
        public static void EnsureSeeded(FitGymDbContext db)
        {
            EnsureDemoData(db);
            EnsureAccounts(db);
        }

        /// <summary>
        /// Demo credentials for the course. Passwords are hashed before they are stored;
        /// these four accounts cover every role the API uses.
        /// </summary>
        private static void EnsureAccounts(FitGymDbContext db)
        {
            if (db.UserAccounts.Any())
            {
                return;
            }

            db.UserAccounts.AddRange(
                new UserAccount
                {
                    Id = 1,
                    Email = "demo@fitgym.local",
                    PasswordHash = Services.PasswordHasher.Hash("Demo1234!"),
                    Role = "Member",
                    MemberId = 1
                },
                new UserAccount
                {
                    Id = 2,
                    Email = "reception@fitgym.local",
                    PasswordHash = Services.PasswordHasher.Hash("Reception1234!"),
                    Role = "Receptionist"
                },
                new UserAccount
                {
                    Id = 3,
                    Email = "trainer@fitgym.local",
                    PasswordHash = Services.PasswordHasher.Hash("Trainer1234!"),
                    Role = "Trainer"
                },
                new UserAccount
                {
                    Id = 4,
                    Email = "admin@fitgym.local",
                    PasswordHash = Services.PasswordHasher.Hash("Admin1234!"),
                    Role = "Admin"
                });

            db.SaveChanges();
        }

        private static void EnsureDemoData(FitGymDbContext db)
        {
            if (db.Trainers.Any())
            {
                return;
            }

            db.Trainers.AddRange(
                new Trainer
                {
                    Id = 1,
                    FullName = "Ivan Petrov",
                    Email = "ivan.petrov@fitgym.local",
                    Specialty = "Strength training",
                    HireDate = new DateTime(2023, 9, 1),
                    Status = "Active"
                },
                new Trainer
                {
                    Id = 2,
                    FullName = "Anna Smirnova",
                    Email = "anna.smirnova@fitgym.local",
                    Specialty = "Yoga and stretching",
                    HireDate = new DateTime(2024, 2, 12),
                    Status = "Active"
                });

            db.MembershipPlans.AddRange(
                new MembershipPlan
                {
                    Id = 1,
                    Name = "Monthly",
                    DurationMonths = 1,
                    Price = 30m,
                    MaxMonthlyBookings = 8
                },
                new MembershipPlan
                {
                    Id = 2,
                    Name = "Quarterly",
                    DurationMonths = 3,
                    Price = 80m,
                    MaxMonthlyBookings = 12
                });

            var start = DateTime.UtcNow.Date.AddDays(1);
            db.WorkoutClasses.AddRange(
                new WorkoutClass { Id = 1, TrainerId = 1, Name = "Morning Yoga", Schedule = start.AddHours(7), Capacity = 10, EnrolledCount = 0 },
                new WorkoutClass { Id = 2, TrainerId = 1, Name = "Strength Basics", Schedule = start.AddHours(9), Capacity = 12, EnrolledCount = 0 },
                new WorkoutClass { Id = 3, TrainerId = 2, Name = "Pilates", Schedule = start.AddDays(1).AddHours(18), Capacity = 15, EnrolledCount = 0 },
                new WorkoutClass { Id = 4, TrainerId = 2, Name = "Evening Stretch", Schedule = start.AddDays(2).AddHours(19), Capacity = 20, EnrolledCount = 0 },
                new WorkoutClass { Id = 5, TrainerId = 1, Name = "Functional Circuit", Schedule = start.AddDays(3).AddHours(8), Capacity = 8, EnrolledCount = 0 });

            db.Members.Add(new Member
            {
                Id = 1,
                FullName = "Demo Member",
                Email = "demo@fitgym.local",
                Phone = "+7 900 000 00 00",
                DateOfBirth = new DateTime(1999, 5, 20),
                RegisteredAt = DateTime.UtcNow,
                Status = "Active"
            });

            db.SaveChanges();
        }
    }
}