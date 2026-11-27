using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace AllConvert.Core.Services;

public sealed record BatchConversionMessage(string? PresetIdentifier, List<string> FilePaths);

/// <summary>
/// Aggregates multi-file Windows Explorer invocations into the single active AllConvert window
/// via a fast Named Pipe IPC channel.
/// </summary>
public sealed class IpcBatchService : IDisposable
{
    private readonly string _pipeName;
    private readonly CancellationTokenSource _cts = new();
    private Task? _serverTask;

    public IpcBatchService(string? customPipeName = null)
    {
        var user = Environment.UserName.Replace(' ', '_');
        _pipeName = string.IsNullOrWhiteSpace(customPipeName)
            ? $"AllConvert_IPC_Batch_{user}"
            : customPipeName;
    }

    public string PipeName => _pipeName;

    public void StartServer()
    {
        if (_serverTask is not null) return;
        _serverTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    public async Task<bool> TryForwardToPrimaryAsync(BatchConversionMessage message, int connectTimeoutMs = 250)
    {
        try
        {
            await using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.Asynchronous);
            await client.ConnectAsync(connectTimeoutMs);

            var payload = JsonSerializer.Serialize(message);
            var bytes = Encoding.UTF8.GetBytes(payload + "\n");
            await client.WriteAsync(bytes);
            await client.FlushAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(ct);

                using var reader = new StreamReader(server, Encoding.UTF8);
                var line = await reader.ReadLineAsync(ct);
                if (!string.IsNullOrWhiteSpace(line))
                {
                    var msg = JsonSerializer.Deserialize<BatchConversionMessage>(line);
                    if (msg is not null)
                    {
                        BatchReceived?.Invoke(this, msg);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                DiagnosticsLogger.Instance.Warn($"IPC listener warning: {ex.Message}");
                await Task.Delay(100, CancellationToken.None);
            }
        }
    }

    public void Dispose()
    {
        try { _cts.Cancel(); } catch { }
        _cts.Dispose();
    }

    public event EventHandler<BatchConversionMessage>? BatchReceived;
}
