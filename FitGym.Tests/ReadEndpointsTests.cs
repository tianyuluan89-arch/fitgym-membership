using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// Reading subscriptions and payments. Both tables could only be written before:
    /// a receptionist could take money but never look at what had been taken, and a
    /// member could not see their own history. The tests also pin down the ownership
    /// rule, because a list endpoint is where personal data leaks by accident.
    /// </summary>
    public class ReadEndpointsTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public ReadEndpointsTests(IntegrationFixture fixture)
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

        /// <summary>
        /// Registers a second member so the tests can prove that one member never sees
        /// the rows of another. The email is unique per call, so the shared fixture
        /// database does not reject the registration as a duplicate.
        /// </summary>
        private async Task<int> RegisterMemberAsync(string email)
        {
            var anonymous = _fixture.CreateClient();
            var created = await anonymous.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "Second Member",
                email,
                password = "Second1234!",
                phone = "+7 900 000 00 01",
                dateOfBirth = "1998-03-04T00:00:00Z"
            });
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);

            var admin = ClientFor(4, "Admin");
            var page = await ReadJson(await admin.GetAsync("/api/members?pageSize=100"));
            foreach (var item in page.GetProperty("items").EnumerateArray())
            {
                if (item.GetProperty("email").GetString() == email)
                {
                    return item.GetProperty("id").GetInt32();
                }
            }
            throw new InvalidOperationException("The registered member is missing from the member list.");
        }

        private async Task<int> CreateSubscriptionAsync(HttpClient client, int memberId)
        {
            var response = await client.PostAsJsonAsync("/api/subscriptions", new { memberId, planId = 1 });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await ReadJson(response)).GetProperty("id").GetInt32();
        }

        private async Task PayAsync(HttpClient client, int subscriptionId)
        {
            var response = await client.PostAsJsonAsync("/api/payments", new
            {
                subscriptionId,
                amount = 30m,
                method = "Card"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        /// <summary>
        /// One subscription and one payment for the demo member and one for a fresh
        /// member, which is the smallest data set that makes a scoping test honest.
        /// </summary>
        private async Task<(int OwnSubscriptionId, int OtherSubscriptionId, int OtherMemberId)> SeedTwoMembersAsync()
        {
            var admin = ClientFor(4, "Admin");
            var otherMemberId = await RegisterMemberAsync($"second-{Guid.NewGuid():N}@fitgym.local");

            var ownSubscriptionId = await CreateSubscriptionAsync(admin, memberId: 1);
            var otherSubscriptionId = await CreateSubscriptionAsync(admin, otherMemberId);

            await PayAsync(admin, ownSubscriptionId);
            await PayAsync(admin, otherSubscriptionId);

            return (ownSubscriptionId, otherSubscriptionId, otherMemberId);
        }

        [Fact]
        public async Task Subscriptions_MemberSeesOnlyOwnRows()
        {
            await SeedTwoMembersAsync();
            var member = ClientFor(1, "Member");
            var admin = ClientFor(4, "Admin");

            var own = await ReadJson(await member.GetAsync("/api/subscriptions?pageSize=100"));
            var all = await ReadJson(await admin.GetAsync("/api/subscriptions?pageSize=100"));

            Assert.True(own.GetProperty("totalCount").GetInt32() < all.GetProperty("totalCount").GetInt32());
            foreach (var item in own.GetProperty("items").EnumerateArray())
            {
                Assert.Equal(1, item.GetProperty("memberId").GetInt32());
            }
        }

        [Fact]
        public async Task Subscriptions_MemberAskingForAnotherMember_IsForbidden()
        {
            var (_, _, otherMemberId) = await SeedTwoMembersAsync();
            var member = ClientFor(1, "Member");

            var response = await member.GetAsync($"/api/subscriptions?memberId={otherMemberId}");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Subscriptions_StatusFilter_ReturnsOnlyThatStatus()
        {
            await SeedTwoMembersAsync();
            var admin = ClientFor(4, "Admin");

            var root = await ReadJson(await admin.GetAsync("/api/subscriptions?status=Active&pageSize=100"));

            Assert.True(root.GetProperty("totalCount").GetInt32() > 0);
            foreach (var item in root.GetProperty("items").EnumerateArray())
            {
                Assert.Equal("Active", item.GetProperty("status").GetString());
            }
        }

        [Fact]
        public async Task Subscriptions_ActiveOfAnotherMember_IsForbidden()
        {
            var (_, _, otherMemberId) = await SeedTwoMembersAsync();
            var member = ClientFor(1, "Member");

            var response = await member.GetAsync($"/api/subscriptions/active/{otherMemberId}");

            // Before the ownership check this returned the other member's plan and dates.
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Payments_MemberSeesOnlyOwnRows()
        {
            await SeedTwoMembersAsync();
            var member = ClientFor(1, "Member");
            var admin = ClientFor(4, "Admin");

            var own = await ReadJson(await member.GetAsync("/api/payments?pageSize=100"));
            var all = await ReadJson(await admin.GetAsync("/api/payments?pageSize=100"));

            Assert.True(own.GetProperty("totalCount").GetInt32() < all.GetProperty("totalCount").GetInt32());
            Assert.True(own.GetProperty("totalCount").GetInt32() > 0);
        }

        [Fact]
        public async Task Payments_MemberAskingForAnotherMember_IsForbidden()
        {
            var (_, _, otherMemberId) = await SeedTwoMembersAsync();
            var member = ClientFor(1, "Member");

            var response = await member.GetAsync($"/api/payments?memberId={otherMemberId}");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Payments_SubscriptionFilter_ReturnsOnlyThatSubscription()
        {
            var (ownSubscriptionId, _, _) = await SeedTwoMembersAsync();
            var admin = ClientFor(4, "Admin");

            var root = await ReadJson(await admin.GetAsync($"/api/payments?subscriptionId={ownSubscriptionId}&pageSize=100"));

            Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
            foreach (var item in root.GetProperty("items").EnumerateArray())
            {
                Assert.Equal(ownSubscriptionId, item.GetProperty("subscriptionId").GetInt32());
            }
        }

        [Fact]
        public async Task Payments_PageSizeAboveTheLimit_IsRejected()
        {
            var admin = ClientFor(4, "Admin");

            var response = await admin.GetAsync("/api/payments?pageSize=101");

            // The page size is capped so one call cannot ask the database for everything.
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
