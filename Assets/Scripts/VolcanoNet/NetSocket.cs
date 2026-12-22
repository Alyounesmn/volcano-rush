// Volcano Rush online: a small WebSocket client (System.Net.WebSockets, works in Mono/IL2CPP standalone).
// The socket runs on background tasks; received texts are queued and read on the Unity main thread.
using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public class NetSocket
{
    public enum Status { Connecting, Open, Closed }

    public volatile Status State = Status.Connecting;
    public string CloseReason = "";
    public readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();

    readonly ConcurrentQueue<string> outbox = new ConcurrentQueue<string>();
    readonly SemaphoreSlim outboxSignal = new SemaphoreSlim(0);
    readonly CancellationTokenSource cts = new CancellationTokenSource();
    ClientWebSocket ws;

    public NetSocket(string url)
    {
        Task.Run(() => Run(url));
    }

    public void Send(string text)
    {
        if (State == Status.Closed) return;
        outbox.Enqueue(text);
        outboxSignal.Release();
    }

    public void Close()
    {
        if (State == Status.Closed) return;
        State = Status.Closed;
        try { cts.Cancel(); } catch { }
        try { ws?.Abort(); } catch { }
    }

    async Task Run(string url)
    {
        try
        {
            ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cts.Token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                await ws.ConnectAsync(new Uri(url), timeout.Token);
            }
            if (State == Status.Closed) return;
            State = Status.Open;
            var sender = SendLoop();
            await ReceiveLoop();
            await Task.WhenAny(sender, Task.Delay(100));
        }
        catch (Exception e)
        {
            if (string.IsNullOrEmpty(CloseReason)) CloseReason = e.GetBaseException().Message;
        }
        finally
        {
            State = Status.Closed;
            try { cts.Cancel(); } catch { }
        }
    }

    async Task SendLoop()
    {
        try
        {
            while (!cts.IsCancellationRequested)
            {
                await outboxSignal.WaitAsync(cts.Token);
                while (outbox.TryDequeue(out string text))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);
                }
            }
        }
        catch (Exception e)
        {
            if (string.IsNullOrEmpty(CloseReason)) CloseReason = e.GetBaseException().Message;
            Close();
        }
    }

    async Task ReceiveLoop()
    {
        var buffer = new byte[16 * 1024];
        var message = new System.IO.MemoryStream();
        while (!cts.IsCancellationRequested && ws.State == WebSocketState.Open)
        {
            WebSocketReceiveResult r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
            if (r.MessageType == WebSocketMessageType.Close)
            {
                CloseReason = string.IsNullOrEmpty(r.CloseStatusDescription) ? "closed by server" : r.CloseStatusDescription;
                break;
            }
            message.Write(buffer, 0, r.Count);
            if (r.EndOfMessage)
            {
                Inbox.Enqueue(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                message.SetLength(0);
            }
        }
    }
}
