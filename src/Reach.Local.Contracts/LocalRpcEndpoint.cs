using System.Security.Cryptography;
using System.Text;

namespace Reach.Local.Contracts;

public interface ILocalRpcEndpoint
{
    string PipeName { get; }
}

public sealed class LocalRpcEndpoint : ILocalRpcEndpoint
{
    public LocalRpcEndpoint(string? root)
    {
        if (string.IsNullOrEmpty(root))
        {
            PipeName = "ReachLocalRpcPipe";
            return;
        }

        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (OperatingSystem.IsWindows())
        {
            path = path.ToUpperInvariant();
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(path));
        PipeName = $"Reach-{Convert.ToHexString(hash)[..24]}";
    }

    public string PipeName { get; }
}
