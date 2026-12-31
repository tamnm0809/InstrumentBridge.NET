#include "../include/SpectrometerSimulation.h"

#include <algorithm>
#include <cmath>
#include <cstddef>
#include <stdexcept>

namespace
{
	void ValidateConfig(const simspec::SpectrometerConfig& config)
	{
		if (!std::isfinite(config.startWavelengthNm) ||
			!std::isfinite(config.endWavelengthNm) ||
			!std::isfinite(config.wavelengthStepNm) ||
			!std::isfinite(config.baselineIntensity) ||
			!std::isfinite(config.noiseStandardDeviation))
		{
			throw std::invalid_argument("Spectrometer configuration values must be finite.");
		}

		if (config.startWavelengthNm <= 0.0 ||
			config.endWavelengthNm <= config.startWavelengthNm ||
			config.wavelengthStepNm <= 0.0 ||
			config.baselineIntensity < 0.0 ||
			config.noiseStandardDeviation < 0.0)
		{
			throw std::invalid_argument("Spectrometer range, step, baseline, or noise is invalid.");
		}

		simspec::ValidatePeaks(config.peaks);

		const long double intervals =
			(static_cast<long double>(config.endWavelengthNm) - config.startWavelengthNm) /
			config.wavelengthStepNm;
		if (!std::isfinite(intervals))
			throw std::length_error("Spectrometer wavelength range is too large.");

		const long double intervalCount = std::floor(intervals + 1e-12L);
		const size_t maxPointCount = std::vector<simspec::SpectrumPoint>().max_size();
		if (intervalCount < 0.0L ||
			intervalCount >= static_cast<long double>(maxPointCount))
		{
			throw std::length_error("Spectrometer wavelength range contains too many samples.");
		}
	}
}

namespace simspec
{
	void ValidatePeaks(const std::vector<SPECTRAL_PEAK>& peaks)
	{
		for (std::vector<SPECTRAL_PEAK>::const_iterator peak = peaks.begin();
			 peak != peaks.end();
			 ++peak)
		{
			if (!std::isfinite(peak->CenterWavelengthNm) ||
				!std::isfinite(peak->Amplitude) ||
				!std::isfinite(peak->StandardDeviationNm) ||
				peak->CenterWavelengthNm <= 0.0 ||
				peak->StandardDeviationNm <= 0.0)
			{
				throw std::invalid_argument("Spectral peaks must have finite values and positive wavelength and width.");
			}
		}
	}

	double SumGaussians(double baseline, const std::vector<SPECTRAL_PEAK>& peaks, double wavelengthNm)
	{
		double intensity = baseline;
		for (std::vector<SPECTRAL_PEAK>::const_iterator peak = peaks.begin();
			 peak != peaks.end();
			 ++peak)
		{
			const double normalizedDistance =
				(wavelengthNm - peak->CenterWavelengthNm) / peak->StandardDeviationNm;
			intensity += peak->Amplitude *
				std::exp(-0.5 * normalizedDistance * normalizedDistance);
		}
		return intensity;
	}

	SpectrometerConfig::SpectrometerConfig()
		: startWavelengthNm(380.0),
		  endWavelengthNm(780.0),
		  wavelengthStepNm(1.0),
		  baselineIntensity(10.0),
		  noiseStandardDeviation(0.5),
		  randomSeed(1),
		  peaks()
	{
		peaks.push_back(SPECTRAL_PEAK{ 450.0, 80.0, 18.0 });
		peaks.push_back(SPECTRAL_PEAK{ 535.0, 120.0, 30.0 });
		peaks.push_back(SPECTRAL_PEAK{ 635.0, 65.0, 16.0 });
	}

	SpectrometerSimulation::SpectrometerSimulation(const SpectrometerConfig& config)
		: m_config(config),
		  m_randomEngine(config.randomSeed)
	{
		ValidateConfig(m_config);
	}

	std::vector<SpectrumPoint> SpectrometerSimulation::GenerateSpectrum()
	{
		const long double intervals =
			(static_cast<long double>(m_config.endWavelengthNm) - m_config.startWavelengthNm) /
			m_config.wavelengthStepNm;
		const size_t pointCount =
			static_cast<size_t>(std::floor(intervals + 1e-12L)) + 1;

		std::vector<SpectrumPoint> spectrum;
		spectrum.reserve(pointCount);

		std::normal_distribution<double> standardNoise(0.0, 1.0);
		for (size_t index = 0; index < pointCount; ++index)
		{
			const double wavelengthNm =
				m_config.startWavelengthNm + static_cast<double>(index) * m_config.wavelengthStepNm;
			double intensity = SumGaussians(m_config.baselineIntensity, m_config.peaks, wavelengthNm);

			if (m_config.noiseStandardDeviation > 0.0)
				intensity += m_config.noiseStandardDeviation * standardNoise(m_randomEngine);

			if (!std::isfinite(intensity))
				throw std::overflow_error("Generated spectrum intensity is not finite.");

			SpectrumPoint point = { wavelengthNm, (std::max)(0.0, intensity) };
			spectrum.push_back(point);
		}

		return spectrum;
	}
}
