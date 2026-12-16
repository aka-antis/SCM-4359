using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

var resourceId = args.Length > 0 ? args[0] : "4359-R1";

using var socket = new ClientWebSocket();
socket.Options.SetRequestHeader("Authorization", "Bearer " + Environment.GetEnvironmentVariable("TOKEN"));
await socket.ConnectAsync(new Uri("ws://localhost:8090/ws"), CancellationToken.None);
Console.WriteLine("Connected");

var request = JsonSerializer.SerializeToUtf8Bytes(new { action = "subscribe", resourceId });
await socket.SendAsync(request, WebSocketMessageType.Text, true, CancellationToken.None);

var buffer = new byte[4096];
while (socket.State == WebSocketState.Open)
{
    var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
    if (result.MessageType == WebSocketMessageType.Close) break;
    Console.WriteLine(Encoding.UTF8.GetString(buffer, 0, result.Count));
}