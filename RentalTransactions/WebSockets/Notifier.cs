using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;

namespace RentalTransactions.WebSockets;

public class Notifier
{
    // each connected client -> the resource it subscribed to
    private readonly ConcurrentDictionary<WebSocket, string> _subscribers = new();
    // a WebSocket can only send one message at a time
    private readonly SemaphoreSlim _sendLock = new(1);

    public void Subscribe(WebSocket socket, string resourceId) => _subscribers[socket] = resourceId;

    public void Remove(WebSocket socket) => _subscribers.TryRemove(socket, out _);

    public async Task Send(WebSocket socket, object message)
    {
        await _sendLock.WaitAsync();
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, timeout.Token);
        }
        catch (Exception)
        {
            Remove(socket); // this client is gone
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task Publish(string transactionId, string resourceId, string eventType, long remainingCapacity)
    {
        foreach (var (socket, subscribedTo) in _subscribers)
        {
            if (subscribedTo == resourceId)
                await Send(socket, new { transactionId, resourceId, eventType, remainingCapacity });
        }
    }
}