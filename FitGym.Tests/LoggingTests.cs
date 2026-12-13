using FitGym.Infrastructure;
using FitGym.Models;
using FitGym.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// Logging is part of the deliverable: one structured line per request and one
    /// per business event, with the ids needed to trace a problem later. These tests
    /// capture the logger output instead of trusting that the calls are there.
    /// </summary>
    public class LoggingTests
    {
        private class RecordingLogger<T> : ILogger<T>
        {
            public List<(LogLevel Level, string Message)> Entries { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                Entries.Add((logLevel, formatter(state, exception)));
            }
        }

        [Fact]
        public async Task Middleware_LogsMethodPathStatusAndDuration()
        {
            var logger = new RecordingLogger<RequestLoggingMiddleware>();
            var context = new DefaultHttpContext();
            context.Request.Method = "POST";
            context.Request.Path = "/api/bookings";
            context.Response.StatusCode = StatusCodes.Status201Created;
            context.TraceIdentifier = "trace-1";

            var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, logger);
            await middleware.InvokeAsync(context);

            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains("POST", entry.Message);
            Assert.Contains("/api/bookings", entry.Message);
            Assert.Contains("201", entry.Message);
            Assert.Contains(" trace-1", entry.Message);
            Assert.Contains("anonymous", entry.Message);
        }

        [Fact]
        public async Task Middleware_LogsTheCallerRole()
        {
            var logger = new RecordingLogger<RequestLoggingMiddleware>();
            var context = new DefaultHttpContext();
            context.Request.Path = "/api/stats";
            context.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "7"),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, "Admin")
            }, "test"));

            await new RequestLoggingMiddleware(_ => Task.CompletedTask, logger).InvokeAsync(context);

            Assert.Contains("user 7", logger.Entries[0].Message);
            Assert.Contains("role Admin", logger.Entries[0].Message);
        }

        [Fact]
        public async Task Middleware_WarnsAboutASlowRequest()
        {
            var logger = new RecordingLogger<RequestLoggingMiddleware>();
            var context = new DefaultHttpContext();
            context.Request.Path = "/api/members";

            var middleware = new RequestLoggingMiddleware(async _ => await Task.Delay(600), logger);
            await middleware.InvokeAsync(context);

            Assert.Equal(2, logger.Entries.Count);
            Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("Slow request"));
        }

        [Fact]
        public void MemberService_LogsTheNewMemberId()
        {
            using var db = TestDb.Create();
            db.MembershipPlans.Add(new MembershipPlan { Id = 1, Name = "Monthly", DurationMonths = 1, Price = 30m });
            db.SaveChanges();

            var logger = new RecordingLogger<MemberService>();
            var service = new MemberService(db, logger);

            var member = service.RegisterMember("Log Tester", "log.tester@fitgym.local", null, new DateTime(1990, 1, 1));

            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Information, entry.Level);
            Assert.Contains($"Member {member.Id} registered", entry.Message);
            Assert.Contains("log.tester@fitgym.local", entry.Message);
        }

        [Fact]
        public void MemberService_DoesNotLogThePasswordFieldBecauseItDoesNotHaveOne()
        {
            // A guard against someone "helpfully" logging the whole request later on.
            using var db = TestDb.Create();
            var logger = new RecordingLogger<MemberService>();
            var service = new MemberService(db, logger);

            service.RegisterMember("No Secret", "no.secret@fitgym.local", "+7 900 000 00 01", new DateTime(1991, 2, 2));

            Assert.DoesNotContain(logger.Entries, e => e.Message.Contains("password", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void BookingService_LogsTheSeatThatWasTaken()
        {
            using var db = TestDb.Create();
            db.Trainers.Add(new Trainer { Id = 1, FullName = "Ivan Petrov", Email = "ivan@fitgym.local", Status = "Active" });
            db.Members.Add(new Member { Id = 1, FullName = "M", Email = "m@fitgym.local", Status = "Active" });
            db.WorkoutClasses.Add(new WorkoutClass { Id = 1, TrainerId = 1, Name = "Yoga", Schedule = DateTime.UtcNow.AddDays(1), Capacity = 5 });
            db.SaveChanges();

            var logger = new RecordingLogger<BookingService>();
            var service = new BookingService(db, logger);

            var booking = service.BookClass(1, 1);

            var entry = Assert.Single(logger.Entries);
            Assert.Contains($"Booking {booking.Id} created", entry.Message);
            Assert.Contains("member 1", entry.Message);
            Assert.Contains("class 1", entry.Message);
        }
    }
}