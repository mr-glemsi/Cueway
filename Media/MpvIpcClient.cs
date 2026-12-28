using System.Buffers;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Cueway.Media;

internal readonly record struct MpvState(
    bool IsConnected,
    bool IsPaused,
    bool HasVideo,
    string Title);

internal sealed class MpvIpcClient
{
    private static readonly byte[] BatchQueryBytes = Encoding.UTF8.GetBytes(
        """{"command":["get_property","media-title"],"request_id":1}""" + "\n" +
        """{"command":["get_property","pause"],"request_id":2}""" + "\n" +
        """{"command":["get_property","vid"],"request_id":3}""" + "\n");

    private static readonly byte[] FilenameQueryBytes = Encoding.UTF8.GetBytes(
        """{"command":["get_property","filename"],"request_id":4}""" + "\n");

    private static readonly byte[] CmdTogglePause = Encoding.UTF8.GetBytes("""{"command":["cycle","pause"]}""" + "\n");
    private static readonly byte[] CmdPauseTrue = Encoding.UTF8.GetBytes("""{"command":["set_property","pause",true]}""" + "\n");
    private static readonly byte[] CmdPauseFalse = Encoding.UTF8.GetBytes("""{"command":["set_property","pause",false]}""" + "\n");
    private static readonly byte[] CmdNext = Encoding.UTF8.GetBytes("""{"command":["playlist-next"]}""" + "\n");
    private static readonly byte[] CmdPrev = Encoding.UTF8.GetBytes("""{"command":["playlist-prev"]}""" + "\n");

    public static bool IsPipeAvailable(string pipeName)
        => !string.IsNullOrWhiteSpace(pipeName) && File.Exists($@"\\.\pipe\{pipeName}");

    public MpvState QueryState(string pipeName)
        => QueryStateAsync(pipeName).GetAwaiter().GetResult();

    public async Task<MpvState> QueryStateAsync(string pipeName)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
            return default;

        byte[] buf = ArrayPool<byte>.Shared.Rent(2048);
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var cts = new CancellationTokenSource(220);
            await pipe.ConnectAsync(35, cts.Token).ConfigureAwait(false);

            await pipe.WriteAsync(BatchQueryBytes, cts.Token).ConfigureAwait(false);
            await pipe.FlushAsync(cts.Token).ConfigureAwait(false);

            string? mediaTitle = null;
            bool? paused = null;
            bool? hasVideo = null;
            int gotMask = 0; // bit 0=req1, bit 1=req2, bit 2=req3
            int buffered = 0;

            while (gotMask != 0b111 && !cts.IsCancellationRequested)
            {
                if (buffered >= buf.Length)
                {
                    byte[] grown = ArrayPool<byte>.Shared.Rent(buf.Length * 2);
                    Buffer.BlockCopy(buf, 0, grown, 0, buffered);
                    ArrayPool<byte>.Shared.Return(buf);
                    buf = grown;
                }

                int read = await pipe.ReadAsync(buf.AsMemory(buffered, buf.Length - buffered), cts.Token).ConfigureAwait(false);
                if (read <= 0)
                    break;
                buffered += read;

                int lineStart = 0;
                while (true)
                {
                    int nlRel = Array.IndexOf(buf, (byte)'\n', lineStart, buffered - lineStart);
                    if (nlRel < 0)
                        break;

                    var lineSpan = buf.AsMemory(lineStart, nlRel - lineStart);
                    lineStart = nlRel + 1;
                    TryConsumeBatchResponse(lineSpan, ref mediaTitle, ref paused, ref hasVideo, ref gotMask);
                }

                if (lineStart > 0)
                {
                    int rem = buffered - lineStart;
                    if (rem > 0)
                        Buffer.BlockCopy(buf, lineStart, buf, 0, rem);
                    buffered = rem;
                }
            }

            if (string.IsNullOrWhiteSpace(mediaTitle) && !cts.IsCancellationRequested)
            {
                await pipe.WriteAsync(FilenameQueryBytes, cts.Token).ConfigureAwait(false);
                await pipe.FlushAsync(cts.Token).ConfigureAwait(false);
                bool gotFile = false;
                while (!gotFile && !cts.IsCancellationRequested)
                {
                    if (buffered >= buf.Length)
                    {
                        byte[] grown = ArrayPool<byte>.Shared.Rent(buf.Length * 2);
                        Buffer.BlockCopy(buf, 0, grown, 0, buffered);
                        ArrayPool<byte>.Shared.Return(buf);
                        buf = grown;
                    }
                    int read = await pipe.ReadAsync(buf.AsMemory(buffered, buf.Length - buffered), cts.Token).ConfigureAwait(false);
                    if (read <= 0) break;
                    buffered += read;

                    int lineStart = 0;
                    while (true)
                    {
                        int nlRel = Array.IndexOf(buf, (byte)'\n', lineStart, buffered - lineStart);
                        if (nlRel < 0) break;
                        var lineSpan = buf.AsMemory(lineStart, nlRel - lineStart);
                        lineStart = nlRel + 1;
                        if (TryConsumeSingleStringResponse(lineSpan, 4, out string? fn))
                        {
                            mediaTitle = fn;
                            gotFile = true;
                            break;
                        }
                    }

                    if (lineStart > 0)
                    {
                        int rem = buffered - lineStart;
                        if (rem > 0) Buffer.BlockCopy(buf, lineStart, buf, 0, rem);
                        buffered = rem;
                    }
                }
            }

