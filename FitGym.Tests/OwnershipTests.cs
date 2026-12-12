using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FitGym.Models;
using FitGym.Services;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// A member must not be able to touch another member's data just by sending
    /// somebody else's id, while staff keep working on behalf of any member.
    /// </summary>
    public class OwnershipTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public OwnershipTests(IntegrationFixture fixture)
        {
            _fixture = fixture;
        }

        // The seed creates member 1 only, so the tests that need a second
        // member create it once and reuse it by email.
        private int SecondMemberId()
        {
            var memberService = (MemberService)_fixture.GetService<IMemberService>();
            const string email = "second@fitgym.local";

            try
            {
                return memberService.RegisterMember("Second Member", email, null, new DateTime(1995, 1, 1)).Id;
            }
            catch (InvalidOperationException)
            {
                return memberService.GetAll().First(m => m.Email == email).Id;
            }
        }

        private HttpClient ClientAs(int userId, string role)
        {
            var client = _fixture.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _fixture.CreateToken(userId, role));
            return client;
        }

        // Member 1 tries to cancel the booking that belongs to member 2.
        [Fact]
        public async Task CancelAnotherMembersBooking_ReturnsForbidden()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedBooking(new Booking
            {
                Id = 1,
                MemberId = SecondMemberId(),
                ClassId = 1,
                BookedAt = DateTime.UtcNow,
                Status = "Booked"
            });

            var response = await ClientAs(1, "Member").DeleteAsync("/api/bookings/1/cancel");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Booked", bookingService.GetBooking(1)!.Status);
        }

        // Staff can cancel a booking on behalf of a member.
        [Fact]
        public async Task CancelForAMember_AsReceptionist_IsAllowed()
        {
            var bookingService = (BookingService)_fixture.GetService<IBookingService>();
            bookingService.SeedBooking(new Booking
            {
                Id = 2,
                MemberId = SecondMemberId(),
                ClassId = 1,
                BookedAt = DateTime.UtcNow,
                Status = "Booked"
            });

            var response = await ClientAs(1, "Receptionist").DeleteAsync("/api/bookings/2/cancel");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Cancelled", bookingService.GetBooking(2)!.Status);
        }

        // The member id in the body is ignored for a member: the token decides.
        [Fact]
        public async Task CreateSubscription_AsMember_UsesTheTokenIdentity()
        {
            var response = await ClientAs(1, "Member")
                .PostAsJsonAsync("/api/subscriptions", new { memberId = SecondMemberId(), planId = 1 });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.Content.ReadFromJsonAsync<Subscription>();
            Assert.NotNull(created);
            Assert.Equal(1, created!.MemberId);
        }

        // A member cannot pay for a subscription that belongs to somebody else.
        [Fact]
        public async Task RecordPayment_ForAnotherMembersSubscription_ReturnsForbidden()
        {
            var paymentService = (PaymentService)_fixture.GetService<IPaymentService>();
            paymentService.SeedSubscription(new Subscription
            {
                Id = 77,
                MemberId = SecondMemberId(),
                PlanId = 1,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddMonths(1),
                Status = "Pending"
            });

            var response = await ClientAs(1, "Member")
                .PostAsJsonAsync("/api/payments", new { subscriptionId = 77, amount = 30m, method = "Card" });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("Pending", paymentService.GetSubscription(77)!.Status);
        }
    }
}
