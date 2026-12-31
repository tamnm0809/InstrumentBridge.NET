using System.Diagnostics;
using Xunit;

namespace InstrumentBridge.Tests
{
    public class SimSpecRuntimeTests : IDisposable
    {
        private const uint Seed = 1;

        public void Dispose() => SimSpecRuntime.Shutdown();

        private static SimSpecRuntime Open(SimulationOption? option = null, SpectralPeak[]? peaks = null, bool lamp = false)
        {
            var device = SimSpecRuntime.GetInstance();
            Ok(device.CloseSystem());
            Ok(device.ConfigureSimulation(option ?? new SimulationOption { Seed = Seed }));
            Ok(device.ConfigurePeaks(peaks));
            Ok(device.OpenSystem());
            Ok(device.SetLampEnable(lamp));
            return device;
        }

        private static void Ok(SimSpecErrorCode code) => Assert.Equal(SimSpecErrorCode.Success, code);

        private static double[] Acquire(SimSpecRuntime device)
        {
            Ok(device.GetSpectrum(out var spectrum));
            Assert.Equal(2048, spectrum.Length);
            return spectrum;
        }

        [Fact]
        public void DefaultCalibration()
        {
            var device = Open(peaks: [new SpectralPeak(650, 3000, 2)], lamp: true);
            var counts = Acquire(device);
            Ok(device.GetWavelength(out var wavelength));

            Assert.Equal(200, wavelength[0], 4);
            Assert.Equal(1100, wavelength[^1], 4);
            Assert.InRange(wavelength[Array.IndexOf(counts, counts.Max())], 648, 652);
        }

        [Fact]
        public void CustomCalibration()
        {
            var expected = Acquire(Open(lamp: true));
            var device = Open(lamp: true);
            double[] coefs = [300, 0.4, -1e-5, 1e-9];
            Ok(device.SetWavelengthCalibration(coefs));

            Ok(device.GetWavelengthCalibration(out var stored));
            Ok(device.GetWavelength(out var wavelength));
            Assert.Equal(coefs, stored);
            Assert.Equal(300 + 1000 * (0.4 + 1000 * (-1e-5 + 1000 * 1e-9)), wavelength[1000]);
            Assert.Equal(expected, Acquire(device));
        }

