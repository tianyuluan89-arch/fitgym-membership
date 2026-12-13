using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FitGym.Data;
using FitGym.Models;
using FitGym.Services;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// The endpoints that were missing while the API could only create things:
    /// listing bookings, changing a class, cancelling a class and reading a member's history.
    /// </summary>
    public class ApiSurfaceTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public ApiSurfaceTests(IntegrationFixture fixture)
        {
            _fixture = fixture;
        }

        private HttpClient ClientFor(int userId, string role)
        {
            var client = _fixture.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _fixture.CreateToken(userId, role));
            return client;
        }

        private static async Task<JsonElement> ReadJson(HttpResponseMessage response)
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return document.RootElement.Clone();
        }

        [Fact]
        public async Task Bookings_StatusFilter_ReturnsOnlyThatStatus()
        {
            var client = ClientFor(1, "Admin");

            var response = await client.GetAsync("/api/bookings?status=Booked&pageSize=50");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var root = await ReadJson(response);
            Assert.True(root.GetProperty("totalCount").GetInt32() >= 0);
            foreach (var item in root.GetProperty("items").EnumerateArray())
            {
                Assert.Equal("Booked", item.GetProperty("status").GetString());
            }
        }

        [Fact]
        public async Task Bookings_MemberAskingForAnotherMember_IsForbidden()
        {
            var client = ClientFor(1, "Member");

            var response = await client.GetAsync("/api/bookings?memberId=2");

            // Without this the endpoint would hand out the booking history of every member.
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Bookings_MemberWithoutFilter_SeesOnlyOwnRows()
        {
            var client = ClientFor(1, "Member");

            var response = await client.GetAsync("/api/bookings?pageSize=50");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var root = await ReadJson(response);
            foreach (var item in root.GetProperty("items").EnumerateArray())
            {
                Assert.Equal(1, item.GetProperty("memberId").GetInt32());
            }
        }

        [Fact]
        public async Task UpdateClass_ChangesNameAndCapacity()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedClass(new WorkoutClass
            {
                Id = 40,
                TrainerId = 1,
                Name = "Boxing",
                Schedule = DateTime.UtcNow.AddDays(5),
                Capacity = 12,
                EnrolledCount = 0
            });

            var client = ClientFor(1, "Admin");
            var payload = new
            {
                trainerId = 1,
                name = "Boxing basics",
                schedule = DateTime.UtcNow.AddDays(6),
                capacity = 10
            };

            var response = await client.PutAsync("/api/workout-classes/40",
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal("Boxing basics", body.GetProperty("name").GetString());
            Assert.Equal(10, body.GetProperty("capacity").GetInt32());
        }

        [Fact]
        public async Task UpdateClass_CapacityBelowEnrolled_ReturnsConflictWithCode()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedClass(new WorkoutClass
            {
                Id = 41,
                TrainerId = 1,
                Name = "Spinning",
                Schedule = DateTime.UtcNow.AddDays(7),
                Capacity = 8,
                EnrolledCount = 5
            });

            var client = ClientFor(1, "Admin");
            var payload = new
            {
                trainerId = 1,
                name = "Spinning",
                schedule = DateTime.UtcNow.AddDays(7),
                capacity = 3
            };

            var response = await client.PutAsync("/api/workout-classes/41",
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var body = await ReadJson(response);
            Assert.Equal("CAPACITY_BELOW_ENROLLED", body.GetProperty("code").GetString());
        }

        [Fact]
        public async Task DeleteClass_CancelsTheSeatsItHeld()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedClass(new WorkoutClass
            {
                Id = 42,
                TrainerId = 2,
                Name = "Cancelled by the club",
                Schedule = DateTime.UtcNow.AddDays(8),
                Capacity = 6,
                EnrolledCount = 1
            });
            bookingService.SeedBooking(new Booking
            {
                Id = 1000,
                MemberId = 1,
                ClassId = 42,
                BookedAt = DateTime.UtcNow.AddDays(-1),
                Status = "Booked"
            });

            var client = ClientFor(1, "Admin");

            var response = await client.DeleteAsync("/api/workout-classes/42");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            var bookings = await ReadJson(await client.GetAsync("/api/bookings?classId=42"));
            var item = bookings.GetProperty("items").EnumerateArray().Single();
            Assert.Equal("Cancelled", item.GetProperty("status").GetString());

            // The class itself stays in the table, marked as cancelled, so the booking above
            // still points at something that exists.
            var classes = await ReadJson(await client.GetAsync("/api/workout-classes?status=All&pageSize=100"));
            var row = classes.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == 42);
            Assert.Equal("Cancelled", row.GetProperty("status").GetString());
            Assert.Equal(0, row.GetProperty("enrolledCount").GetInt32());
        }

        [Fact]
        public async Task DeleteClass_WithAttendance_IsStillAllowed()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedClass(new WorkoutClass
            {
                Id = 43,
                TrainerId = 1,
                Name = "History keeper",
                Schedule = DateTime.UtcNow.AddDays(-3),
                Capacity = 6,
                EnrolledCount = 0
            });

            var db = _fixture.GetService<FitGymDbContext>();
            db.Attendances.Add(new Attendance
            {
                MemberId = 1,
                ClassId = 43,
                CheckedInAt = DateTime.UtcNow.AddDays(-3),
                Status = "Present"
            });
            db.SaveChanges();

            var client = ClientFor(1, "Admin");

            var response = await client.DeleteAsync("/api/workout-classes/43");

            // Cancelling keeps the row, so the attendance history survives; a real delete
            // would have hit the Restrict foreign key instead.
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        [Fact]
        public async Task BookClass_CancelledClass_ReturnsConflict()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedClass(new WorkoutClass
            {
                Id = 44,
                TrainerId = 1,
                Name = "Call off",
                Schedule = DateTime.UtcNow.AddDays(9),
                Capacity = 6,
                EnrolledCount = 0,
                Status = "Cancelled"
            });
            _fixture.SeedActiveSubscription(memberId: 1);

            var client = ClientFor(1, "Member");

            var response = await client.PostAsync("/api/workout-classes/44/book", null);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal("CLASS_CANCELLED", body.GetProperty("code").GetString());
        }

        [Fact]
        public async Task MemberHistory_ReturnsTotalsForStaff()
        {
            var client = ClientFor(1, "Admin");

            var response = await client.GetAsync("/api/members/1/history");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ReadJson(response);
            Assert.Equal(1, body.GetProperty("memberId").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("fullName").GetString()));
            Assert.True(body.GetProperty("totals").TryGetProperty("paidTotal", out _));
            Assert.True(body.TryGetProperty("bookings", out _));
        }

        [Fact]
        public async Task MemberHistory_MemberReadingSomebodyElse_IsForbidden()
        {
            var client = ClientFor(1, "Member");

            var response = await client.GetAsync("/api/members/2/history");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task MemberHistory_MemberReadingOwn_IsAllowed()
        {
            var client = ClientFor(1, "Member");

            var response = await client.GetAsync("/api/members/1/history");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}