using Zipify.Recovery.Abstractions;
using Zipify.Recovery.Models;

namespace Zipify.Recovery.Generators;

/// <summary>Builds the right <see cref="ICandidateGenerator"/> for an <see cref="AttackConfig"/>.</summary>
public sealed class CandidateGeneratorFactory : ICandidateGeneratorFactory
{
    public ICandidateGenerator Create(AttackConfig config) => config.Kind switch
    {
        AttackKind.Dictionary => new DictionaryCandidateGenerator(
            config.Dictionary ?? throw new ArgumentException("Dictionary config is required for a dictionary attack.", nameof(config))),

        AttackKind.Mask => new MaskCandidateGenerator(
            config.Mask ?? throw new ArgumentException("Mask config is required for a mask attack.", nameof(config))),

        AttackKind.Hybrid => new HybridCandidateGenerator(
            config.Hybrid ?? throw new ArgumentException("Hybrid config is required for a hybrid attack.", nameof(config))),

        _ => throw new ArgumentOutOfRangeException(nameof(config), config.Kind, "Unknown attack kind."),
    };
}
