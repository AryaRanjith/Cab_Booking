using Microsoft.AspNetCore.SignalR;

namespace ZoomRide.API.Hubs
{
    public class TrackingHub : Hub
    {
        // When a driver updates their location
        public async Task UpdateLocation(string driverId, double lat, double lng)
        {
            // Broadcast to everyone (in a real app, we'd only send to the assigned customer)
            await Clients.All.SendAsync("ReceiveLocation", driverId, lat, lng);
        }

        // Customers can join a specific ride group to only get updates for their driver
        public async Task JoinRide(string rideId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, rideId);
        }

        public async Task LeaveRide(string rideId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, rideId);
        }

        // Targeted update for a specific ride
        public async Task UpdateRideLocation(string rideId, double lat, double lng)
        {
            await Clients.Group(rideId).SendAsync("ReceiveRideLocation", lat, lng);
        }
    }
}
