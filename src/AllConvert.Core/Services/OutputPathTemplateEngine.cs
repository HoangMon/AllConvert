using System.Globalization;
using System.Text.RegularExpressions;
using AllConvert.Core.Models;

namespace AllConvert.Core.Services;

/// <summary>
/// Evaluates FileConverter-compatible output path templates:
/// (p), (p:d), (p:m), (p:v), (p:p), (f)/(F), (o)/(O), (i)/(I),
/// (d0)/(D0), (d1)/(D1), (n:i), (n:c), (d:format).
/// </summary>
public static partial class OutputPathTemplateEngine
{
    [GeneratedRegex(@"\((?<token>[^()]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex TokenRegex();

    public static string ResolveOutputPath(
        string inputFilePath,
        OutputType outputType,
        string? template,
        int? pageIndex = null,
        int? pageCount = null,
        DateTime? timestamp = null,
        bool ensureUnique = true)
    {
        var effectiveTemplate = string.IsNullOrWhiteSpace(template) ? "(p)(f)" : template.Trim();
        var fullInput = Path.GetFullPath(inputFilePath);
        var inputDir = EnsureTrailingSeparator(Path.GetDirectoryName(fullInput) ?? Directory.GetCurrentDirectory());
        var inputName = Path.GetFileNameWithoutExtension(fullInput);
        var inputExt = OutputTypeMetadata.NormalizeExtension(fullInput);
        var outputExt = OutputTypeMetadata.GetExtension(outputType);
        var now = timestamp ?? DateTime.Now;

        var ancestorDirs = GetAncestorDirectoryNames(fullInput);

        var evaluated = TokenRegex().Replace(effectiveTemplate, match =>
        {
            var raw = match.Groups["token"].Value;
            return EvaluateToken(
                raw,
                inputDir,
                inputName,
                inputExt,
                outputExt,
                ancestorDirs,
                pageIndex,
                pageCount,
                now,
                match.Value);
        });

        // Normalize path separators
        evaluated = evaluated.Replace('/', Path.DirectorySeparatorChar);

        // If relative path was produced, anchor it in the input file's directory
        if (!Path.IsPathRooted(evaluated))
        {
            evaluated = Path.Combine(inputDir, evaluated);
        }

        // Ensure output extension is appended unless already present
        var expectedDotExt = "." + outputExt;
        if (!evaluated.EndsWith(expectedDotExt, StringComparison.OrdinalIgnoreCase))
        {
            evaluated += expectedDotExt;
        }

        evaluated = SanitizeFullPath(evaluated);

        if (ensureUnique)
        {
            evaluated = EnsureUniqueFilePath(evaluated, fullInput);
        }

        return evaluated;
    }

    public static string EnsureUniqueFilePath(string candidatePath, string? inputFilePath = null)
    {
        var dir = Path.GetDirectoryName(candidatePath) ?? Directory.GetCurrentDirectory();
        var stem = Path.GetFileNameWithoutExtension(candidatePath);
        var ext = Path.GetExtension(candidatePath);

        var current = candidatePath;
        var counter = 2;

        while (File.Exists(current) ||
               (!string.IsNullOrEmpty(inputFilePath) &&
                string.Equals(Path.GetFullPath(current), Path.GetFullPath(inputFilePath), StringComparison.OrdinalIgnoreCase)))
        {
            current = Path.Combine(dir, $"{stem} ({counter}){ext}");
            counter++;
        }

        return current;
    }

    private static string EvaluateToken(
        string token,
        string inputDir,
        string inputName,
        string inputExt,
        string outputExt,
        List<string> ancestorDirs,
        int? pageIndex,
        int? pageCount,
        DateTime now,
        string fallbackLiteral)
    {
        switch (token)
        {
            case "p":
                return inputDir;
            case "P":
                return inputDir.ToUpperInvariant();
            case "p:d":
            case "P:D":
                return ApplyCase(EnsureTrailingSeparator(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), char.IsUpper(token[0]));
            case "p:m":
            case "P:M":
                return ApplyCase(EnsureTrailingSeparator(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)), char.IsUpper(token[0]));
            case "p:v":
            case "P:V":
                return ApplyCase(EnsureTrailingSeparator(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)), char.IsUpper(token[0]));
            case "p:p":
            case "P:P":
                return ApplyCase(EnsureTrailingSeparator(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)), char.IsUpper(token[0]));
            case "f":
                return inputName;
            case "F":
                return inputName.ToUpperInvariant();
            case "o":
                return outputExt.ToLowerInvariant();
            case "O":
                return outputExt.ToUpperInvariant();
            case "i":
                return inputExt.ToLowerInvariant();
            case "I":
                return inputExt.ToUpperInvariant();
            case "n:i":
            case "N:I":
                return pageIndex.HasValue ? pageIndex.Value.ToString(CultureInfo.InvariantCulture) : "1";
            case "n:c":
            case "N:C":
                return pageCount.HasValue ? pageCount.Value.ToString(CultureInfo.InvariantCulture) : "1";
        }

        // Ancestor folder (d0), (d1), (D0), (D1)...
        if ((token.StartsWith('d') || token.StartsWith('D')) &&
            token.Length >= 2 &&
            int.TryParse(token.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var depth))
        {
            var folder = depth >= 0 && depth < ancestorDirs.Count ? ancestorDirs[depth] : string.Empty;
            return char.IsUpper(token[0]) ? folder.ToUpperInvariant() : folder;
        }

        // Date format (d:yyyy-MM-dd) or (D:yyyy-MM-dd)
        if ((token.StartsWith("d:", StringComparison.Ordinal) || token.StartsWith("D:", StringComparison.Ordinal)) &&
            token.Length > 2)
        {
            var format = token[2..];
            try
            {
                var formatted = now.ToString(format, CultureInfo.InvariantCulture);
                formatted = SanitizeSegment(formatted);
                return char.IsUpper(token[0]) ? formatted.ToUpperInvariant() : formatted;
            }
            catch (FormatException)
            {
                return now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        return fallbackLiteral;
    }

    private static List<string> GetAncestorDirectoryNames(string fullFilePath)
    {
        var result = new List<string>();
        var current = Directory.GetParent(fullFilePath);
        while (current is not null && current.Parent is not null)
        {
            result.Add(current.Name);
            current = current.Parent;
        }
        return result;
    }

    private static string EnsureTrailingSeparator(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        return path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
    }

    private static string ApplyCase(string value, bool uppercase)
        => uppercase ? value.ToUpperInvariant() : value;

    private static string SanitizeSegment(string segment)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = segment.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (invalid.Contains(chars[i]))
            {
                chars[i] = '-';
            }
        }
        return new string(chars);
    }

    private static string SanitizeFullPath(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath) ?? string.Empty;
        var remainder = fullPath[root.Length..];
        var parts = remainder.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var sanitizedParts = parts.Select(SanitizeSegment).ToArray();
        return Path.Combine([root, .. sanitizedParts]);
    }
}
