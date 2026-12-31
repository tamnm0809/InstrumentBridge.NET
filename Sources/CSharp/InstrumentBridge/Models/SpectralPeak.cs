using System.Runtime.InteropServices;

namespace InstrumentBridge
{
    [StructLayout(LayoutKind.Sequential)]
    public struct SpectralPeak
    {
        public double CenterWavelengthNm;
        public double Amplitude;
        public double StandardDeviationNm;

        public SpectralPeak(double centerWavelengthNm, double amplitude, double standardDeviationNm)
        {
            CenterWavelengthNm = centerWavelengthNm;
            Amplitude = amplitude;
            StandardDeviationNm = standardDeviationNm;
        }
    }
}
