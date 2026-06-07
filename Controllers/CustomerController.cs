using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ZoomRide.Core.DTOs;
using ZoomRide.Core.Interfaces;
using ZoomRide.Core.Entities;

namespace ZoomRide.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Customer")]
    public class CustomerController : ControllerBase
    {
        private readonly IBookingService _bookingService;
        private readonly ICabTypeService _cabTypeService;
        private readonly IRideService _rideService;

        public CustomerController(IBookingService bookingService, ICabTypeService cabTypeService, IRideService rideService)
        {
            _bookingService = bookingService;
            _cabTypeService = cabTypeService;
            _rideService = rideService;
        }

        [HttpGet("cab-types")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCabTypes()
        {
            try 
            {
                return Ok(await _cabTypeService.GetAllCabTypesAsync());
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "CabType Fetch Error: " + ex.Message });
            }
        }

        [HttpPost("fare-estimate")]
        public async Task<IActionResult> GetFareEstimate([FromBody] FareRequest request)
        {
            var estimate = await _bookingService.GetFareEstimateAsync(
                request.PickupLat, request.PickupLng, request.DropLat, request.DropLng,
                request.CabTypeId, request.RideType, request.SeatsRequired, request.DriverId);
            return Ok(estimate);
        }

        [HttpGet("available-cabs")]
        [AllowAnonymous]
        public async Task<IActionResult> GetAvailableCabs([FromQuery] Guid? cabTypeId, [FromQuery] RideType rideType, [FromQuery] int seatsRequired, [FromQuery] double pickupLat, [FromQuery] double pickupLng, [FromQuery] double dropLat = 0, [FromQuery] double dropLng = 0, [FromQuery] string pickupAddress = "", [FromQuery] string dropAddress = "")
        {
            if (!cabTypeId.HasValue) return Ok(new List<AvailableCabDto>());
            var cabs = await _bookingService.GetAvailableCabsAsync(cabTypeId.Value, rideType, seatsRequired, pickupLat, pickupLng, dropLat, dropLng, pickupAddress, dropAddress);
            return Ok(cabs);
        }

        [HttpPost("book")]
        public async Task<IActionResult> BookRide([FromBody] CreateBookingDto dto)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) 
                    return Unauthorized(new { message = "User session is invalid. Please re-login." });

                if (!Guid.TryParse(userIdClaim, out Guid userId))
                    return BadRequest(new { message = "Invalid User ID format in session." });

                Console.WriteLine($"DEBUG: Customer {userId} is booking driver {dto.DriverId}. Type: {dto.RideType}");
                
                var ride = await _bookingService.CreateRideAsync(userId, dto);
                return Ok(ride);
            }
            catch (Exception ex)
            {
                Console.WriteLine("BOOKING EXCEPTION: " + ex.Message);
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("rides")]
        public async Task<IActionResult> GetMyRides()
        {
            try 
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized(new { message = "Session expired." });
                
                var userId = Guid.Parse(userIdClaim);
                var rides = await _bookingService.GetCustomerRidesAsync(userId);
                return Ok(rides);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Backend Error: " + ex.Message });
            }
        }

        [HttpGet("active-ride")]
        public async Task<IActionResult> GetActiveRide()
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var rides = await _bookingService.GetCustomerRidesAsync(userId);
            var active = rides.FirstOrDefault(r => r.Status != ZoomRide.Core.Entities.RideStatus.Completed && r.Status != ZoomRide.Core.Entities.RideStatus.Cancelled);
            return Ok(active);
        }



        [HttpPost("cancel/{rideId}")]
        public async Task<IActionResult> CancelRide(Guid rideId, [FromBody] CancelRideDto dto)
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (await _bookingService.CancelRideAsync(rideId, userId, dto.Reason))
                return Ok(new { message = "Ride cancelled successfully" });
            return BadRequest(new { message = "Unable to cancel ride" });
        }

        [HttpPost("clear-all")]
        public async Task<IActionResult> ClearMyBookings()
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _bookingService.ClearCustomerRidesAsync(userId);
            return Ok(new { message = "All pending bookings cleared" });
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetHistory()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();
            
            var rides = await _rideService.GetCustomerHistoryAsync(Guid.Parse(userIdClaim));
            return Ok(rides);
        }

        [HttpPost("rate-driver")]
        public async Task<IActionResult> RateDriver([FromBody] RateDriverDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var driver = await context.Drivers.FindAsync(dto.DriverId);
                if (driver == null) return NotFound(new { message = "Driver not found" });

                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized(new { message = "Session expired." });
                var customerId = Guid.Parse(userIdClaim);

                var existingRating = await context.Ratings
                    .FirstOrDefaultAsync(r => r.RideId == dto.RideId && r.FromUserId == customerId);

                if (existingRating == null)
                {
                    var newRating = new Rating
                    {
                        Id = Guid.NewGuid(),
                        RideId = dto.RideId,
                        FromUserId = customerId,
                        ToUserId = dto.DriverId,
                        Stars = (int)dto.Rating,
                        Comment = dto.Comment,
                        CreatedAt = DateTime.UtcNow
                    };
                    context.Ratings.Add(newRating);
                }
                else
                {
                    existingRating.Stars = (int)dto.Rating;
                    existingRating.Comment = dto.Comment;
                    existingRating.CreatedAt = DateTime.UtcNow;
                }

                await context.SaveChangesAsync();

                var allDriverRatings = await context.Ratings
                    .Where(r => r.ToUserId == dto.DriverId)
                    .Select(r => r.Stars)
                    .ToListAsync();
                
                if (allDriverRatings.Any())
                {
                    driver.AverageRating = Math.Round(allDriverRatings.Average(), 1);
                    await context.SaveChangesAsync();
                }

                return Ok(new { message = "Rating submitted successfully", averageRating = driver.AverageRating });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Rating failed: " + ex.Message });
            }
        }

        [HttpGet("tickets")]
        public async Task<IActionResult> GetMyTickets([FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized(new { message = "Session expired." });
                var customerId = Guid.Parse(userIdClaim);

                var tickets = await context.SupportTickets
                    .Include(t => t.Ride)
                    .ThenInclude(r => r.Driver)
                    .Where(t => t.CustomerId == customerId)
                    .OrderByDescending(t => t.CreatedAt)
                    .ToListAsync();

                var result = tickets.Select(t => new SupportTicketDto
                {
                    Id = t.Id,
                    TicketNumber = t.TicketNumber,
                    CustomerId = t.CustomerId,
                    CustomerName = User.FindFirstValue(ClaimTypes.Name) ?? "Customer",
                    CustomerEmail = string.Empty,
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

        [HttpPost("tickets")]
        public async Task<IActionResult> CreateTicket([FromBody] CreateSupportTicketDto dto, [FromServices] ZoomRide.Infrastructure.Data.ApplicationDbContext context)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized(new { message = "Session expired." });
                var customerId = Guid.Parse(userIdClaim);

                var ride = await context.Rides
                    .Include(r => r.Driver)
                    .FirstOrDefaultAsync(r => r.Id == dto.RideId);

                if (ride == null) return NotFound(new { message = "Associated ride not found." });

                var ticketNumber = "TKT-" + new Random().Next(100000, 999999);

                var newTicket = new SupportTicket
                {
                    Id = Guid.NewGuid(),
                    TicketNumber = ticketNumber,
                    CustomerId = customerId,
                    RideId = dto.RideId,
                    CreatedAt = DateTime.UtcNow,
                    IssueCategory = dto.Issue,
                    Description = dto.Description,
                    Status = "Pending"
                };

                context.SupportTickets.Add(newTicket);
                await context.SaveChangesAsync();

                var result = new SupportTicketDto
                {
                    Id = newTicket.Id,
                    TicketNumber = newTicket.TicketNumber,
                    CustomerId = newTicket.CustomerId,
                    RideId = newTicket.RideId,
                    DriverName = ride.Driver?.Name ?? "Verified Driver",
                    CreatedAt = newTicket.CreatedAt,
                    IssueCategory = newTicket.IssueCategory,
                    Description = newTicket.Description,
                    Status = newTicket.Status
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to submit ticket: " + ex.Message });
            }
        }
    }

    public class FareRequest
    {
        public double PickupLat { get; set; }
        public double PickupLng { get; set; }
        public double DropLat { get; set; }
        public double DropLng { get; set; }
        public Guid CabTypeId { get; set; }
        public ZoomRide.Core.Entities.RideType RideType { get; set; }
        public int SeatsRequired { get; set; } = 1;
        public Guid? DriverId { get; set; }
    }

    public class RateDriverDto
    {
        public Guid DriverId { get; set; }
        public double Rating { get; set; }
        public Guid RideId { get; set; }
        public string? Comment { get; set; }
    }
}
