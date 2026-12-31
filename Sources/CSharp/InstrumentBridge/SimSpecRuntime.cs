using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

namespace InstrumentBridge
{
    public class SimSpecRuntime : IDisposable
    {
        #region Define DECL
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr SimSpec_GetInstance();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetLastError();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetAPIVersion([Out] byte[] buffer, uint bufferSize);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_OpenSystem();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_CloseSystem();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_Reconnect();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_ConfigureSimulation([In] SimulationOption option);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_ConfigurePeaks([In] SpectralPeak[]? peaks, uint count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetSerialNumber([Out] byte[] buffer, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetNumOfPixel();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetMaxIntensity();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetPluginCount();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetIntegrationTime(uint microsec);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetScanToAverage(uint scanAvg);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetBoxcarWidth(uint width);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetElectricDarkCorrection(byte enable);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetTriggerMode(TriggerMode mode);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetLampEnable(byte enable);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetPowerEnable(byte enable);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetResponseTimeout(uint millisec);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetIntegrationTime();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetScanToAverage();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetBoxcarWidth();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetElectricDarkCorrection();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetTriggerMode();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetLampEnable();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetPowerEnable();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetResponseTimeout();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetTemperature(double celsius);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetTemperature(out double celsius);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_SetWavelengthCalibration([In] double[] coefs, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetWavelengthCalibration([Out] double[] coefs, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetWavelength([Out] double[] buffer, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_GetSpectrum([Out] double[] buffer, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_CancelSpectrum();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_IsSaturated();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_FireTrigger();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_ReadInformation(byte slot, [Out] byte[] buffer, uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_WriteInformation(byte slot, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_ReadRegister(byte address);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int SimSpec_WriteRegister(byte address, ushort value);
        #endregion

        private static readonly object _instanceLock = new object();
        private static SimSpecRuntime? _instance;

        private readonly IntPtr _module;
        private readonly ConcurrentDictionary<Type, Delegate> _functions = new ConcurrentDictionary<Type, Delegate>();

        public static SimSpecRuntime GetInstance()
        {
            lock (_instanceLock)
            {
                if (_instance == null)
                    _instance = new SimSpecRuntime();

                return _instance;
            }
        }

        public static void Shutdown()
        {
            lock (_instanceLock)
            {
                if (_instance != null)
                    _instance.Dispose();
            }
        }

        private SimSpecRuntime()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "SimSpec.dll");
            _module = NativeLibrary.Load(path);

            SimSpec_GetInstance? getInstance = GetFunction<SimSpec_GetInstance>();
            if (getInstance == null || getInstance() == IntPtr.Zero)
            {
                NativeLibrary.Free(_module);
                throw new InvalidOperationException("Failed to init SimSpec.dll");
            }
        }

        public void Dispose()
        {
            CloseSystem();
        }

        private T? GetFunction<T>() where T : Delegate
        {
            if (_functions.TryGetValue(typeof(T), out Delegate? cached))
                return (T)cached;

            if (!NativeLibrary.TryGetExport(_module, typeof(T).Name, out IntPtr pFunc))
                return null;

            T func = Marshal.GetDelegateForFunctionPointer<T>(pFunc);
            _functions[typeof(T)] = func;
            return func;
        }

        #region System
        public SimSpecErrorCode GetAPIVersion(out string version)
        {
            version = "";
            SimSpec_GetAPIVersion? func = GetFunction<SimSpec_GetAPIVersion>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            byte[] buffer = new byte[64];
            int rs = func(buffer, (uint)buffer.Length);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            version = Encoding.ASCII.GetString(buffer, 0, rs);
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetLastError()
        {
            SimSpec_GetLastError? func = GetFunction<SimSpec_GetLastError>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode OpenSystem()
        {
            SimSpec_OpenSystem? func = GetFunction<SimSpec_OpenSystem>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode CloseSystem()
        {
            SimSpec_CloseSystem? func = GetFunction<SimSpec_CloseSystem>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode Reconnect()
        {
            SimSpec_Reconnect? func = GetFunction<SimSpec_Reconnect>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode ConfigureSimulation(SimulationOption option)
        {
            SimSpec_ConfigureSimulation? func = GetFunction<SimSpec_ConfigureSimulation>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(option);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode ConfigurePeaks(SpectralPeak[]? peaks)
        {
            SimSpec_ConfigurePeaks? func = GetFunction<SimSpec_ConfigurePeaks>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            uint count = peaks == null ? 0 : (uint)peaks.Length;
            int rs = func(peaks, count);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }
        #endregion

        #region Spectrometer
        public SimSpecErrorCode GetSerialNumber(out string serialNumber)
        {
            serialNumber = "";
            SimSpec_GetSerialNumber? func = GetFunction<SimSpec_GetSerialNumber>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            byte[] buffer = new byte[16];
            int rs = func(buffer, (uint)buffer.Length);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            serialNumber = Encoding.ASCII.GetString(buffer, 0, rs);
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetNumOfPixel(out uint numOfPixel)
        {
            numOfPixel = 0;
            SimSpec_GetNumOfPixel? func = GetFunction<SimSpec_GetNumOfPixel>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            numOfPixel = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetMaxIntensity(out uint maxIntensity)
        {
            maxIntensity = 0;
            SimSpec_GetMaxIntensity? func = GetFunction<SimSpec_GetMaxIntensity>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            maxIntensity = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetPluginCount(out uint count)
        {
            count = 0;
            SimSpec_GetPluginCount? func = GetFunction<SimSpec_GetPluginCount>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            count = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetIntegrationTime(uint microsec)
        {
            SimSpec_SetIntegrationTime? func = GetFunction<SimSpec_SetIntegrationTime>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(microsec);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetScanToAverage(uint scanAvg)
        {
            SimSpec_SetScanToAverage? func = GetFunction<SimSpec_SetScanToAverage>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(scanAvg);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetBoxcarWidth(uint width)
        {
            SimSpec_SetBoxcarWidth? func = GetFunction<SimSpec_SetBoxcarWidth>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(width);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetElectricDarkCorrection(bool enable)
        {
            SimSpec_SetElectricDarkCorrection? func = GetFunction<SimSpec_SetElectricDarkCorrection>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func((byte)(enable ? 1 : 0));
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetTriggerMode(TriggerMode mode)
        {
            SimSpec_SetTriggerMode? func = GetFunction<SimSpec_SetTriggerMode>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(mode);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetLampEnable(bool enable)
        {
            SimSpec_SetLampEnable? func = GetFunction<SimSpec_SetLampEnable>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func((byte)(enable ? 1 : 0));
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetPowerEnable(bool enable)
        {
            SimSpec_SetPowerEnable? func = GetFunction<SimSpec_SetPowerEnable>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func((byte)(enable ? 1 : 0));
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetResponseTimeout(uint millisec)
        {
            SimSpec_SetResponseTimeout? func = GetFunction<SimSpec_SetResponseTimeout>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(millisec);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetIntegrationTime(out uint microsec)
        {
            microsec = 0;
            SimSpec_GetIntegrationTime? func = GetFunction<SimSpec_GetIntegrationTime>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            microsec = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetScanToAverage(out uint scanAvg)
        {
            scanAvg = 0;
            SimSpec_GetScanToAverage? func = GetFunction<SimSpec_GetScanToAverage>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            scanAvg = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetBoxcarWidth(out uint width)
        {
            width = 0;
            SimSpec_GetBoxcarWidth? func = GetFunction<SimSpec_GetBoxcarWidth>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            width = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetElectricDarkCorrection(out bool enable)
        {
            enable = false;
            SimSpec_GetElectricDarkCorrection? func = GetFunction<SimSpec_GetElectricDarkCorrection>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            enable = rs != 0;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetTriggerMode(out TriggerMode mode)
        {
            mode = TriggerMode.Normal;
            SimSpec_GetTriggerMode? func = GetFunction<SimSpec_GetTriggerMode>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            mode = (TriggerMode)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetLampEnable(out bool enable)
        {
            enable = false;
            SimSpec_GetLampEnable? func = GetFunction<SimSpec_GetLampEnable>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            enable = rs != 0;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetPowerEnable(out bool enable)
        {
            enable = false;
            SimSpec_GetPowerEnable? func = GetFunction<SimSpec_GetPowerEnable>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            enable = rs != 0;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetResponseTimeout(out uint millisec)
        {
            millisec = 0;
            SimSpec_GetResponseTimeout? func = GetFunction<SimSpec_GetResponseTimeout>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            millisec = (uint)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetTemperature(double celsius)
        {
            SimSpec_SetTemperature? func = GetFunction<SimSpec_SetTemperature>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(celsius);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetTemperature(out double celsius)
        {
            celsius = 0;
            SimSpec_GetTemperature? func = GetFunction<SimSpec_GetTemperature>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(out celsius);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode SetWavelengthCalibration(double[] coefs)
        {
            SimSpec_SetWavelengthCalibration? func = GetFunction<SimSpec_SetWavelengthCalibration>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(coefs, (uint)coefs.Length);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetWavelengthCalibration(out double[] coefs)
        {
            coefs = new double[4];
            SimSpec_GetWavelengthCalibration? func = GetFunction<SimSpec_GetWavelengthCalibration>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(coefs, (uint)coefs.Length);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetWavelength(out double[] wavelength)
        {
            wavelength = Array.Empty<double>();
            SimSpec_GetWavelength? func = GetFunction<SimSpec_GetWavelength>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            SimSpecErrorCode code = GetNumOfPixel(out uint numOfPixel);
            if (code != SimSpecErrorCode.Success)
                return code;

            double[] buffer = new double[numOfPixel];
            int rs = func(buffer, numOfPixel);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            wavelength = buffer;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode GetSpectrum(out double[] spectrum)
        {
            spectrum = Array.Empty<double>();
            SimSpec_GetSpectrum? func = GetFunction<SimSpec_GetSpectrum>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            SimSpecErrorCode code = GetNumOfPixel(out uint numOfPixel);
            if (code != SimSpecErrorCode.Success)
                return code;

            double[] buffer = new double[numOfPixel];
            int rs = func(buffer, numOfPixel);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            spectrum = buffer;
            return SimSpecErrorCode.Success;
        }

        public async Task<(SimSpecErrorCode Code, double[] Spectrum)> GetSpectrumAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return (SimSpecErrorCode.SpectrometerCanceled, Array.Empty<double>());

            Task<(SimSpecErrorCode, double[])> acquisition = Task.Run(() =>
            {
                SimSpecErrorCode code = GetSpectrum(out double[] spectrum);
                return (code, spectrum);
            });

            while (!acquisition.IsCompleted)
            {
                if (cancellationToken.IsCancellationRequested)
                    CancelSpectrum();

                await Task.WhenAny(acquisition, Task.Delay(10)).ConfigureAwait(false);
            }
            return await acquisition.ConfigureAwait(false);
        }

        public SimSpecErrorCode CancelSpectrum()
        {
            SimSpec_CancelSpectrum? func = GetFunction<SimSpec_CancelSpectrum>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode IsSaturated(out bool saturated)
        {
            saturated = false;
            SimSpec_IsSaturated? func = GetFunction<SimSpec_IsSaturated>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            saturated = rs != 0;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode FireTrigger()
        {
            SimSpec_FireTrigger? func = GetFunction<SimSpec_FireTrigger>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func();
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode ReadInformation(byte slot, out string text)
        {
            text = "";
            SimSpec_ReadInformation? func = GetFunction<SimSpec_ReadInformation>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            byte[] buffer = new byte[16];
            int rs = func(slot, buffer, (uint)buffer.Length);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            text = Encoding.ASCII.GetString(buffer, 0, rs);
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode WriteInformation(byte slot, string text)
        {
            SimSpec_WriteInformation? func = GetFunction<SimSpec_WriteInformation>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(slot, text);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode ReadRegister(byte address, out ushort value)
        {
            value = 0;
            SimSpec_ReadRegister? func = GetFunction<SimSpec_ReadRegister>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(address);
            if (rs < 0)
                return (SimSpecErrorCode)rs;

            value = (ushort)rs;
            return SimSpecErrorCode.Success;
        }

        public SimSpecErrorCode WriteRegister(byte address, ushort value)
        {
            SimSpec_WriteRegister? func = GetFunction<SimSpec_WriteRegister>();
            if (func == null)
                return SimSpecErrorCode.FeatureNotSupported;

            int rs = func(address, value);
            return rs < 0 ? (SimSpecErrorCode)rs : SimSpecErrorCode.Success;
        }
        #endregion
    }
}
