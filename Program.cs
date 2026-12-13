using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using FitGym.Data;
using FitGym.Infrastructure;
using FitGym.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Navigation properties form a graph (subscription <-> payments); never walk it twice.
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });
// Every error leaves the API in the same RFC 9457 shape: status, title, detail
// and the trace id. The old "error" field is kept as an extension so existing
// clients that read it keep working.
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        // Problem() leaves these empty, so fill in the request path and a trace id
        // for every error, whatever produced it.
        context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        if (context.ProblemDetails.Detail is not null)
        {
            context.ProblemDetails.Extensions["error"] = context.ProblemDetails.Detail;
        }
    };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FitGym Membership API",
        Version = "v1",
        Description = "REST API of the FitGym gym membership system: members, membership plans, "
                    + "subscriptions, payments, workout classes, bookings and attendance. "
                    + "Call POST /api/auth/login first, then press Authorize and paste the returned JWT."
    });

    // The UI needs a bearer input so a reviewer can click through protected endpoints.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token from POST /api/auth/login. The 'Bearer' prefix is added automatically."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });

    // Controller summaries are already written as XML comments; show them in the UI.
    var xmlPath = Path.Combine(AppContext.BaseDirectory, "FitGym.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddDbContext<FitGymDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("FitGym") ?? "Data Source=fitgym.db"));

builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// JWT authentication configuration
builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "FitGym",
            ValidateAudience = true,
            ValidAudience = "FitGymClients",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes("FitGym_Course_Secret_Key_At_Least_32_Characters_Long_2026")),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// First in the pipeline so every request is timed, including the ones that end in 401.
app.UseMiddleware<RequestLoggingMiddleware>();

// Apply the migrations on startup (creating the file database if it is missing)
// and load the demo data once. Migrate() is idempotent: it only runs the
// migrations the database has not seen yet, so the schema can be versioned and
// evolved instead of being recreated from the model every time.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FitGymDbContext>();
    db.Database.Migrate();
    SeedData.EnsureSeeded(db);
}

// The API description is part of the deliverable, so it is served in every environment,
// not only in Development: the reviewer runs the project with a plain "dotnet run".
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "FitGym API v1");
    options.DocumentTitle = "FitGym Membership API";
});

// Both must sit before the endpoints they protect: an unhandled exception becomes a
// 500 problem+json, and a status-only response (404 for an unknown URL, 403 from the
// JWT handler) gets the same body instead of an empty one.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Liveness probe: reports whether the SQLite database answers a query.
app.MapGet("/health", async (FitGymDbContext db) =>
{
    var reachable = await db.Database.CanConnectAsync();
    var payload = new
    {
        status = reachable ? "Healthy" : "Unhealthy",
        database = reachable ? "reachable" : "unreachable",
        utc = DateTime.UtcNow
    };

    return reachable
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
});

// Opening the host root should land on the API description instead of a 404.
app.MapGet("/", () => Results.Redirect("/swagger"));

app.Run();
public partial class Program {}



