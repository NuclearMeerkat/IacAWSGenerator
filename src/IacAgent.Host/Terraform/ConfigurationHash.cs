using System.Security.Cryptography;
using System.Text;

namespace IacAgent.Host.Terraform;

/// <summary>
/// Fingerprints the Terraform files so a later run can tell whether what was derived from them is
/// stale. The <c>.tf</c> files are the truth about what is declared; <c>inventory.json</c> and
/// everything beside it are a cache of having read them, and somebody will edit a file by hand.
/// </summary>
internal static class ConfigurationHash
{
    /// <summary>Hashes each file's name and content, in the order given.</summary>
    public static string Of(string directory, IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(files);
        var builder = new StringBuilder();
        foreach (var file in files)
        {
            builder.Append(file).Append('\n').Append(Content(Path.Combine(directory, file))).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static string Content(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }
}