            return new MpvState(
                IsConnected: true,
                IsPaused: paused ?? false,
                HasVideo: hasVideo ?? true,
                Title: string.IsNullOrWhiteSpace(mediaTitle) ? "mpv" : mediaTitle);
        }
        catch
        {
            return default;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf);
        }
    }

    public bool TogglePlayPause(string pipeName) => SendCommandBytes(pipeName, CmdTogglePause);
    public bool SetPause(string pipeName, bool paused) => SendCommandBytes(pipeName, paused ? CmdPauseTrue : CmdPauseFalse);
    public bool Next(string pipeName) => SendCommandBytes(pipeName, CmdNext);
    public bool Previous(string pipeName) => SendCommandBytes(pipeName, CmdPrev);
    public bool Seek(string pipeName, int deltaSeconds)
        => SendCommandBytes(pipeName, Encoding.UTF8.GetBytes($"{{\"command\":[\"seek\",{deltaSeconds},\"relative\"]}}\n"));

    public Task<bool> TogglePlayPauseAsync(string pipeName) => SendCommandBytesAsync(pipeName, CmdTogglePause);
    public Task<bool> SetPauseAsync(string pipeName, bool paused) => SendCommandBytesAsync(pipeName, paused ? CmdPauseTrue : CmdPauseFalse);
    public Task<bool> NextAsync(string pipeName) => SendCommandBytesAsync(pipeName, CmdNext);
    public Task<bool> PreviousAsync(string pipeName) => SendCommandBytesAsync(pipeName, CmdPrev);
    public Task<bool> SeekAsync(string pipeName, int deltaSeconds)
        => SendCommandBytesAsync(pipeName, Encoding.UTF8.GetBytes($"{{\"command\":[\"seek\",{deltaSeconds},\"relative\"]}}\n"));

    private static bool SendCommandBytes(string pipeName, byte[] bytes)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
            return false;

        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None);
            pipe.Connect(40);
            pipe.Write(bytes, 0, bytes.Length);
            pipe.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> SendCommandBytesAsync(string pipeName, byte[] bytes)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
            return false;

        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var cts = new CancellationTokenSource(120);
            await pipe.ConnectAsync(45, cts.Token).ConfigureAwait(false);
            await pipe.WriteAsync(bytes, cts.Token).ConfigureAwait(false);
            await pipe.FlushAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryConsumeBatchResponse(
        ReadOnlyMemory<byte> line,
        ref string? mediaTitle,
        ref bool? paused,
        ref bool? hasVideo,
        ref int gotMask)
    {
        if (line.Length < 10) return;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (!root.TryGetProperty("error", out _))
                return;
            if (!root.TryGetProperty("request_id", out var idProp) || !idProp.TryGetInt32(out int reqId))
                return;

            if (reqId == 1)
            {
                gotMask |= 1;
                if (root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.String)
                    mediaTitle = d.GetString();
            }
            else if (reqId == 2)
            {
                gotMask |= 2;
                if (root.TryGetProperty("data", out var d))
                {
                    if (d.ValueKind == JsonValueKind.True) paused = true;
                    else if (d.ValueKind == JsonValueKind.False) paused = false;
                }
            }
            else if (reqId == 3)
            {
                gotMask |= 4;
                if (root.TryGetProperty("data", out var d))
                {
                    if (d.ValueKind == JsonValueKind.Number) hasVideo = true;
                    else if (d.ValueKind == JsonValueKind.False) hasVideo = false;
                }
            }
        }
        catch { }
    }

    private static bool TryConsumeSingleStringResponse(ReadOnlyMemory<byte> line, int expectedReqId, out string? value)
    {
        value = null;
        if (line.Length < 10) return false;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (!root.TryGetProperty("error", out _))
                return false;
            if (root.TryGetProperty("request_id", out var idProp) &&
                idProp.TryGetInt32(out int reqId) &&
                reqId != expectedReqId)
                return false;

            if (root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.String)
                value = d.GetString();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
