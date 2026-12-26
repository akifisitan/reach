using FluentValidation;
using Reach.Infra.OptionsValidation;

namespace Reach.Module.SoapSearch;

internal sealed class SoapSearchOptions
{
    public const string SectionName = "SoapSearch";

    public string MetadataFilePath { get; set; } = "cached-metadata.json";
    public string LiveServerBasePath { get; set; } = string.Empty;
    public string ArchiveServerBasePath { get; set; } = string.Empty;
    public string LogPathPrefix { get; set; } = string.Empty;
    public int CreationTimeBufferInSeconds { get; set; }
    public int ZipCreationTimeBufferInSeconds { get; set; } = 5;
    public int MaxEnvelopeCharacters { get; set; } = SoapExtractionLimits.DefaultEnvelopeCharacters;
    public int? MaxFormattedCharacters { get; set; }
    public int MaxXmlDepth { get; set; } = SoapExtractionLimits.DefaultXmlDepth;

    public SoapExtractionLimits GetExtractionLimits() =>
        new(
            MaxEnvelopeCharacters,
            MaxFormattedCharacters ?? MaxEnvelopeCharacters * 2,
            MaxXmlDepth
        );
}

internal sealed class SoapSearchOptionsValidator : AbstractValidator<SoapSearchOptions>
{
    public SoapSearchOptionsValidator()
    {
        RuleFor(x => x.MetadataFilePath).NotEmpty();
        RuleFor(x => x.CreationTimeBufferInSeconds).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ZipCreationTimeBufferInSeconds).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxEnvelopeCharacters).InclusiveBetween(1, int.MaxValue / 2);
        RuleFor(x => x.MaxFormattedCharacters).GreaterThan(0);
        RuleFor(x => x.MaxXmlDepth).InclusiveBetween(1, SoapExtractionLimits.MaximumXmlDepth);

        RuleSet("Live", () => RuleFor(x => x.LiveServerBasePath).NotEmpty());
        RuleSet("Archive", () => RuleFor(x => x.ArchiveServerBasePath).NotEmpty());
    }

    public void ValidateForSearch(SoapSearchOptions options, SoapSearchStrategy? strategy)
    {
        var result = strategy switch
        {
            SoapSearchStrategy.Live => this.ValidateOptions(options, "Live"),
            SoapSearchStrategy.Archive => this.ValidateOptions(options, "Archive"),
            SoapSearchStrategy.Both => this.ValidateOptions(options, "Live", "Archive"),
            _ => this.ValidateOptions(options),
        };
        if (result.Failed)
        {
            throw new SoapSearchConfigurationException(result.FailureMessage);
        }
    }
}

internal readonly record struct SoapExtractionLimits(
    int EnvelopeCharacters,
    int FormattedCharacters,
    int XmlDepth
)
{
    public const int DefaultEnvelopeCharacters = 1_000_000;
    public const int DefaultXmlDepth = 64;

    // Bound the recursion in SoapEnvelopeFormatter.Write.
    public const int MaximumXmlDepth = 256;
    public static SoapExtractionLimits Default =>
        new(DefaultEnvelopeCharacters, 2 * DefaultEnvelopeCharacters, DefaultXmlDepth);
}
