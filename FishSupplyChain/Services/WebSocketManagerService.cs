using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace FishSupplyChain.Services
{
    public class WebSocketManagerService
    {
        private readonly ConcurrentDictionary<int, List<WebSocket>> _farmSockets = new();
        private readonly ConcurrentDictionary<int, List<WebSocket>> _pondSockets = new();

        public void AddFarmSocket(int farmId, WebSocket socket)
        {
            _farmSockets.AddOrUpdate(farmId,
                _ => new List<WebSocket> { socket },
                (_, list) => { list.Add(socket); return list; });
        }

        public void AddPondSocket(int pondId, WebSocket socket)
        {
            _pondSockets.AddOrUpdate(pondId,
                _ => new List<WebSocket> { socket },
                (_, list) => { list.Add(socket); return list; });
        }

        public async Task BroadcastToFarmAsync(int farmId, string message)
        {
            if (_farmSockets.TryGetValue(farmId, out var sockets))
            {
                foreach (var socket in sockets.ToList())
                {
                    if (socket.State == WebSocketState.Open)
                        await socket.SendAsync(
                            Encoding.UTF8.GetBytes(message),
                            WebSocketMessageType.Text,
                            true,
                            CancellationToken.None
                        );
                }
            }
        }

        public async Task BroadcastToPondAsync(int pondId, string message)
        {
            if (_pondSockets.TryGetValue(pondId, out var sockets))
            {
                foreach (var socket in sockets.ToList())
                {
                    if (socket.State == WebSocketState.Open)
                        await socket.SendAsync(
                            Encoding.UTF8.GetBytes(message),
                            WebSocketMessageType.Text,
                            true,
                            CancellationToken.None
                        );
                }
            }
        }
    }
}
