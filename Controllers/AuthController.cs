using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        /// <summary>
        /// Register a new member and return an authentication token.
        /// POST: api/auth/register
        /// </summary>
        /// <remarks>
        /// The password is stored as a PBKDF2 hash, never in plain text.
        /// </remarks>
        [HttpPost("register")]
        [AllowAnonymous]
        public ActionResult<string> Register(RegisterRequest request)
        {
            try
            {
                var token = _authService.Register(
                    request.FullName, request.Email, request.Password, request.Phone, request.DateOfBirth);
                return Ok(new { token });
            }
            catch (InvalidOperationException ex) when (ex.Message == "DUPLICATE_EMAIL")
            {
                return Problem(detail: "Email is already registered.", statusCode: StatusCodes.Status409Conflict, title: "Conflict");
            }
        }

        /// <summary>
        /// Login with an email and a password and return a token.
        /// POST: api/auth/login
        /// </summary>
        /// <remarks>
        /// Seeded demo accounts: demo@fitgym.local / Demo1234! (Member),
        /// reception@fitgym.local / Reception1234!, trainer@fitgym.local / Trainer1234!,
        /// admin@fitgym.local / Admin1234!. A wrong password and an unknown email get the
        /// same 401 answer.
        /// </remarks>
        [HttpPost("login")]
        [AllowAnonymous]
        public ActionResult<string> Login(LoginRequest request)
        {
            var result = _authService.Login(request.Email, request.Password);
            if (result is null)
            {
                return Problem(detail: "Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized");
            }

            return Ok(new { token = result.Token, role = result.Role });
        }
    }

    public class RegisterRequest
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(72, MinimumLength = 8, ErrorMessage = "The password must be 8 to 72 characters long.")]
        public string Password { get; set; } = string.Empty;

        [Phone]
        [StringLength(30)]
        public string? Phone { get; set; }

        public DateTime DateOfBirth { get; set; }
    }

    public class LoginRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }
}
