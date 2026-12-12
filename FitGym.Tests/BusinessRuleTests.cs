using FitGym.Data;
using FitGym.Models;
using FitGym.Services;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// Regression tests for the rules that were fixed after the first review:
    /// a cancellation must free the seat, an unknown plan must not create a broken
    /// subscription, expired subscriptions must be closed, and payments must be positive.
    /// </summary>
    public class BusinessRuleTests
    {
        // Seeds the minimum rows the foreign keys require.
        private static FitGymDbContext SeedBasics()
        {
            var db = TestDb.Create();

            db.Trainers.Add(new Trainer
            {
                Id = 1,
                FullName = "Trainer One",
                Email = "trainer1@fitgym.local",
                HireDate = new DateTime(2024, 1, 1),
                Status = "Active"
            });

            db.Members.Add(new Member
            {
                Id = 1,
                FullName = "Member One",
                Email = "member1@fitgym.local",
                DateOfBirth = new DateTime(1995, 5, 5),
                RegisteredAt = new DateTime(2026, 1, 1),
                Status = "Active"
            });

            db.MembershipPlans.Add(new MembershipPlan
            {
                Id = 1,
                Name = "Monthly",
                DurationMonths = 1,
                Price = 30m,
                MaxMonthlyBookings = 8
            });

            db.SaveChanges();
            return db;
        }

        // Cancelling a booking gives the seat back to the class.
        [Fact]
        public void CancelBooking_FreesTheSeat()
        {
            using var db = SeedBasics();
            var service = new BookingService(db);

            service.SeedClass(new WorkoutClass
            {
                Id = 1,
                TrainerId = 1,
                Name = "Yoga",
                Schedule = DateTime.UtcNow.AddDays(1),
                Capacity = 1,
                EnrolledCount = 0
            });

            var booking = service.BookClass(1, 1);
            Assert.Equal(1, db.WorkoutClasses.Single(c => c.Id == 1).EnrolledCount);

            Assert.True(service.CancelBooking(booking.Id));
            Assert.Equal(0, db.WorkoutClasses.Single(c => c.Id == 1).EnrolledCount);

            // With the seat released, the class can be booked again.
            var second = service.BookClass(1, 1);
            Assert.Equal("Booked", second.Status);
        }

        // A cancellation that was already processed must not lower the counter twice.
        [Fact]
        public void CancelBooking_SecondCall_DoesNotFreeTheSeatTwice()
        {
            using var db = SeedBasics();
            var service = new BookingService(db);

            service.SeedClass(new WorkoutClass
            {
                Id = 1,
                TrainerId = 1,
                Name = "Yoga",
                Schedule = DateTime.UtcNow.AddDays(1),
                Capacity = 2,
                EnrolledCount = 0
            });

            var booking = service.BookClass(1, 1);
            Assert.True(service.CancelBooking(booking.Id));
            Assert.False(service.CancelBooking(booking.Id));
            Assert.Equal(0, db.WorkoutClasses.Single(c => c.Id == 1).EnrolledCount);
        }

        // An unknown plan is reported instead of creating a subscription with a dangling key.
        [Fact]
        public void CreateSubscription_UnknownPlan_ThrowsPlanNotFound()
        {
            using var db = SeedBasics();
            var service = new SubscriptionService(db);

            var ex = Assert.Throws<InvalidOperationException>(() => service.CreateSubscription(1, 999));
            Assert.Equal("PLAN_NOT_FOUND", ex.Message);
            Assert.Empty(db.Subscriptions);
        }

        // An unknown member is reported instead of violating the foreign key.
        [Fact]
        public void CreateSubscription_UnknownMember_ThrowsMemberNotFound()
        {
            using var db = SeedBasics();
            var service = new SubscriptionService(db);

            var ex = Assert.Throws<InvalidOperationException>(() => service.CreateSubscription(999, 1));
            Assert.Equal("MEMBER_NOT_FOUND", ex.Message);
        }

        // A subscription keeps its length from the plan.
        [Fact]
        public void CreateSubscription_UsesThePlanDuration()
        {
            using var db = SeedBasics();
            var service = new SubscriptionService(db);

            var subscription = service.CreateSubscription(1, 1);

            Assert.Equal("Pending", subscription.Status);
            Assert.Equal(subscription.StartDate.AddMonths(1), subscription.EndDate);
        }

        // Asking for the active subscription closes the ones that ran out.
        [Fact]
        public void GetActiveSubscription_ClosesExpiredOnes()
        {
            using var db = SeedBasics();
            var service = new SubscriptionService(db);

            db.Subscriptions.Add(new Subscription
            {
                Id = 1,
                MemberId = 1,
                PlanId = 1,
                StartDate = DateTime.UtcNow.AddMonths(-2),
                EndDate = DateTime.UtcNow.AddDays(-1),
                Status = "Active"
            });
            db.SaveChanges();

            var active = service.GetActiveSubscription(1);

            Assert.Null(active);
            Assert.Equal("Expired", db.Subscriptions.Single(s => s.Id == 1).Status);
        }

        // A live subscription is returned and left untouched.
        [Fact]
        public void GetActiveSubscription_ReturnsTheLiveOne()
        {
            using var db = SeedBasics();
            var service = new SubscriptionService(db);

            db.Subscriptions.Add(new Subscription
            {
                Id = 1,
                MemberId = 1,
                PlanId = 1,
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(30),
                Status = "Active"
            });
            db.SaveChanges();

            var active = service.GetActiveSubscription(1);

            Assert.NotNull(active);
            Assert.Equal("Active", db.Subscriptions.Single(s => s.Id == 1).Status);
        }

        // A payment of zero or less is refused before anything is written.
        [Fact]
        public void RecordPayment_NonPositiveAmount_ThrowsInvalidAmount()
        {
            using var db = SeedBasics();
            var service = new PaymentService(db);

            db.Subscriptions.Add(new Subscription
            {
                Id = 1,
                MemberId = 1,
                PlanId = 1,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddMonths(1),
                Status = "Pending"
            });
            db.SaveChanges();

            var ex = Assert.Throws<InvalidOperationException>(() => service.RecordPayment(1, 0m, "Card"));
            Assert.Equal("INVALID_AMOUNT", ex.Message);
            Assert.Empty(db.Payments);
        }

        // Checking in to a class that does not exist is reported, not a foreign key error.
        [Fact]
        public void CheckIn_UnknownClass_ThrowsClassNotFound()
        {
            using var db = SeedBasics();
            var service = new AttendanceService(db);

            var ex = Assert.Throws<InvalidOperationException>(() => service.CheckIn(1, 999));
            Assert.Equal("CLASS_NOT_FOUND", ex.Message);
        }
    }
}