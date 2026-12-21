// Shared budget for one sequential analysis run.
using System.IO.Enumeration;
using System.Text;

namespace DAXRay.Core.Utils;

/// <summary>Reject links and over-budget input instead of silently omitting evidence.</summary>
/// <remarks>@decision Require an immutable checkout. Path checks cannot prevent concurrent link swaps.</remarks>
public sealed class SafeFiles
{
    public const int MaxFileBytes = 16 * 1024 * 1024;
    private long remainingBytes = 128 * 1024 * 1024;
    private int remainingEntries = 100_000;

    /// <summary>Check even dangling links in existing components of a prospective path.</summary>
    public static void EnsureNoLinks(string path)
    {
        for (var item = new DirectoryInfo(Path.GetFullPath(path)); item != null; item = item.Parent)
        {
            if (item.LinkTarget != null || (item.Exists && item.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                throw new IOException("Linked paths are unsupported.");
        }
    }

    /// <summary>Discover matching files within the scan budget.</summary>
    public IEnumerable<string> Files(string root, string pattern) => Walk(root, pattern, false, 0);

    /// <summary>Discover matching directories within the scan budget.</summary>
    public IEnumerable<string> Directories(string root, string pattern) => Walk(root, pattern, true, 0);

    /// <summary>Enumerate lazily and check every child before descending.</summary>
    private IEnumerable<string> Walk(string root, string pattern, bool directories, int depth)
    {
        if (depth == 0) EnsureNoLinks(root);
        if (depth > 32) throw new IOException("Directory depth exceeded.");
        foreach (var item in new DirectoryInfo(root).EnumerateFileSystemInfos())
        {
            if (--remainingEntries < 0) throw new IOException("Directory entry limit exceeded.");
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Linked input.");
            if ((item is DirectoryInfo) == directories && FileSystemName.MatchesSimpleExpression(pattern, item.Name, true))
                yield return item.FullName;
            if (item is DirectoryInfo)
                foreach (var child in Walk(item.FullName, pattern, directories, depth + 1))
                    yield return child;
        }
    }

    /// <summary>Read only the declared length and reject changes to the input during reading.</summary>
    public string ReadAllText(string path)
    {
        EnsureNoLinks(path);
        using var stream = File.OpenRead(path);
        var length = stream.Length;
        if (length > MaxFileBytes || (remainingBytes -= length) < 0)
            throw new IOException("Input size exceeded.");
        var bytes = new byte[(int)length];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException("Input changed.");
        using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true));
        return reader.ReadToEnd();
    }
}
