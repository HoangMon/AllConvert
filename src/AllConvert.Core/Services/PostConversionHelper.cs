using AllConvert.Core.Models;
using Microsoft.VisualBasic.FileIO;

namespace AllConvert.Core.Services;

public static class PostConversionHelper
{
    public const string ArchiveFolderName = "Conversion Archives";

    public static void ApplyInputAction(string inputFilePath, InputPostConversionAction action)
    {
        if (action == InputPostConversionAction.None || !File.Exists(inputFilePath))
        {
            return;
        }

        switch (action)
        {
            case InputPostConversionAction.MoveToArchive:
            {
                var inputDir = Path.GetDirectoryName(inputFilePath) ?? Directory.GetCurrentDirectory();
                var archiveDir = Path.Combine(inputDir, ArchiveFolderName);
                Directory.CreateDirectory(archiveDir);
                var target = OutputPathTemplateEngine.EnsureUniqueFilePath(
                    Path.Combine(archiveDir, Path.GetFileName(inputFilePath)));
                File.Move(inputFilePath, target);
                DiagnosticsLogger.Instance.Info($"Archived input file '{inputFilePath}' -> '{target}'");
                break;
            }
            case InputPostConversionAction.Delete:
            {
                File.Delete(inputFilePath);
                DiagnosticsLogger.Instance.Info($"Deleted input file '{inputFilePath}' after successful conversion.");
                break;
            }
            case InputPostConversionAction.RecycleBin:
            {
                if (OperatingSystem.IsWindows())
                {
                    FileSystem.DeleteFile(inputFilePath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                    DiagnosticsLogger.Instance.Info($"Moved input file '{inputFilePath}' to Recycle Bin.");
                }
                else
                {
                    File.Delete(inputFilePath);
                }
                break;
            }
        }
    }
}
