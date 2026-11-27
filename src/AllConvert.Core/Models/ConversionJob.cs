using System.ComponentModel;
using System.Runtime.CompilerServices;
using AllConvert.Core.Services;

namespace AllConvert.Core.Models;

public sealed class ConversionJob : INotifyPropertyChanged
{
    private ConversionState _state = ConversionState.Queued;
    private double _progress;
    private string _statusMessage = LocalizationService.Instance["Queued"];
    private string? _errorMessage;
    private string _outputFilePath = string.Empty;
    private TimeSpan? _estimatedRemaining;
    private DateTimeOffset? _startedAt;
    private DateTimeOffset? _completedAt;

    public Guid Id { get; } = Guid.NewGuid();
    public required string InputFilePath { get; init; }
    public required ConversionPreset Preset { get; init; }
    public List<string> GeneratedFiles { get; } = [];
    public CancellationTokenSource CancellationSource { get; } = new();

    public string InputFileName => Path.GetFileName(InputFilePath);
    public string InputDirectory => Path.GetDirectoryName(InputFilePath) ?? string.Empty;
    public string OutputExtension => OutputTypeMetadata.GetExtension(Preset.OutputType).ToUpperInvariant();

    public string OutputFilePath
    {
        get => _outputFilePath;
        set
        {
            if (SetField(ref _outputFilePath, value))
            {
                OnPropertyChanged(nameof(OutputFileName));
            }
        }
    }

    public string OutputFileName => string.IsNullOrEmpty(OutputFilePath)
        ? string.Empty
        : Path.GetFileName(OutputFilePath);

    public ConversionState State
    {
        get => _state;
        set => SetField(ref _state, value);
    }

    public double Progress
    {
        get => _progress;
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (SetField(ref _progress, clamped))
            {
                OnPropertyChanged(nameof(ProgressPercent));
            }
        }
    }

    public int ProgressPercent => (int)Math.Round(Progress * 100.0);

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set => SetField(ref _errorMessage, value);
    }

    public TimeSpan? EstimatedRemaining
    {
        get => _estimatedRemaining;
        set
        {
            if (SetField(ref _estimatedRemaining, value))
            {
                OnPropertyChanged(nameof(EstimatedRemainingText));
            }
        }
    }

    public string EstimatedRemainingText
    {
        get
        {
            if (State != ConversionState.InProgress || EstimatedRemaining is null)
            {
                return string.Empty;
            }

            var eta = EstimatedRemaining.Value;
            if (eta.TotalHours >= 1)
            {
                return $"{(int)eta.TotalHours}h {eta.Minutes:D2}m";
            }

            if (eta.TotalMinutes >= 1)
            {
                return $"{eta.Minutes}m {eta.Seconds:D2}s";
            }

            return $"{Math.Max(1, (int)Math.Ceiling(eta.TotalSeconds))}s";
        }
    }

    public DateTimeOffset? StartedAt
    {
        get => _startedAt;
        set => SetField(ref _startedAt, value);
    }

    public DateTimeOffset? CompletedAt
    {
        get => _completedAt;
        set => SetField(ref _completedAt, value);
    }

    public void UpdateProgress(double progress, string? status = null)
    {
        Progress = progress;
        if (!string.IsNullOrWhiteSpace(status))
        {
            StatusMessage = status;
        }

        if (StartedAt.HasValue && progress is > 0.03 and < 0.995)
        {
            var elapsed = DateTimeOffset.UtcNow - StartedAt.Value;
            if (elapsed.TotalSeconds >= 0.4)
            {
                var remainingSec = elapsed.TotalSeconds * ((1.0 - progress) / progress);
                if (remainingSec is > 0 and < 86400)
                {
                    EstimatedRemaining = TimeSpan.FromSeconds(remainingSec);
                }
            }
        }
        else
        {
            EstimatedRemaining = null;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
