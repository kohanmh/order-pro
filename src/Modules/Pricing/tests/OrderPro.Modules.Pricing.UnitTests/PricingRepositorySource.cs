namespace OrderPro.Modules.Pricing.UnitTests;

internal static class PricingRepositorySource
{
    internal static string Read(string folder, string file, string method)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string path = Path.Combine(directory.FullName, "src", "Modules", "Pricing", "src",
                "OrderPro.Modules.Pricing.Infrastructure", folder, "Queries", file);
            if (File.Exists(path))
            {
                string source = File.ReadAllText(path);
                int marker = source.IndexOf(method + "(", StringComparison.Ordinal);
                if (marker < 0)
                {
                    throw new InvalidOperationException($"Repository method {method} not found.");
                }

                int next = source.IndexOf("    public async Task", marker, StringComparison.Ordinal);
                return next < 0 ? source[marker..] : source[marker..next];
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException($"Repository source {file} not found.");
    }
}
