// Preserve punctuation so distinct measure identifiers do not collapse.
namespace DAXRay.Core.Utils;

public static class NameNormalizer
{
    /// <summary>Fold case only for model and report comparisons.</summary>
    public static string Normalize(string fullName) => fullName.ToLowerInvariant();
}
