using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZoomRide.Core.Interfaces;
using ZoomRide.Core.Entities;
using ZoomRide.Core.DTOs;

namespace ZoomRide.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "SuperAdmin")]
    public class SuperAdminController : ControllerBase
    {
        private readonly ICabTypeService _cabTypeService;
        private readonly IDriverService _driverService;
        private readonly IRideService _rideService;

        public SuperAdminController(
            ICabTypeService cabTypeService, 
            IDriverService driverService,
            IRideService rideService)
        {
            _cabTypeService = cabTypeService;
            _driverService = driverService;
            _rideService = rideService;
        }

        #region Driver Management

        [HttpGet("drivers/pending")]
        public async Task<IActionResult> GetPendingDrivers()
        {
            return Ok(await _driverService.GetPendingDriversAsync());
        }

        [HttpGet("drivers/approved")]
        public async Task<IActionResult> GetApprovedDrivers()
        {
            return Ok(await _driverService.GetApprovedDriversAsync());
        }

        [HttpGet("drivers/rejected")]
        public async Task<IActionResult> GetRejectedDrivers()
        {
            return Ok(await _driverService.GetRejectedDriversAsync());
        }

        [HttpPost("drivers/{id}/approve")]
        public async Task<IActionResult> ApproveDriver(Guid id)
        {
            await _driverService.ApproveDriverAsync(id);
            return Ok(new { message = "Driver approved" });
        }

        [HttpPost("drivers/{id}/reject")]
        public async Task<IActionResult> RejectDriver(Guid id, [FromBody] RejectRequest request)
        {
            await _driverService.RejectDriverAsync(id, request.Reason);
            return Ok(new { message = "Driver rejected" });
        }

        [HttpPatch("drivers/{id}/toggle")]
        public async Task<IActionResult> ToggleDriver(Guid id)
        {
            await _driverService.ToggleDriverStatusAsync(id);
            return Ok(new { message = "Driver status toggled" });
        }

        #endregion

        #region Cab Type Management

        [HttpGet("cab-types")]
        public async Task<IActionResult> GetCabTypes()
        {
            return Ok(await _cabTypeService.GetAllCabTypesAsync());
        }

        [HttpPost("cab-types")]
        public async Task<IActionResult> CreateCabType([FromBody] CabType cabType)
        {
            await _cabTypeService.CreateCabTypeAsync(cabType);
            return Ok(cabType);
        }

        [HttpPut("cab-types/{id}")]
        public async Task<IActionResult> UpdateCabType(Guid id, [FromBody] CabType cabType)
        {
            cabType.Id = id;
            await _cabTypeService.UpdateCabTypeAsync(cabType);
            return Ok(cabType);
        }

        [HttpDelete("cab-types/{id}")]
        public async Task<IActionResult> DeleteCabType(Guid id)
        {
            await _cabTypeService.DeleteCabTypeAsync(id);
            return Ok(new { message = "Cab type deleted" });
        }

        [HttpPatch("cab-types/{id}/toggle")]
        public async Task<IActionResult> ToggleCabType(Guid id, [FromBody] ToggleRequest request)
        {
            await _cabTypeService.ToggleCabTypeAsync(id, request.IsEnabled);
            return Ok(new { message = "Status toggled" });
        }

        #endregion

        #region Ride Logs

        [HttpGet("rides/history")]
        public async Task<IActionResult> GetRideHistory()
        {
            return Ok(await _rideService.GetAllRidesAsync());
        }

        #endregion

        #region Analytics

        [HttpGet("analytics")]
        public async Task<IActionResult> GetAnalytics([FromServices] IAnalyticsService analyticsService)
        {
            return Ok(await analyticsService.GetDashboardStatsAsync());
        }

        #endregion

        #region Customer Management

        [HttpGet("customers")]
        public async Task<IActionResult> GetCustomers([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var customers = await context.Users
                    .Where(u => u.Role == UserRole.Customer)
                    .ToListAsync();

                var participants = await context.RideParticipants
                    .ToListAsync();

                var result = customers.Select(c => {
                    var cParts = participants.Where(p => p.CustomerId == c.Id).ToList();
                    return new {
                        Id = c.Id,
                        Name = c.Name,
                        Email = c.Email,
                        Phone = c.Phone,
                        IsActive = c.IsActive,
                        CreatedAt = c.CreatedAt,
                        RideCount = cParts.Count,
                        TotalSpend = cParts.Sum(p => (double)p.FareShare)
                    };
                }).ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to fetch customers: " + ex.Message });
            }
        }

        #endregion

        #region System Settings

        [HttpGet("settings")]
        public async Task<IActionResult> GetSettings([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var settings = await context.PlatformSettings.ToListAsync();
                
                var helpdesk = settings.FirstOrDefault(s => s.SettingKey == "HelpdeskNumber")?.SettingValue ?? "+1 123 456 789";
                var surge = settings.FirstOrDefault(s => s.SettingKey == "SurgePricingEnabled")?.SettingValue ?? "false";
                var maintenance = settings.FirstOrDefault(s => s.SettingKey == "MaintenanceModeEnabled")?.SettingValue ?? "false";

                return Ok(new {
                    HelpdeskNumber = helpdesk,
                    SurgePricingEnabled = bool.Parse(surge),
                    MaintenanceModeEnabled = bool.Parse(maintenance)
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to fetch settings: " + ex.Message });
            }
        }

        [HttpPost("settings")]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateSettingsDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var settings = await context.PlatformSettings.ToListAsync();

                var helpdeskSetting = settings.FirstOrDefault(s => s.SettingKey == "HelpdeskNumber");
                if (helpdeskSetting == null)
                {
                    context.PlatformSettings.Add(new PlatformSettings { SettingKey = "HelpdeskNumber", SettingValue = dto.HelpdeskNumber });
                }
                else
                {
                    helpdeskSetting.SettingValue = dto.HelpdeskNumber;
                }

                var surgeSetting = settings.FirstOrDefault(s => s.SettingKey == "SurgePricingEnabled");
                if (surgeSetting == null)
                {
                    context.PlatformSettings.Add(new PlatformSettings { SettingKey = "SurgePricingEnabled", SettingValue = dto.SurgePricingEnabled.ToString().ToLower() });
                }
                else
                {
                    surgeSetting.SettingValue = dto.SurgePricingEnabled.ToString().ToLower();
                }

                var maintenanceSetting = settings.FirstOrDefault(s => s.SettingKey == "MaintenanceModeEnabled");
                if (maintenanceSetting == null)
                {
                    context.PlatformSettings.Add(new PlatformSettings { SettingKey = "MaintenanceModeEnabled", SettingValue = dto.MaintenanceModeEnabled.ToString().ToLower() });
                }
                else
                {
                    maintenanceSetting.SettingValue = dto.MaintenanceModeEnabled.ToString().ToLower();
                }

                // Sync SuperAdmin's phone number as well
                var superAdmin = await context.Users
                    .Where(u => u.Role == UserRole.SuperAdmin)
                    .OrderByDescending(u => u.UpdatedAt)
                    .FirstOrDefaultAsync();
                
                if (superAdmin != null)
                {
                    superAdmin.Phone = dto.HelpdeskNumber;
                    superAdmin.UpdatedAt = DateTime.UtcNow;
                }

                await context.SaveChangesAsync();
                return Ok(new { message = "Settings updated successfully" });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to save settings: " + ex.Message });
            }
        }

        #endregion

        #region Support Ticket Management

        [HttpGet("tickets")]
        public async Task<IActionResult> GetAllTickets([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var tickets = await context.SupportTickets
                    .Include(t => t.Customer)
                    .Include(t => t.Ride)
                    .ThenInclude(r => r.Driver)
                    .OrderByDescending(t => t.CreatedAt)
                    .ToListAsync();

                var result = tickets.Select(t => new SupportTicketDto
                {
                    Id = t.Id,
                    TicketNumber = t.TicketNumber,
                    CustomerId = t.CustomerId,
                    CustomerName = t.Customer?.Name ?? "Customer",
                    CustomerEmail = t.Customer?.Email ?? string.Empty,
                    RideId = t.RideId,
                    DriverName = t.Ride?.Driver?.Name ?? "Verified Driver",
                    CreatedAt = t.CreatedAt,
                    IssueCategory = t.IssueCategory,
                    Description = t.Description,
                    Status = t.Status,
                    AdminReply = t.AdminReply,
                    ClosedReason = t.ClosedReason
                }).ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to fetch tickets: " + ex.Message });
            }
        }

        [HttpPut("tickets/{id}")]
        public async Task<IActionResult> UpdateTicketStatus(Guid id, [FromBody] UpdateSupportTicketDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var ticket = await context.SupportTickets.FindAsync(id);
                if (ticket == null) return NotFound(new { message = "Ticket not found." });

                ticket.Status = dto.Status;
                ticket.AdminReply = dto.AdminReply;
                
                if (dto.Status == "Closed" || dto.Status == "Resolved")
                {
                    ticket.ClosedReason = dto.ClosedReason;
                }

                await context.SaveChangesAsync();
                return Ok(ticket);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to update ticket: " + ex.Message });
            }
        }

        #endregion
    }

    public class RejectRequest { public string Reason { get; set; } = string.Empty; }
    public class ToggleRequest { public bool IsEnabled { get; set; } }

    public class UpdateSettingsDto
    {
        public string HelpdeskNumber { get; set; } = string.Empty;
        public bool SurgePricingEnabled { get; set; }
        public bool MaintenanceModeEnabled { get; set; }
    }
}
