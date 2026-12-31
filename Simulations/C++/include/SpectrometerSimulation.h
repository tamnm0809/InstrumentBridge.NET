#ifndef SIMSPEC_SPECTROMETER_SIMULATION_H
#define SIMSPEC_SPECTROMETER_SIMULATION_H

#include "Typedef.h"

#include <random>
#include <vector>

namespace simspec
{
	struct SpectrumPoint
	{
		double wavelengthNm;
		double intensity;
	};

	void ValidatePeaks(const std::vector<SPECTRAL_PEAK>& peaks);
	double SumGaussians(double baseline, const std::vector<SPECTRAL_PEAK>& peaks, double wavelengthNm);

	struct SpectrometerConfig
	{
		SpectrometerConfig();

		double startWavelengthNm;
		double endWavelengthNm;
		double wavelengthStepNm;
		double baselineIntensity;
		double noiseStandardDeviation;
		unsigned int randomSeed;
		std::vector<SPECTRAL_PEAK> peaks;
	};

	class SpectrometerSimulation
	{
	public:
		explicit SpectrometerSimulation(const SpectrometerConfig& config);

		std::vector<SpectrumPoint> GenerateSpectrum();

	private:
		SpectrometerConfig m_config;
		std::mt19937 m_randomEngine;
	};
}

#endif
