using System.Runtime.InteropServices;

namespace InstrumentBridge
{
    [StructLayout(LayoutKind.Sequential)]
    public class SimulationOption
    {
        private ushort _length = (ushort)Marshal.SizeOf<SimulationOption>();
        private uint _seed = 1;
        private double _signalScale = 1;
        private double _readNoise = 5;
        private double _driftStep;
        private int _hotPixels;
        private int _busyPercent;
        private int _disconnectPercent;
        private int _lostFramePercent;

        public uint Seed
        {
            get => _seed;
            set => _seed = value;
        }

        public double SignalScale
        {
            get => _signalScale;
            set => _signalScale = value;
        }

        public double ReadNoise
        {
            get => _readNoise;
            set => _readNoise = value;
        }

        public double DriftStep
        {
            get => _driftStep;
            set => _driftStep = value;
        }

        public int HotPixels
        {
            get => _hotPixels;
            set => _hotPixels = value;
        }

        public int BusyPercent
        {
            get => _busyPercent;
            set => _busyPercent = value;
        }

        public int DisconnectPercent
        {
            get => _disconnectPercent;
            set => _disconnectPercent = value;
        }

        public int LostFramePercent
        {
            get => _lostFramePercent;
            set => _lostFramePercent = value;
        }

        public static SimulationOption Clean => new SimulationOption();

        public static SimulationOption LowLight => new SimulationOption
        {
            SignalScale = 0.01, 
            ReadNoise = 50, 
            DriftStep = 0.0005, 
            HotPixels = 8
        };

        public static SimulationOption Saturated => new SimulationOption
        {
            SignalScale = 50, 
            ReadNoise = 50, 
            DriftStep = 0.0005, 
            HotPixels = 8
        };

        public static SimulationOption Flaky => new SimulationOption
        {
            ReadNoise = 50, 
            DriftStep = 0.0005, 
            HotPixels = 8,
            BusyPercent = 10, 
            DisconnectPercent = 5, 
            LostFramePercent = 10
        };
    }
}