        [Theory]
        [InlineData(200, 0.5, -1e-3)]
        [InlineData(200, 0, 0)]
        [InlineData(double.NaN, 0.5, 0)]
        [InlineData(200, 0.5, -1e-100)]
        public void InvalidCalibration(double c0, double c1, double c2)
        {
            var device = Open();
            Ok(device.GetWavelengthCalibration(out var before));
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.SetWavelengthCalibration([c0, c1, c2, 0]));
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.SetWavelengthCalibration([200, 0.5]));
            Ok(device.GetWavelengthCalibration(out var after));
            Assert.Equal(before, after);
        }

        [Fact]
        public void Saturation()
        {
            var device = Open(lamp: true);
            Ok(device.GetMaxIntensity(out var max));
            Assert.DoesNotContain(max, Acquire(device));
            Ok(device.IsSaturated(out var saturated));
            Assert.False(saturated);

            var option = SimulationOption.Saturated;
            option.Seed = Seed;
            var counts = Acquire(Open(option, lamp: true));
            Ok(device.IsSaturated(out saturated));
            Assert.True(saturated);
            Assert.True(counts.Count(c => c == max) > 10);
            Assert.Contains(counts, c => c < max);
            Assert.True(counts[..20].Average() + 500 < counts[20..].Min());
        }

        [Fact]
        public void DarkCurrent()
        {
            var device = Open(peaks: []);
            var reference = Acquire(device).Average();
            Ok(device.SetTemperature(60));
            var warm = Acquire(device).Average();
            Ok(device.SetIntegrationTime(40000));
            var warmAndLong = Acquire(device).Average();

            Assert.InRange(warm - reference, 58, 69);
            Assert.InRange((warmAndLong - reference) / (warm - reference), 3.8, 4.4);
        }

        [Fact]
        public void SameSeedSameFrames()
        {
            var expected = Frames(42);
            Assert.Equal(expected, Frames(42));
            Assert.NotEqual(expected, Frames(43));

            static double[][] Frames(uint seed)
            {
                var option = SimulationOption.LowLight;
                option.Seed = seed;
                var device = Open(option, lamp: true);
                return [Acquire(device), Acquire(device), Acquire(device)];
            }
        }

        [Fact]
        public void FlakyFaultsAndReconnect()
        {
            var option = SimulationOption.Flaky;
            option.Seed = 7;
            var device = Open(option, lamp: true);
            Ok(device.SetIntegrationTime(2000));
            Ok(device.SetTemperature(40));
            Ok(device.SetResponseTimeout(100));
            int frames = 0, busy = 0, timeouts = 0, disconnects = 0;

            for (var i = 0; i < 200; i++)
            {
                switch (device.GetSpectrum(out _))
                {
                    case SimSpecErrorCode.Success: frames++; break;
                    case SimSpecErrorCode.IOTimeout: timeouts++; break;
                    case SimSpecErrorCode.SpectrometerBusy: busy++; break;
                    case SimSpecErrorCode.IOConnectionFailed:
                        disconnects++;
                        Assert.Equal(SimSpecErrorCode.IOConnectionFailed, device.GetLastError());
                        Assert.Equal(SimSpecErrorCode.IOConnectionFailed, device.GetLampEnable(out _));
                        Ok(device.Reconnect());
                        Ok(device.GetLampEnable(out var lamp));
                        Ok(device.GetTemperature(out var celsius));
                        Ok(device.GetIntegrationTime(out var microsec));
                        Assert.True(lamp);
                        Assert.Equal(40, celsius, 2);
                        Assert.Equal(2000u, microsec);
                        break;
                    default: Assert.Fail("unexpected error"); break;
                }
            }

            Assert.True(frames > 100, $"frames: {frames}");
            Assert.True(busy > 0 && timeouts > 0 && disconnects > 0, $"{busy}/{timeouts}/{disconnects}");
        }

        [Fact]
        public async Task CancelLongExposure()
        {
            var device = Open();
            Ok(device.SetIntegrationTime(30_000_000));
            var elapsed = Stopwatch.StartNew();
            using var cancellation = new CancellationTokenSource();

            var acquisition = device.GetSpectrumAsync(cancellation.Token);
            await Task.Delay(100);
            Assert.False(acquisition.IsCompleted);
            Assert.Equal(SimSpecErrorCode.SpectrometerBusy, device.GetSpectrum(out _));
            Assert.Equal(SimSpecErrorCode.SpectrometerBusy, device.SetLampEnable(true));
            Assert.Equal(SimSpecErrorCode.SpectrometerBusy, device.Reconnect());
            cancellation.Cancel();
            Assert.Equal(SimSpecErrorCode.SpectrometerCanceled, (await acquisition).Code);

            for (var i = 0; i < 50; i++)
            {
                using var immediate = new CancellationTokenSource();
                acquisition = device.GetSpectrumAsync(immediate.Token);
                immediate.Cancel();
                Assert.Equal(SimSpecErrorCode.SpectrometerCanceled, (await acquisition).Code);
            }
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10));

            Ok(device.CancelSpectrum());
            Ok(device.SetIntegrationTime(1000));
            Acquire(device);
        }

        [Fact]
        public async Task CancelContinuous()
        {
            var device = Open();
            Ok(device.SetScanToAverage(3));
            using var cancellation = new CancellationTokenSource();
            var frames = 0;
            SimSpecErrorCode code;
            while ((code = (await device.GetSpectrumAsync(cancellation.Token)).Code) == SimSpecErrorCode.Success)
            {
                if (++frames == 5)
                    cancellation.Cancel();
            }

            Assert.Equal(SimSpecErrorCode.SpectrometerCanceled, code);
            Assert.Equal(5, frames);
            Acquire(device);
        }

        [Fact]
        public async Task CloseAndDisposeDuringAcquisition()
        {
            var elapsed = Stopwatch.StartNew();
            var device = Open();
            Assert.Equal(SimSpecErrorCode.NeedCloseSystem, device.OpenSystem());
            Assert.Equal(SimSpecErrorCode.NeedCloseSystem, device.ConfigurePeaks(null));

            Ok(device.SetIntegrationTime(30_000_000));
            var acquisition = device.GetSpectrumAsync();
            await Task.Delay(100);
            Ok(device.CloseSystem());
            Assert.Equal(SimSpecErrorCode.HandleInvalid, (await acquisition).Code);
            Assert.Equal(SimSpecErrorCode.HandleInvalid, device.GetSpectrum(out _));

            Ok(device.OpenSystem());
            Ok(device.SetIntegrationTime(30_000_000));
            acquisition = device.GetSpectrumAsync();
            await Task.Delay(100);
            device.Dispose();
            device.Dispose();
            Assert.Equal(SimSpecErrorCode.HandleInvalid, (await acquisition).Code);
            Assert.Equal(SimSpecErrorCode.HandleInvalid, device.GetSpectrum(out _));

            Acquire(Open());
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10));
        }

        [Fact]
        public void InformationAndRegisters()
        {
            var device = Open();
            Ok(device.GetAPIVersion(out var version));
            Assert.Equal("1.0.0.0", version);
            Ok(device.GetSerialNumber(out var serial));
            Assert.Equal("SIM00001", serial);
            Ok(device.GetPluginCount(out var plugins));
            Assert.Equal(0u, plugins);

            Ok(device.WriteInformation(0, "123456789012345"));
            Ok(device.ReadInformation(0, out serial));
            Assert.Equal("123456789012345", serial);
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.WriteInformation(0, "1234567890123456"));
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.WriteInformation(0, "đo"));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.WriteInformation(20, "1"));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.ReadInformation(20, out _));

            Ok(device.SetTriggerMode(TriggerMode.ExternalEdge));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetTriggerMode((TriggerMode)4));
            Ok(device.ReadRegister(0x2C, out var value));
            Assert.Equal(3, value);
            Ok(device.WriteRegister(0x40, 1));
            Ok(device.GetLampEnable(out var lamp));
            Assert.True(lamp);
            Ok(device.WriteRegister(0x64, 0));
            Ok(device.ReadRegister(0x64, out value));
            Assert.Equal(0x5501, value);

            Ok(device.SetIntegrationTime(1234));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetIntegrationTime(66_000_000));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetIntegrationTime(999));
            Ok(device.GetIntegrationTime(out var microsec));
            Assert.Equal(1230u, microsec);
            Ok(device.SetTemperature(-20));
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.SetTemperature(double.NaN));
            Ok(device.GetTemperature(out var celsius));
            Assert.Equal(-20, celsius, 2);
        }

        [Fact]
        public void SettingsReadBack()
        {
            var device = Open();
            AssertSettings(1, 0, true, false, TriggerMode.Normal, 500);

            Ok(device.SetScanToAverage(4));
            Ok(device.SetBoxcarWidth(3));
            Ok(device.SetPowerEnable(false));
            Ok(device.SetElectricDarkCorrection(true));
            Ok(device.SetTriggerMode(TriggerMode.ExternalLevel));
            Ok(device.SetResponseTimeout(250));
            AssertSettings(4, 3, false, true, TriggerMode.ExternalLevel, 250);

            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetScanToAverage(0));
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetBoxcarWidth(2049));
            Ok(device.Reconnect());
            AssertSettings(4, 3, false, true, TriggerMode.ExternalLevel, 250);

            Ok(device.CloseSystem());
            Assert.Equal(SimSpecErrorCode.HandleInvalid, device.GetScanToAverage(out _));
            Assert.Equal(SimSpecErrorCode.HandleInvalid, device.GetBoxcarWidth(out _));
            Assert.Equal(SimSpecErrorCode.HandleInvalid, device.GetPowerEnable(out _));

            void AssertSettings(uint scans, uint width, bool power, bool dark, TriggerMode mode, uint timeout)
            {
                Ok(device.GetScanToAverage(out var actualScans));
                Ok(device.GetBoxcarWidth(out var actualWidth));
                Ok(device.GetPowerEnable(out var actualPower));
                Ok(device.GetElectricDarkCorrection(out var actualDark));
                Ok(device.GetTriggerMode(out var actualMode));
                Ok(device.GetResponseTimeout(out var actualTimeout));
                Assert.Equal((scans, width, power, dark, mode, timeout),
                    (actualScans, actualWidth, actualPower, actualDark, actualMode, actualTimeout));
            }
        }

        [Fact]
        public async Task ExternalTrigger()
        {
            var device = Open();
            Ok(device.SetTriggerMode(TriggerMode.ExternalEdge));
            Ok(device.SetResponseTimeout(100));
            Assert.Equal(SimSpecErrorCode.IOTimeout, device.GetSpectrum(out _));

            Ok(device.SetResponseTimeout(10000));
            var acquisition = device.GetSpectrumAsync();
            await Task.Delay(100);
            Assert.False(acquisition.IsCompleted);
            Ok(device.FireTrigger());
            Ok((await acquisition).Code);
        }

        [Fact]
        public void PowerDown()
        {
            var device = Open();
            Ok(device.SetResponseTimeout(50));
            Ok(device.SetPowerEnable(false));
            Assert.Equal(SimSpecErrorCode.IOTimeout, device.GetSpectrum(out _));
            Ok(device.SetPowerEnable(true));
            Ok(device.SetResponseTimeout(5000));
            Acquire(device);
        }

        [Fact]
        public void ScanToAverageReducesNoise()
        {
            var option = SimulationOption.LowLight;
            option.Seed = Seed;
            var device = Open(option, []);
            Ok(device.SetIntegrationTime(1000));
            var single = Noise(Acquire(device));
            Ok(device.SetScanToAverage(16));
            Assert.InRange(single / Noise(Acquire(device)), 3, 5);
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetScanToAverage(0));
        }

        [Fact]
        public void BoxcarAveragesNeighbours()
        {
            var raw = Acquire(Open(lamp: true));
            var device = Open(lamp: true);
            Ok(device.SetBoxcarWidth(2));
            var actual = Acquire(device);

            Assert.Equal(raw[..20], actual[..20]);
            Assert.Equal(raw[20..23].Average(), actual[20], 6);
            Assert.Equal(raw[998..1003].Average(), actual[1000], 6);
            Assert.Equal(raw[^3..].Average(), actual[^1], 6);
            Assert.Equal(SimSpecErrorCode.OutOfRange, device.SetBoxcarWidth(2049));
        }

        [Fact]
        public void ElectricDark()
        {
            var device = Open(lamp: true);
            Ok(device.SetElectricDarkCorrection(true));
            var counts = Acquire(device);
            Assert.Equal(0, counts[..18].Average(), 6);
            Assert.InRange(counts[1000..1010].Average(), 0, 60);
        }

        [Fact]
        public void LampSwitchesThePeaks()
        {
            var device = Open();
            var off = Acquire(device);
            Ok(device.SetLampEnable(true));
            var on = Acquire(device);
            Ok(device.WriteRegister(0x40, 0));
            var offAgain = Acquire(device);

            Ok(device.GetWavelength(out var wavelength));
            Assert.InRange(wavelength[Array.IndexOf(on, on.Max())], 544, 548);
            Assert.True(on.Max() > 5000);
            Assert.True(off.Max() - off.Average() < 50);
            Assert.True(offAgain.Max() - offAgain.Average() < 50);

            var noPeaks = Acquire(Open(peaks: [], lamp: true));
            Assert.True(noPeaks.Max() - noPeaks.Average() < 50);
        }

        [Fact]
        public void CustomOption()
        {
            var device = Open(new SimulationOption { BusyPercent = 100 });
            for (var i = 0; i < 20; i++)
                Assert.Equal(SimSpecErrorCode.SpectrometerBusy, device.GetSpectrum(out _));

            Open(new SimulationOption { DisconnectPercent = 100 }, lamp: true);
            for (var i = 0; i < 3; i++)
            {
                Assert.Equal(SimSpecErrorCode.IOConnectionFailed, device.GetSpectrum(out _));
                Ok(device.Reconnect());
            }

            var quiet = Noise(Acquire(Open(new SimulationOption { ReadNoise = 1 }, [])));
            var noisy = Noise(Acquire(Open(new SimulationOption { ReadNoise = 100 }, [])));
            Assert.True(noisy > 20 * quiet);
        }

        [Fact]
        public void InvalidOption()
        {
            var expected = Acquire(Open());
            var device = SimSpecRuntime.GetInstance();
            Ok(device.CloseSystem());
            SimulationOption[] invalid =
            [
                new() { SignalScale = double.NaN },
                new() { ReadNoise = -1 },
                new() { DriftStep = double.PositiveInfinity },
                new() { HotPixels = 2049 },
                new() { LostFramePercent = -1 },
                new() { BusyPercent = 50, DisconnectPercent = 30, LostFramePercent = 21 },
                new() { BusyPercent = int.MaxValue, DisconnectPercent = int.MaxValue }
            ];

            foreach (var option in invalid)
                Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.ConfigureSimulation(option));
            Assert.Equal(SimSpecErrorCode.ParamsInvalid, device.ConfigurePeaks([new SpectralPeak(500, 100, 0)]));

            Ok(device.OpenSystem());
            Assert.Equal(expected, Acquire(device));
        }

        private static double Noise(double[] counts)
        {
            var steps = counts.Skip(20).Zip(counts.Skip(21), (a, b) => Math.Abs(a - b)).Order().ToArray();
            return steps[steps.Length / 2];
        }
    }
}
