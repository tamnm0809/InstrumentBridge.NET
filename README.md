# InstrumentBridge.NET

A simulated spectrometer for developing and testing .NET instrument software without hardware. A native C++ DLL plays the device; a C# class controls it.

This is a simulator written for this repository. It contains no third-party SDK, driver or firmware. The command set follows the publicly documented Ocean Optics USB2000+ protocol. The project is not affiliated with or endorsed by Ocean Optics, and it does not talk to real hardware.

## Architecture

```
your app
  -> SimSpecRuntime      C#, returns SimSpecErrorCode
  -> SimSpec_* exports   C ABI, cdecl, int32 results, negative = error
  -> Spec                driver: builds USB packets, averaging, boxcar, dark correction
  -> SpectrometerDevice  simulated device: commands, registers, EEPROM, sensor noise, faults
```

- `SimSpecRuntime` loads `SimSpec.dll` with `NativeLibrary` and binds each export to a cdecl delegate. It does not use `[DllImport]` or `SafeHandle`: the native side holds one device per process, so no handle crosses the boundary.
- `GetSpectrum` blocks for the exposure. `CancelSpectrum` or `CloseSystem` from another thread ends it early, and `GetSpectrumAsync` accepts a `CancellationToken`.
- The same seed and the same sequence of calls give the same spectra and the same faults.

| Path | Content |
|---|---|
| `Simulations/C++` | `SimSpec.dll` source and Visual Studio solution |
| `Sources/CSharp/InstrumentBridge` | C# runtime |
| `Sources/CSharp/InstrumentBridge.Console` | Console sample |
| `Sources/CSharp/InstrumentBridge.GUI` | WPF demo with a live spectrum and CSV export |
| `Sources/CSharp/InstrumentBridge.Tests` | xUnit tests, run against the real DLL |

## Build and run

Requires Windows x64, the .NET 8 SDK and Visual Studio 2022 with the C++ workload (toolset v143).

From the repository root in PowerShell, build the native DLL first:

```powershell
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -find MSBuild\**\Bin\MSBuild.exe | Select-Object -First 1
& $msbuild "Simulations\C++\os-support\SimSpec\SimSpec.sln" /p:Configuration=Release /p:Platform=x64
```

Then run the console sample, the WPF demo and the tests:

```powershell
dotnet run --project Sources\CSharp\InstrumentBridge.Console -c Release
dotnet run --project Sources\CSharp\InstrumentBridge.GUI -c Release
dotnet test Sources\CSharp\InstrumentBridge.sln -c Release
```

The C# configuration must match the native one: a Debug build needs the Debug DLL.

Sample output:

```
Simulated spectrometer
  API version  1.0.0.0
  Serial       SIM00001
  Pixels       2048
  Range        200.0 - 1100.0 nm
  Board temp   25.0 C

Clean, seed 1, 20 ms
  Lamp off     mean 550 counts
  Lamp on      max 33337 counts
  Saturated    no, 1 pixel(s) at max
  Highest peak 546.0 nm

Saturated, seed 1, 20 ms
  Lamp off     mean 556 counts
  Lamp on      max 65535 counts
  Saturated    yes, 92 pixel(s) at max
```

## Usage

```csharp
SimSpecRuntime device = SimSpecRuntime.GetInstance();

SimulationOption option = SimulationOption.Flaky;
option.Seed = 42;
device.ConfigureSimulation(option);

if (device.OpenSystem() == SimSpecErrorCode.Success)
{
    device.SetIntegrationTime(20000);
    device.SetLampEnable(true);
    SimSpecErrorCode code = device.GetSpectrum(out double[] spectrum);
}

SimSpecRuntime.Shutdown();
```

Integration time is in microseconds. The lamp is off after opening, so there are no peaks until `SetLampEnable(true)`.

Presets: `Clean`, `LowLight`, `Saturated`, and `Flaky`, which adds random busy, disconnect and lost-frame faults. Noise, drift, hot pixels, fault rates and spectral peaks can also be set individually.

## Known Limitations / Stubs

**Stubs**

- **External trigger:** the level, synchronization and edge modes behave the same. Each waits for one `FireTrigger` call.
- **Registers:** only `0x40` (lamp) and `0x2C` (trigger mode) affect the simulation. The others, including GPIO, only store or return values.
- **Plug-in count:** always 0.

**Not implemented**

- More than one device per process
- Absorbance, transmittance and reflectance measurements
- Detector nonlinearity and its correction

**Not verified**

- Nothing has been compared with a real USB2000+. Several noise, dark current and drift constants were chosen to look plausible, so do not use the output to judge sensitivity or detection limits.
- Only x64 is tested. The native Win32 configuration compiles but has not been run.

## License

MIT, see [LICENSE](LICENSE).
