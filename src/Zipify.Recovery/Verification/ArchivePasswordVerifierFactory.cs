using Zipify.Core;
using Zipify.Core.Abstractions;
using Zipify.Recovery.Abstractions;

namespace Zipify.Recovery.Verification;

/// <summary>
/// Builds an <see cref="ArchivePasswordVerifier"/> for an archive by resolving the right
/// read service from the Core provider (by signature). Keeps Recovery free of format-specific code.
/// </summary>
public sealed class ArchivePasswordVerifierFactory : IPasswordVerifierFactory
{
    private readonly IArchiveServiceProvider _provider;

    public ArchivePasswordVerifierFactory(IArchiveServiceProvider provider) => _provider = provider;

    public IPasswordVerifier Create(string archivePath)
    {
        var service = _provider.ResolveForFileAsync(archivePath).GetAwaiter().GetResult()
            ?? throw new UnsupportedArchiveException(archivePath);
        return new ArchivePasswordVerifier(service, archivePath);
    }
}
