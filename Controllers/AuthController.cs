using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZoomRide.Core.DTOs;
using ZoomRide.Core.Interfaces;

namespace ZoomRide.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto registerDto)
        {
            var result = await _authService.RegisterAsync(registerDto);
            if (result == null)
                return BadRequest(new { message = "Registration failed. User may already exist." });

            return Ok(result);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto loginDto)
        {
            var result = await _authService.LoginAsync(loginDto);
            if (result == null)
                return Unauthorized(new { message = "Invalid email or password." });

            return Ok(result);
        }
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var userGuid = Guid.Parse(userId);
            var user = await context.Users.FindAsync(userGuid);
            
            if (user == null) 
            {
                // If this is the master admin or a valid user not yet in DB, create it
                var roleStr = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "Customer";
                user = new ZoomRide.Core.Entities.User
                {
                    Id = userGuid,
                    Name = dto.Name,
                    Email = dto.Email,
                    Phone = dto.Phone,
                    Role = Enum.Parse<ZoomRide.Core.Entities.UserRole>(roleStr),
                    PasswordHash = "MASTER_ADMIN_NO_HASH", // Placeholder for master accounts
                    IsActive = true
                };
                context.Users.Add(user);
            }
            else
            {
                user.Name = dto.Name;
                user.Email = dto.Email;
                user.Phone = dto.Phone;
                user.UpdatedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync();
            return Ok(new { message = "Profile updated successfully" });
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMe([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var userGuid = Guid.Parse(userId);
            var user = await context.Users.FindAsync(userGuid);
            if (user == null) return NotFound();

            bool isApproved = true;
            bool isAvailable = false;
            string? vehicleNo = null;
            string? vehicleModel = null;
            string? licenseNo = null;
            if (user.Role == ZoomRide.Core.Entities.UserRole.Driver)
            {
                var driver = await context.Drivers.FindAsync(userGuid);
                isApproved = driver?.IsApproved ?? false;
                isAvailable = driver?.IsAvailable ?? false;
                vehicleNo = driver?.VehicleNo;
                vehicleModel = driver?.VehicleModel;
                licenseNo = driver?.LicenseNo;
            }

            return Ok(new { 
                id = user.Id, 
                name = user.Name, 
                email = user.Email, 
                phone = user.Phone,
                role = user.Role.ToString(),
                isApproved = isApproved,
                isAvailable = isAvailable,
                vehicleNo = vehicleNo,
                vehicleModel = vehicleModel,
                licenseNo = licenseNo
            });
        }
        [HttpGet("helpdesk-contact")]
        [AllowAnonymous]
        public async Task<IActionResult> GetHelpdeskContact([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            // Fetch the most recently created SuperAdmin to avoid showing seeded defaults if a new one was created
            var superAdmin = await context.Users
                .Where(u => u.Role == ZoomRide.Core.Entities.UserRole.SuperAdmin)
                .OrderByDescending(u => u.UpdatedAt)
                .FirstOrDefaultAsync();
                
            return Ok(new { phone = superAdmin?.Phone ?? "+1 123 456 789" });
        }
    }
}
