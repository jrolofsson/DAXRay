using Newtonsoft.Json.Linq;

namespace DAXRay.Core.Utils
{
    public static class PlatformParser
    {
        public static string? GetLogicalId(string platformFilePath, SafeFiles? files = null)
        {
            SafeFiles.EnsureNoLinks(platformFilePath);
            if (!File.Exists(platformFilePath))
                return null;

            var json = (files ?? new SafeFiles()).ReadAllText(platformFilePath);
            var obj = JObject.Parse(json);
            return obj["config"]?["logicalId"]?.ToString();
        }
    }
}

