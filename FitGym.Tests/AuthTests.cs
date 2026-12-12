using System.Net;
using System.Net.Http.Json;
using FitGym.Data;
using FitGym.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// Authentication now checks a real password hash instead of trusting the
    /// caller to name the user and the role, so these tests cover the whole
    /// register / login path through HTTP.
    /// </summary>
    public class AuthTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public AuthTests(IntegrationFixture fixture)
        {
            _fixture = fixture;
        }

        private static object LoginBody(string email, string password) => new { email, password };

        [Fact]
        public async Task Login_WithSeededCredentials_ReturnsTokenAndRole()
        {
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login", LoginBody("demo@fitgym.local", "Demo1234!"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.NotNull(body);
            Assert.False(string.IsNullOrWhiteSpace(body!.Token));
            Assert.Equal("Member", body.Role);
        }

        [Fact]
        public async Task Login_WithWrongPassword_ReturnsUnauthorized()
        {
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login", LoginBody("demo@fitgym.local", "not-the-password"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Login_WithUnknownEmail_ReturnsSameUnauthorizedAnswer()
        {
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login", LoginBody("nobody@fitgym.local", "Whatever1234!"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Login_WithRoleInBody_DoesNotGrantThatRole()
        {
            // The old implementation accepted { userId, role } and handed out any role asked for.
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login",
                new { email = "demo@fitgym.local", password = "Demo1234!", role = "Admin" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.Equal("Member", body!.Role);
        }

        [Fact]
        public async Task Register_CreatesMemberAndUsableToken()
        {
            var client = _fixture.CreateClient();
            const string email = "newcomer@fitgym.local";

            var response = await client.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "New Comer",
                email,
                password = "Secret1234!",
                phone = "+7 900 111 22 33",
                dateOfBirth = "1998-03-04"
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<TokenResponse>();
            Assert.False(string.IsNullOrWhiteSpace(body!.Token));

            // A member row and a linked account were created for the new address.
            var db = _fixture.GetService<FitGymDbContext>();
            var member = db.Members.AsNoTracking().First(m => m.Email == email);
            var account = db.UserAccounts.AsNoTracking().First(a => a.Email == email);
            Assert.Equal("Member", account.Role);
            Assert.Equal(member.Id, account.MemberId);

            // The password behind that account is the one the user typed.
            Assert.True(PasswordHasher.Verify("Secret1234!", account.PasswordHash));

            // And the returned token authenticates a member-only call.
            client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", body.Token);
            var subscriptions = await client.GetAsync("/api/subscriptions/my");
            Assert.NotEqual(HttpStatusCode.Unauthorized, subscriptions.StatusCode);

            // Registering the same address twice is a conflict, not a second account.
            var duplicate = await client.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "New Comer",
                email,
                password = "Secret1234!",
                dateOfBirth = "1998-03-04"
            });
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }

        [Fact]
        public async Task Register_WithShortPassword_ReturnsBadRequest()
        {
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "Short Password",
                email = "short@fitgym.local",
                password = "abc",
                dateOfBirth = "1998-03-04"
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public void PasswordIsStoredAsHash_NotPlainText()
        {
            var db = _fixture.GetService<FitGymDbContext>();
            var account = db.UserAccounts.AsNoTracking().First(a => a.Email == "demo@fitgym.local");

            Assert.NotEqual("Demo1234!", account.PasswordHash);
            Assert.DoesNotContain("Demo1234!", account.PasswordHash);
            Assert.StartsWith("100000.", account.PasswordHash);
            Assert.True(PasswordHasher.Verify("Demo1234!", account.PasswordHash));
            Assert.False(PasswordHasher.Verify("Demo1234", account.PasswordHash));
        }

        [Fact]
        public void PasswordHasher_ProducesDifferentHashesForSamePassword()
        {
            var first = PasswordHasher.Hash("Same1234!");
            var second = PasswordHasher.Hash("Same1234!");

            Assert.NotEqual(first, second);
            Assert.True(PasswordHasher.Verify("Same1234!", first));
            Assert.True(PasswordHasher.Verify("Same1234!", second));
        }

        private class LoginResponse
        {
            public string Token { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
        }

        private class TokenResponse
        {
            public string Token { get; set; } = string.Empty;
        }

        private class MemberResponse
        {
            public string Email { get; set; } = string.Empty;
        }
    }
}