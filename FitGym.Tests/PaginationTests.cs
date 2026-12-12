using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FitGym.Services;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// List endpoints return one page plus the numbers needed to page through the rest.
    /// They used to return every row, which does not survive a real dataset.
    /// </summary>
    public class PaginationTests : IClassFixture<IntegrationFixture>
    {
        private readonly IntegrationFixture _fixture;

        public PaginationTests(IntegrationFixture fixture)
        {
            _fixture = fixture;
        }

        private HttpClient AdminClient()
        {
            var client = _fixture.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _fixture.CreateToken(1, "Admin"));
            return client;
        }

        private static async Task<(int count, int page, int pageSize, int totalCount, int totalPages, bool hasNext, bool hasPrevious, List<int> ids)>
            ReadPage(HttpResponseMessage response)
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = document.RootElement;
            var ids = root.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToList();

            return (
                root.GetProperty("items").GetArrayLength(),
                root.GetProperty("page").GetInt32(),
                root.GetProperty("pageSize").GetInt32(),
                root.GetProperty("totalCount").GetInt32(),
                root.GetProperty("totalPages").GetInt32(),
                root.GetProperty("hasNext").GetBoolean(),
                root.GetProperty("hasPrevious").GetBoolean(),
                ids);
        }

        [Fact]
        public async Task Members_DefaultPage_HasPagingMetadata()
        {
            var client = AdminClient();

            var response = await client.GetAsync("/api/members");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await ReadPage(response);
            Assert.Equal(1, page.page);
            Assert.Equal(20, page.pageSize);
            Assert.True(page.totalCount >= page.count);
            Assert.Equal(page.totalPages, (int)Math.Ceiling(page.totalCount / 20.0));
            Assert.False(page.hasPrevious);
        }

        [Fact]
        public async Task Members_PageSizeOne_ReturnsOneItemAndCorrectTotalPages()
        {
            var client = AdminClient();

            var response = await client.GetAsync("/api/members?page=1&pageSize=1");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await ReadPage(response);
            Assert.Equal(1, page.count);
            Assert.Equal(1, page.pageSize);
            Assert.Equal(page.totalCount, page.totalPages);
        }

        [Fact]
        public async Task Members_ConsecutivePages_DoNotOverlap()
        {
            // This fixture has its own database, so make sure there is more than one page.
            var memberService = (MemberService)_fixture.GetService<IMemberService>();
            for (var i = 0; i < 3; i++)
            {
                try
                {
                    memberService.RegisterMember($"Pager {i}", $"pager{i}@fitgym.local", null, new DateTime(1990, 1, 1));
                }
                catch (InvalidOperationException)
                {
                    // Already registered by an earlier run in the same fixture.
                }
            }

            var client = AdminClient();

            var first = await ReadPage(await client.GetAsync("/api/members?page=1&pageSize=2"));
            var second = await ReadPage(await client.GetAsync("/api/members?page=2&pageSize=2"));

            Assert.Equal(2, first.count);
            Assert.Equal(2, second.page);
            Assert.True(second.hasPrevious);
            Assert.Empty(first.ids.Intersect(second.ids));
        }

        [Fact]
        public async Task Members_PagePastTheEnd_ReturnsEmptyPageWithTheSameTotal()
        {
            var client = AdminClient();

            var response = await client.GetAsync("/api/members?page=999&pageSize=20");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await ReadPage(response);
            Assert.Equal(0, page.count);
            Assert.True(page.totalCount > 0);
            Assert.False(page.hasNext);
        }

        [Fact]
        public async Task Members_PageSizeAboveTheLimit_ReturnsBadRequest()
        {
            var client = AdminClient();

            var response = await client.GetAsync("/api/members?pageSize=101");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task Members_ZeroPage_ReturnsBadRequest()
        {
            var client = AdminClient();

            var response = await client.GetAsync("/api/members?page=0");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task WorkoutClasses_ArePagedAndStillAnonymous()
        {
            var client = _fixture.CreateClient();

            var response = await client.GetAsync("/api/workout-classes?page=1&pageSize=2");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await ReadPage(response);
            Assert.Equal(1, page.page);
            Assert.Equal(2, page.pageSize);
            Assert.True(page.count <= 2);
            Assert.True(page.totalCount >= page.count);
            Assert.True(page.totalPages >= 1);
        }
    }
}
