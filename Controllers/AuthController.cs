using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGym.Models;
using FitGym.Services;

namespace FitGym.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IMemberService _memberService;
        private readonly ITokenService _tokenService;

        public AuthController(IMemberService memberService, ITokenService tokenService)
        {
            _memberService = memberService;
            _tokenService = tokenService;
        }

        /// <summary>
        /// Register a new member and return an authentication token.
        /// POST: api/auth/register
        /// </summary>
        [HttpPost("register")]
        [AllowAnonymous]
        public ActionResult<string> Register(RegisterRequest request)
        {
            try
            {
                var member = _memberService.RegisterMember(
                    request.FullName, request.Email, request.Phone, request.DateOfBirth);
                var token = _tokenService.CreateToken(member.Id, "Member");
                return Ok(new { token });
            }
            catch (InvalidOperationException ex) when (ex.Message == "DUPLICATE_EMAIL")
            {
                return Conflict(new { error = "Email is already registered." });
            }
        }

        /// <summary>
        /// Login and return an authentication token (simple credentials check for the course).
        /// POST: api/auth/login
        /// </summary>
        /// <remarks>
        /// The token carries the role passed in the request, so every role-based rule in the API
        /// can be demonstrated: Member (default), Trainer, Receptionist or Admin.
        /// </remarks>
        [HttpPost("login")]
        [AllowAnonymous]
        public ActionResult<string> Login(LoginRequest request)
        {
            var knownRoles = new[] { "Member", "Trainer", "Receptionist", "Admin" };
            var requested = string.IsNullOrWhiteSpace(request.Role) ? "Member" : request.Role.Trim();

            var role = knownRoles.FirstOrDefault(r => r.Equals(requested, StringComparison.OrdinalIgnoreCase));
            if (role is null)
            {
                return BadRequest(new { error = "Unknown role. Use Member, Trainer, Receptionist or Admin." });
            }

            // Simplified login for the course; real password hashing is out of scope
            var token = _tokenService.CreateToken(request.UserId, role);
            return Ok(new { token, role });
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

        [Phone]
        [StringLength(30)]
        public string? Phone { get; set; }

        public DateTime DateOfBirth { get; set; }
    }

    public class LoginRequest
    {
        public int UserId { get; set; }

        /// <summary>
        /// Role to put into the token: Member (default), Trainer, Receptionist or Admin.
        /// </summary>
        public string? Role { get; set; }
    }
}

