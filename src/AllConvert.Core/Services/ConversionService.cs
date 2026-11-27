using System.Collections.ObjectModel;
using AllConvert.Core.Engines;
using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

public sealed class ConversionService
{
    private readonly SettingsService _settingsService;
    private readonly ImageConversionEngine _imageEngine = new();
    private readonly FfmpegConversionEngine _ffmpegEngine = new();
    private readonly DocumentConversionEngine _documentEngine = new();
    private readonly Action<Action>? _uiDispatcher;
    private SemaphoreSlim _semaphore;
    private int _activeWorkers;

    public ConversionService(SettingsService settingsService, Action<Action>? uiDispatcher = null)
    {
        _settingsService = settingsService;
        _uiDispatcher = uiDispatcher;
        var initialConcurrency = Math.Clamp(_settingsService.Load().MaxSimultaneousConversions, 1, 16);
        _semaphore = new SemaphoreSlim(initialConcurrency, 16);
    }

    public ObservableCollection<ConversionJob> Jobs { get; } = [];

    public bool HasActiveJobs => Jobs.Any(j => j.State is ConversionState.Queued or ConversionState.Preparing or ConversionState.InProgress);

    public double OverallProgress
    {
        get
        {
            var snapshot = Jobs.ToArray();
            if (snapshot.Length == 0) return 0.0;
            return snapshot.Average(j => j.State switch
            {
                ConversionState.Done or ConversionState.Failed or ConversionState.Canceled => 1.0,
                _ => j.Progress
            });
        }
    }

    public IReadOnlyList<ConversionJob> EnqueueFiles(IEnumerable<string> filePaths, ConversionPreset preset)
    {
        var created = new List<ConversionJob>();

        foreach (var rawPath in filePaths)
        {
            if (string.IsNullOrWhiteSpace(rawPath) || !File.Exists(rawPath))
            {
                DiagnosticsLogger.Instance.Warn($"Skipped missing input file: '{rawPath}'");
                continue;
            }

            var fullPath = Path.GetFullPath(rawPath);
            var job = new ConversionJob
            {
                InputFilePath = fullPath,
                Preset = preset.Clone()
            };

            job.PropertyChanged += (_, _) => QueueProgressUpdated?.Invoke(this, EventArgs.Empty);

            DispatchToUi(() => Jobs.Add(job));
            created.Add(job);
            _ = ProcessJobAsync(job);
        }

        QueueProgressUpdated?.Invoke(this, EventArgs.Empty);
        return created;
    }

    public void CancelJob(ConversionJob job)
    {
        if (job.State is ConversionState.Done or ConversionState.Failed or ConversionState.Canceled)
        {
            return;
        }

        try
        {
            job.CancellationSource.Cancel();
        }
        catch { }

        if (job.State == ConversionState.Queued)
        {
            DispatchToUi(() =>
            {
                job.State = ConversionState.Canceled;
                job.StatusMessage = LocalizationService.Instance["Canceled"];
                job.EstimatedRemaining = null;
            });
            QueueProgressUpdated?.Invoke(this, EventArgs.Empty);
        }
    }

    public void CancelAll()
    {
        foreach (var job in Jobs.ToArray())
        {
            CancelJob(job);
        }
    }

    public void RetryJob(ConversionJob failedJob)
    {
        if (failedJob.State is not (ConversionState.Failed or ConversionState.Canceled))
        {
            return;
        }

        DispatchToUi(() => Jobs.Remove(failedJob));
        EnqueueFiles([failedJob.InputFilePath], failedJob.Preset);
    }

    public void ClearCompleted()
    {
        DispatchToUi(() =>
        {
            var removable = Jobs.Where(j => j.State is ConversionState.Done or ConversionState.Canceled or ConversionState.Failed).ToList();
            foreach (var item in removable)
            {
                Jobs.Remove(item);
            }
        });
        QueueProgressUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateConcurrency(int maxConcurrent)
    {
        var clamped = Math.Clamp(maxConcurrent, 1, 16);
        _semaphore = new SemaphoreSlim(clamped, 16);
    }

    private async Task ProcessJobAsync(ConversionJob job)
    {
        Interlocked.Increment(ref _activeWorkers);
        var acquired = false;

        try
        {
            await _semaphore.WaitAsync(job.CancellationSource.Token);
            acquired = true;

            job.CancellationSource.Token.ThrowIfCancellationRequested();

            DispatchToUi(() =>
            {
                job.State = ConversionState.InProgress;
                job.StartedAt = DateTimeOffset.UtcNow;
                job.Progress = 0.02;
                job.StatusMessage = LocalizationService.Instance["InProgress"];
                job.ErrorMessage = null;
            });

            var settings = _settingsService.Load();
            var inputExt = OutputTypeMetadata.NormalizeExtension(job.InputFilePath);
            var outCategory = OutputTypeMetadata.GetCategory(job.Preset.OutputType);

            DiagnosticsLogger.Instance.Info($"Starting job [{job.Preset.Name}] '{job.InputFilePath}' -> .{OutputTypeMetadata.GetExtension(job.Preset.OutputType)}");

            if (outCategory == OutputCategory.Document)
            {
                await _documentEngine.ConvertAsync(job, job.CancellationSource.Token);
            }
            else if (OutputTypeMetadata.RequiresFfmpeg(job.Preset.OutputType, inputExt))
            {
                await _ffmpegEngine.ConvertAsync(job, settings, job.CancellationSource.Token);
            }
            else
            {
                await _imageEngine.ConvertAsync(job, job.CancellationSource.Token);
            }

            // Apply post-conversion action on input file
            PostConversionHelper.ApplyInputAction(job.InputFilePath, job.Preset.InputPostConversionAction);

            DispatchToUi(() =>
            {
                job.Progress = 1.0;
                job.CompletedAt = DateTimeOffset.UtcNow;
                job.EstimatedRemaining = null;
                job.State = ConversionState.Done;
                job.StatusMessage = LocalizationService.Instance["Done"];
            });

            DiagnosticsLogger.Instance.Info($"Completed job '{job.InputFileName}' -> '{job.OutputFilePath}'");
            JobCompleted?.Invoke(this, job);
        }
        catch (OperationCanceledException)
        {
            DispatchToUi(() =>
            {
                job.CompletedAt = DateTimeOffset.UtcNow;
                job.EstimatedRemaining = null;
                job.State = ConversionState.Canceled;
                job.StatusMessage = LocalizationService.Instance["Canceled"];
            });
            DiagnosticsLogger.Instance.Warn($"Canceled job '{job.InputFileName}'.");
        }
        catch (Exception ex)
        {
            DispatchToUi(() =>
            {
                job.CompletedAt = DateTimeOffset.UtcNow;
                job.EstimatedRemaining = null;
                job.State = ConversionState.Failed;
                job.ErrorMessage = ex.Message;
                job.StatusMessage = LocalizationService.Instance["Failed"];
            });
            DiagnosticsLogger.Instance.Error($"Job failed for '{job.InputFileName}': {ex}");
        }
        finally
        {
            if (acquired)
            {
                try { _semaphore.Release(); } catch { }
            }

            QueueProgressUpdated?.Invoke(this, EventArgs.Empty);

            if (Interlocked.Decrement(ref _activeWorkers) == 0)
            {
                BatchCompleted?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void DispatchToUi(Action action)
    {
        if (_uiDispatcher is not null)
        {
            _uiDispatcher(action);
        }
        else
        {
            action();
        }
    }

    public event EventHandler? QueueProgressUpdated;
    public event EventHandler<ConversionJob>? JobCompleted;
    public event EventHandler? BatchCompleted;
}
