using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AllConvert.App.ViewModels;
using AllConvert.Core.Services;
using Microsoft.Win32;

namespace AllConvert.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private Point _dragStartPoint;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
    }

    private void ImportPresets_Click(object sender, RoutedEventArgs e)
    {
        var vi = LocalizationService.Instance.IsVietnamese;
        var dlg = new OpenFileDialog
        {
            Title = vi ? "Nhập danh sách Preset (.xml)" : "Import Conversion Presets (.xml)",
            Filter = "XML Preset Files (*.xml)|*.xml|All Files (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                _viewModel.ImportPresetsFromFile(dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    vi ? $"Không thể nhập Preset:\n{ex.Message}" : $"Failed to import presets:\n{ex.Message}",
                    vi ? "Lỗi nhập XML" : "Import Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }

    private void ExportPresets_Click(object sender, RoutedEventArgs e)
    {
        var vi = LocalizationService.Instance.IsVietnamese;
        var dlg = new SaveFileDialog
        {
            Title = vi ? "Xuất danh sách Preset (.xml)" : "Export Conversion Presets (.xml)",
            FileName = "AllConvert_Presets.xml",
            Filter = "XML Preset Files (*.xml)|*.xml"
        };

        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                _viewModel.ExportPresetsToFile(dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    vi ? $"Không thể xuất Preset:\n{ex.Message}" : $"Failed to export presets:\n{ex.Message}",
                    vi ? "Lỗi xuất XML" : "Export Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }

    private void BrowseFfmpeg_Click(object sender, RoutedEventArgs e)
    {
        var vi = LocalizationService.Instance.IsVietnamese;
        var dlg = new OpenFileDialog
        {
            Title = vi ? "Chọn file thực thi ffmpeg.exe" : "Select ffmpeg.exe",
            Filter = "FFmpeg Executable (ffmpeg.exe)|ffmpeg.exe|Executables (*.exe)|*.exe"
        };

        if (dlg.ShowDialog(this) == true)
        {
            _viewModel.CustomFfmpegPath = dlg.FileName;
            _ = _viewModel.RefreshSystemStatusAsync();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // Drag & Drop Reordering of Presets
    private void PresetsListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
    }

    private void PresetsListBox_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var currentPos = e.GetPosition(null);
        var diff = _dragStartPoint - currentPos;

        if (Math.Abs(diff.X) <= SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(diff.Y) <= SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (PresetsListBox.SelectedItem is PresetEditorItem selected)
        {
            DragDrop.DoDragDrop(PresetsListBox, selected, DragDropEffects.Move);
        }
    }

    private void PresetsListBox_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(PresetEditorItem))) return;
        var droppedData = e.Data.GetData(typeof(PresetEditorItem)) as PresetEditorItem;
        var target = FindAncestorDataContext<PresetEditorItem>(e.OriginalSource as DependencyObject);

        if (droppedData is not null && target is not null && !ReferenceEquals(droppedData, target))
        {
            _viewModel.MovePresetItem(droppedData, target);
        }
    }

    private static T? FindAncestorDataContext<T>(DependencyObject? current) where T : class
    {
        while (current is not null)
        {
            if (current is FrameworkElement fe && fe.DataContext is T match)
            {
                return match;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
