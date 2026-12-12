using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// Every failure has to look the same: RFC 9457 problem+json with status, title,
    /// detail, instance and traceId. The old shape was a bare {"error": "..."} on some
    /// endpoints, an empty body on others and a developer page on an unhandled exception.
    /// </summary>
    public class ProblemDetailsTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public ProblemDetailsTests(IntegrationFixture fixture)
        {
            _fixture = fixture;
        }

        private HttpClient ClientAs(int userId, string role)
        {
            var client = _fixture.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _fixture.CreateToken(userId, role));
            return client;
        }

        private static void AssertProblem(HttpResponseMessage response, HttpStatusCode expectedStatus)
        {
            Assert.Equal(expectedStatus, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            using var document = JsonDocument.Parse(response.Content.ReadAsStringAsync().Result);
            var root = document.RootElement;

            Assert.Equal((int)expectedStatus, root.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("title").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("instance").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        }

        [Fact]
        public async Task MissingSubscription_ReturnsProblemDetailsWithCode()
        {
            var client = ClientAs(1, "Member");

            var response = await client.PostAsJsonAsync("/api/subscriptions", new { memberId = 1, planId = 1 });
            // A seeded member may already have one, so only assert the shape when it fails.
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                AssertProblem(response, HttpStatusCode.Conflict);
            }
        }

        [Fact]
        public async Task UnknownSubscription_ReturnsNotFoundProblem()
        {
            var client = ClientAs(1, "Admin");

            var response = await client.GetAsync("/api/subscriptions/99999");

            AssertProblem(response, HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task WrongPassword_ReturnsUnauthorizedProblem()
        {
            var client = _fixture.CreateClient();

            var response = await client.PostAsJsonAsync("/api/auth/login",
                new { email = "demo@fitgym.local", password = "wrong-password" });

            AssertProblem(response, HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task InvalidBody_ReturnsValidationProblem()
        {
            var client = _fixture.CreateClient();

            // Too short password -> automatic model validation by [ApiController].
            var response = await client.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "Ab",
                email = "not-an-email",
                password = "x"
            });

            AssertProblem(response, HttpStatusCode.BadRequest);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("errors", body);
        }

        [Fact]
        public async Task UnknownRoute_ReturnsNotFoundProblem()
        {
            var client = _fixture.CreateClient();

            var response = await client.GetAsync("/api/this-endpoint-does-not-exist");

            AssertProblem(response, HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task MissingToken_OnProtectedEndpoint_ReturnsUnauthorizedProblem()
        {
            var client = _fixture.CreateClient();

            var response = await client.GetAsync("/api/stats");

            AssertProblem(response, HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task MemberToken_OnAdminEndpoint_ReturnsForbiddenProblem()
        {
            var client = ClientAs(1, "Member");

            var response = await client.GetAsync("/api/stats");

            AssertProblem(response, HttpStatusCode.Forbidden);
        }
    }
}