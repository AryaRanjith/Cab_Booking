using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using ZoomRide.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure DbContext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"))
    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)));

// Register Services
builder.Services.AddScoped<ZoomRide.Core.Interfaces.IAuthService, ZoomRide.Services.Implementations.AuthService>();
builder.Services.AddScoped<ZoomRide.Core.Interfaces.ICabTypeService, ZoomRide.Services.Implementations.CabTypeService>();
builder.Services.AddScoped<ZoomRide.Core.Interfaces.IDriverService, ZoomRide.Services.Implementations.DriverService>();
builder.Services.AddScoped<ZoomRide.Core.Interfaces.IBookingService, ZoomRide.Services.Implementations.BookingService>();
builder.Services.AddScoped<ZoomRide.Core.Interfaces.IRideService, ZoomRide.Services.Implementations.RideService>();
builder.Services.AddScoped<ZoomRide.Core.Interfaces.IAnalyticsService, ZoomRide.Services.Implementations.AnalyticsService>();
builder.Services.AddHttpClient<ZoomRide.Core.Interfaces.IAIFareService, ZoomRide.Services.Implementations.AIFareService>();

// Configure JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]!);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ClockSkew = TimeSpan.Zero
    };
});

// Add SignalR
builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        builder => builder.SetIsOriginAllowed(_ => true)
                          .AllowAnyMethod()
                          .AllowAnyHeader()
                          .AllowCredentials());
});

var app = builder.Build();

// Seed Super Admin
try 
{
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        
        Console.WriteLine("DEBUG: Running database migrations...");
        context.Database.Migrate();

        if (!context.Users.Any(u => u.Role == ZoomRide.Core.Entities.UserRole.SuperAdmin))
        {
            var admin = new ZoomRide.Core.Entities.User
            {
                Name = "Super Admin",
                Email = "admin@zoomride.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                Phone = "0000000000",
                Role = ZoomRide.Core.Entities.UserRole.SuperAdmin
            };
            context.Users.Add(admin);
            context.SaveChanges();
            Console.WriteLine("DEBUG: SuperAdmin seeded successfully.");
        }

        if (!context.CabTypes.Any())
        {
            context.CabTypes.AddRange(new[]
            {
                new ZoomRide.Core.Entities.CabType { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Name = "Mini", FarePerKm = 10, MinimumFare = 50, MaxSeats = 4, IsEnabled = true },
                new ZoomRide.Core.Entities.CabType { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Name = "Sedan", FarePerKm = 15, MinimumFare = 100, MaxSeats = 4, IsEnabled = true },
                new ZoomRide.Core.Entities.CabType { Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), Name = "SUV", FarePerKm = 25, MinimumFare = 200, MaxSeats = 6, IsEnabled = true }
            });
            context.SaveChanges();
            Console.WriteLine("DEBUG: CabTypes seeded successfully.");
        }

        var testDriverEmail = "john_pending@zoomride.com";
        if (!context.Drivers.Any(d => d.Email == testDriverEmail))
        {
            context.Drivers.Add(new ZoomRide.Core.Entities.Driver
            {
                Name = "John Driver (PENDING)",
                Email = testDriverEmail,
                PasswordHash = "Password123",
                Role = ZoomRide.Core.Entities.UserRole.Driver,
                LicenseNo = "LIC-PENDING-001",
                VehicleNo = "V-PEND-001",
                CabTypeId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                IsApproved = false,
                IsActive = true
            });
            context.SaveChanges();
            Console.WriteLine("DEBUG: FORCED John Driver (Pending) into DB.");
        }
        else 
        {
            // Ensure the existing one is still pending for testing
            var existing = context.Drivers.First(d => d.Email == testDriverEmail);
            existing.IsApproved = false;
            context.SaveChanges();
            Console.WriteLine("DEBUG: Reset John Driver to PENDING status.");
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine("CRITICAL STARTUP ERROR: " + ex.Message);
    // Continue running even if DB fails for diagnostics
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseCors("AllowAll");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// SignalR Hubs
app.MapHub<ZoomRide.Core.Hubs.TrackingHub>("/hubs/tracking");
app.MapHub<ZoomRide.Core.Hubs.RideHub>("/hubs/ride");

app.Run("http://127.0.0.1:5111");
