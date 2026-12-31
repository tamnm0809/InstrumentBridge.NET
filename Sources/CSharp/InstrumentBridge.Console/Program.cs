using System.Globalization;
using InstrumentBridge;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

SimSpecRuntime device = SimSpecRuntime.GetInstance();
try
{
    PrintDeviceInfo();
    Measure("Clean", SimulationOption.Clean);
    Measure("Saturated", SimulationOption.Saturated);
    return 0;
}
catch (InvalidOperationException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
finally
{
    SimSpecRuntime.Shutdown();
}

void PrintDeviceInfo()
{
    Check(device.OpenSystem(), "OpenSystem");
    Check(device.GetAPIVersion(out string version), "GetAPIVersion");
    Check(device.GetSerialNumber(out string serialNumber), "GetSerialNumber");
    Check(device.GetNumOfPixel(out uint numOfPixel), "GetNumOfPixel");
    Check(device.GetWavelength(out double[] wavelength), "GetWavelength");
    Check(device.GetTemperature(out double celsius), "GetTemperature");
    Check(device.CloseSystem(), "CloseSystem");

    Console.WriteLine("Simulated spectrometer");
    Console.WriteLine($"  API version  {version}");
    Console.WriteLine($"  Serial       {serialNumber}");
    Console.WriteLine($"  Pixels       {numOfPixel}");
    Console.WriteLine($"  Range        {wavelength[0]:F1} - {wavelength[^1]:F1} nm");
    Console.WriteLine($"  Board temp   {celsius:F1} C");
}

void Measure(string name, SimulationOption option)
{
    Check(device.ConfigureSimulation(option), "ConfigureSimulation");
    Check(device.OpenSystem(), "OpenSystem");
    Check(device.SetIntegrationTime(20000), "SetIntegrationTime");
    Check(device.GetSpectrum(out double[] dark), "GetSpectrum");
    Check(device.SetLampEnable(true), "SetLampEnable");
    Check(device.GetSpectrum(out double[] spectrum), "GetSpectrum");
    Check(device.IsSaturated(out bool saturated), "IsSaturated");
    Check(device.GetWavelength(out double[] wavelength), "GetWavelength");
    Check(device.CloseSystem(), "CloseSystem");

    double max = spectrum.Max();
    Console.WriteLine();
    Console.WriteLine($"{name}, seed {option.Seed}, 20 ms");
    Console.WriteLine($"  Lamp off     mean {dark.Average():F0} counts");
    Console.WriteLine($"  Lamp on      max {max:F0} counts");
    Console.WriteLine($"  Saturated    {(saturated ? "yes" : "no")}, {spectrum.Count(c => c == max)} pixel(s) at max");
    if (!saturated)
        Console.WriteLine($"  Highest peak {wavelength[Array.IndexOf(spectrum, max)]:F1} nm");
}

static void Check(SimSpecErrorCode code, string operation)
{
    if (code != SimSpecErrorCode.Success)
        throw new InvalidOperationException($"{operation} failed: {code}");
}
