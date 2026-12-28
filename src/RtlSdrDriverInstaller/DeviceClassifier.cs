namespace RtlSdrDriverInstaller;

internal enum RtlModel
{
    Unknown,
    BlogV3,
    BlogV4,
    BlogV4L
}

internal static class DeviceClassifier
{
    internal static RtlModel Classify(string? busDescription) =>
        busDescription?.Trim() switch
        {
            "RTL2838UHIDIR" => RtlModel.BlogV3,
            "Blog V4" => RtlModel.BlogV4,
            "Blog V4L" => RtlModel.BlogV4L,
            _ => RtlModel.Unknown
        };

    internal static string DisplayName(RtlModel model) => model switch
    {
        RtlModel.BlogV3 => "RTL-SDR Blog V3",
        RtlModel.BlogV4 => "RTL-SDR Blog V4",
        RtlModel.BlogV4L => "RTL-SDR Blog V4L",
        _ => "Dispositivo no reconocido"
    };

    internal static int RunSelfTest()
    {
        var cases = new[]
        {
            ("RTL2838UHIDIR", RtlModel.BlogV3),
            ("Blog V4", RtlModel.BlogV4),
            ("Blog V4L", RtlModel.BlogV4L),
            ("Bulk-In, Interface", RtlModel.Unknown),
            ("Generic RTL2832U", RtlModel.Unknown),
            (string.Empty, RtlModel.Unknown)
        };

        foreach (var (input, expected) in cases)
        {
            if (Classify(input) != expected)
            {
                Console.Error.WriteLine($"Fallo: '{input}' no produjo {expected}.");
                return 1;
            }
        }

        Console.WriteLine("Pruebas de clasificación superadas.");
        return 0;
    }
}

