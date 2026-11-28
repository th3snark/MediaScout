using System.Net;
using System.Net.Sockets;

namespace MediaScout.UiTests;

/// <summary>
/// A tiny web server on localhost that stands in for TVDB / TMDB's image hosts: any path answers with a small picture (a
/// different colour per path), and every request is remembered, so a test can see which image the app really downloaded.
/// </summary>
public sealed class ImageServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly List<string> _requests = [];
    private readonly Task _loop;

    public ImageServer()
    {
        TcpListener probe = new(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        BaseUrl = $"http://127.0.0.1:{port}";
        _listener.Prefixes.Add(BaseUrl + "/");
        _listener.Start();
        _loop = Task.Run(Serve);
    }

    public string BaseUrl { get; }

    public string Url(string name) => $"{BaseUrl}/{name}.jpg";

    /// <summary>The paths requested so far, e.g. "/p2.jpg".</summary>
    public string[] Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    private async Task Serve()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch
            {
                return;
            }

            string path = context.Request.Url!.AbsolutePath;
            lock (_requests)
            {
                _requests.Add(path);
            }

            byte[] bytes = Picture(path);
            context.Response.ContentType = "image/bmp";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
    }

    /// <summary>A 40x60 bitmap in a colour taken from the seed text. The app re-saves any picture it downloads as a JPEG.</summary>
    public static byte[] Picture(string seed)
    {
        const int width = 40;
        const int height = 60;
        int rowSize = (width * 3 + 3) / 4 * 4;
        int hash = seed.Aggregate(17, (h, c) => h * 31 + c);
        byte[] bytes = new byte[54 + rowSize * height];
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BitConverter.GetBytes(bytes.Length).CopyTo(bytes, 2);
        BitConverter.GetBytes(54).CopyTo(bytes, 10);
        BitConverter.GetBytes(40).CopyTo(bytes, 14);
        BitConverter.GetBytes(width).CopyTo(bytes, 18);
        BitConverter.GetBytes(height).CopyTo(bytes, 22);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 26);
        BitConverter.GetBytes((short)24).CopyTo(bytes, 28);
        BitConverter.GetBytes(rowSize * height).CopyTo(bytes, 34);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int at = 54 + y * rowSize + x * 3;
                bytes[at] = (byte)(hash & 0xFF);
                bytes[at + 1] = (byte)((hash >> 8) & 0xFF);
                bytes[at + 2] = (byte)((hash >> 16) & 0xFF);
            }
        }

        return bytes;
    }

    public void Dispose()
    {
        _listener.Close();
        try
        {
            _loop.Wait(2000);
        }
        catch (AggregateException)
        {
            // The listener closing ends the loop.
        }
    }
}
