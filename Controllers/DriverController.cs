using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using ZoomRide.Core.DTOs;
using ZoomRide.Core.Entities;
using ZoomRide.Core.Interfaces;

namespace ZoomRide.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Driver")]
    public class DriverController : ControllerBase
    {
        private readonly IRideService _rideService;
        private readonly IDriverService _driverService;
        private readonly IBookingService _bookingService;
        private readonly Microsoft.AspNetCore.SignalR.IHubContext<ZoomRide.Core.Hubs.RideHub> _rideHub;

        public DriverController(IRideService rideService, IDriverService driverService, IBookingService bookingService, Microsoft.AspNetCore.SignalR.IHubContext<ZoomRide.Core.Hubs.RideHub> rideHub)
        {
            _rideService = rideService;
            _driverService = driverService;
            _bookingService = bookingService;
            _rideHub = rideHub;
        }

        [HttpPost("verify-otp/{rideId}")]
        public async Task<IActionResult> VerifyOtp(Guid rideId, [FromBody] VerifyOtpDto dto)
        {
            var driverIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(driverIdClaim)) return Unauthorized(new { message = "Session expired." });
            
            try
            {
                var driverId = Guid.Parse(driverIdClaim);
                await _bookingService.VerifyOtpAndStartRideAsync(rideId, driverId, dto.Otp);
                return Ok(new { message = "OTP verified successfully. Ride started." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("pending-rides")]
        public async Task<IActionResult> GetPendingRides()
        {
            var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var driver = await _driverService.GetDriverByIdAsync(driverId);
            if (driver == null) return BadRequest("Driver not found");
            
            return Ok(await _rideService.GetPendingRidesAsync(driver.CabTypeId, driverId));
        }

        [HttpPost("accept/{rideId}")]
        public async Task<IActionResult> AcceptRide(Guid rideId)
        {
            try
            {
                var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
                var rideDto = await _rideService.AcceptRideAsync(rideId, driverId);
                if (rideDto != null)
                    return Ok(rideDto);
                return BadRequest(new { message = "This ride is no longer available." });
            }
            catch (Exception)
            {
                return BadRequest(new { message = "Concurrency error: Someone else modified this ride. Please refresh." });
            }
        }

        [HttpPatch("update-status/{rideId}")]
        public async Task<IActionResult> UpdateStatus(Guid rideId, [FromBody] RideStatus status)
        {
            try
            {
                if (await _rideService.UpdateRideStatusAsync(rideId, status))
                    return Ok(new { message = "Status updated" });
                return BadRequest(new { message = "Unable to update status. It may have been changed by another process." });
            }
            catch (Exception)
            {
                return BadRequest(new { message = "Status update conflict. Please refresh." });
            }
        }

        [HttpGet("active-ride")]
        public async Task<IActionResult> GetActiveRide()
        {
            var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var ride = await _rideService.GetActiveRideAsync(driverId);
            return Ok(ride);
        }

        [HttpGet("active-rides")]
        public async Task<IActionResult> GetActiveRides()
        {
            var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var rides = await _rideService.GetActiveRidesAsync(driverId);
            return Ok(rides);
        }

        [HttpPatch("update-participant-status/{participantId}")]
        public async Task<IActionResult> UpdateParticipantStatus(Guid participantId, [FromBody] ParticipantStatus status)
        {
            if (await _rideService.UpdateParticipantStatusAsync(participantId, status))
                return Ok(new { message = "Participant status updated" });
            return BadRequest(new { message = "Unable to update participant status" });
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetHistory()
        {
            var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return Ok(await _rideService.GetDriverHistoryAsync(driverId));
        }

        [HttpPatch("toggle-availability")]
        public async Task<IActionResult> ToggleAvailability()
        {
            var driverId = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value!);
            await _driverService.ToggleAvailabilityAsync(driverId);
            
            // Notify all customers to refresh their available drivers list
            await _rideHub.Clients.All.SendAsync("DriverAvailabilityChanged");
            
            return Ok();
        }

        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateDriverDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            var driverId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var driver = await context.Drivers.FindAsync(driverId);
            if (driver == null) return NotFound(new { message = "Driver not found" });

            // Update base user info
            driver.Name = dto.Name;
            driver.Email = dto.Email;
            driver.Phone = dto.Phone;
            driver.UpdatedAt = DateTime.UtcNow;

            // Update driver-specific info (only if provided)
            if (!string.IsNullOrWhiteSpace(dto.LicenseNo))
                driver.LicenseNo = dto.LicenseNo;
            if (!string.IsNullOrWhiteSpace(dto.VehicleNo))
                driver.VehicleNo = dto.VehicleNo;
            if (!string.IsNullOrWhiteSpace(dto.VehicleModel))
                driver.VehicleModel = dto.VehicleModel;

            await context.SaveChangesAsync();
            return Ok(new { message = "Profile updated successfully" });
        }
    }
}
