using System.Text.Json;
using FitGym.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FitGym.Tests
{
    /// <summary>
    /// The last line of defence: an exception nobody caught still has to leave the API
    /// as problem+json with a trace id, not as an empty 500 or a stack trace.
    /// </summary>
    public class ExceptionHandlerTests
    {
        private class FakeEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = "Production";
            public string ApplicationName { get; set; } = "FitGym.Tests";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        private static GlobalExceptionHandler Handler(string environment = "Production") =>
            new(NullLogger<GlobalExceptionHandler>.Instance, new FakeEnvironment { EnvironmentName = environment });

        [Fact]
        public async Task TryHandleAsync_WritesProblemDetailsWithTraceId()
        {
            var context = new DefaultHttpContext();
            context.Request.Path = "/api/members";
            context.TraceIdentifier = "trace-123";
            context.Response.Body = new MemoryStream();

            var handled = await Handler().TryHandleAsync(
                context, new InvalidOperationException("boom"), CancellationToken.None);

            Assert.True(handled);
            Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
            Assert.StartsWith("application/problem+json", context.Response.ContentType);

            context.Response.Body.Position = 0;
            using var document = await JsonDocument.ParseAsync(context.Response.Body);
            var root = document.RootElement;

            Assert.Equal(500, root.GetProperty("status").GetInt32());
            Assert.Equal("Internal server error", root.GetProperty("title").GetString());
            Assert.Equal("/api/members", root.GetProperty("instance").GetString());
            Assert.Equal("trace-123", root.GetProperty("traceId").GetString());
            // Production must not leak the exception message.
            Assert.DoesNotContain("boom", root.GetProperty("detail").GetString());
        }

        [Fact]
        public async Task TryHandleAsync_InDevelopment_KeepsTheExceptionMessage()
        {
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();

            await Handler("Development").TryHandleAsync(
                context, new InvalidOperationException("boom"), CancellationToken.None);

            context.Response.Body.Position = 0;
            using var document = await JsonDocument.ParseAsync(context.Response.Body);
            Assert.Contains("boom", document.RootElement.GetProperty("detail").GetString());
        }
    }
}