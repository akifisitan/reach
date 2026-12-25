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
    public Dictionary<string, string> ApplicationEncodings { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
    public int MaxEnvelopeCharacters { get; set; } = SoapExtractionLimits.DefaultEnvelopeCharacters;
    public int? MaxFormattedCharacters { get; set; }
    public int MaxXmlDepth { get; set; } = SoapExtractionLimits.DefaultXmlDepth;

    public SoapExtractionLimits GetExtractionLimits()
    {
        if (MaxEnvelopeCharacters is <= 0 or > int.MaxValue / 2 || MaxFormattedCharacters is <= 0)
        {
            throw new SoapSearchConfigurationException(
                "SOAP envelope and formatted character limits must be positive and in range."
            );
        }

        if (MaxXmlDepth is < 1 or > SoapExtractionLimits.MaximumXmlDepth)
        {
            throw new SoapSearchConfigurationException(
                $"SoapSearch:MaxXmlDepth must be between 1 and {SoapExtractionLimits.MaximumXmlDepth}."
            );
        }

        return new(
            MaxEnvelopeCharacters,
            MaxFormattedCharacters ?? MaxEnvelopeCharacters * 2,
            MaxXmlDepth
        );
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
