using Microsoft.AspNetCore.SignalR;

namespace ZoomRide.API.Hubs
{
    public class RideHub : Hub
    {
        public async Task NotifyRideStatus(string rideId, string status)
        {
            await Clients.Group(rideId).SendAsync("RideStatusChanged", status);
        }

        public async Task JoinRideGroup(string rideId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, rideId);
        }
    }
}
