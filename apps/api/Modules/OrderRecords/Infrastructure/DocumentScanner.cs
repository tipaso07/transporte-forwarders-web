using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace TransporteForwarders.Api.Modules.OrderRecords.Infrastructure;

internal enum ScanResult { Clean, Unsafe, Unavailable }

internal sealed class DocumentScanner(IConfiguration config, IWebHostEnvironment environment)
{
    public async Task<ScanResult> CheckAsync(byte[] file, bool localStorage, CancellationToken ct)
    {
        var host = config["Documents:ClamAvHost"];
        if (string.IsNullOrWhiteSpace(host))
            return environment.IsDevelopment() && localStorage ? ScanResult.Clean : ScanResult.Unavailable;

        var port = config.GetValue("Documents:ClamAvPort", 3310);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var stop = timeout.Token;
        try
        {
            using var socket = new TcpClient();
            await socket.ConnectAsync(host, port, stop);
            await using var stream = socket.GetStream();
            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), stop);
            var length = new byte[4];
            for (var position = 0; position < file.Length;)
            {
                var count = Math.Min(65536, file.Length - position);
                BinaryPrimitives.WriteInt32BigEndian(length, count);
                await stream.WriteAsync(length, stop);
                await stream.WriteAsync(file.AsMemory(position, count), stop);
                position += count;
            }

            Array.Clear(length);
            await stream.WriteAsync(length, stop);
            var response = new byte[256];
            for (var position = 0; position < response.Length;)
            {
                var count = await stream.ReadAsync(response.AsMemory(position), stop);
                if (count == 0) break;
                var end = Array.IndexOf(response, (byte)0, position, count);
                if (end >= 0)
                {
                    var result = Encoding.ASCII.GetString(response, 0, end);
                    if (result == "stream: OK") return ScanResult.Clean;
                    return result.EndsWith(" FOUND", StringComparison.Ordinal) ? ScanResult.Unsafe : ScanResult.Unavailable;
                }
                position += count;
            }
        }
        catch (SocketException) { }
        catch (IOException) { }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        return ScanResult.Unavailable;
    }
}
