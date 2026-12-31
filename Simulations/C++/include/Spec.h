#ifndef SIMSPEC_SPEC_H
#define SIMSPEC_SPEC_H

#include "SpectrometerDevice.h"

#include <condition_variable>
#include <memory>

namespace simspec
{
	class Spec
	{
	public:
		Spec(const SIMULATION_OPTION& option, const std::vector<SPECTRAL_PEAK>& peaks);

		int32_t		Open();
		void		Close();
		int32_t		Reconnect();

		int32_t		GetNumOfPixel();
		int32_t		GetPluginCount();

		int32_t		SetIntegrationTime(uint32_t microsec);
		int32_t		SetScanToAverage(uint32_t scanAvg);
		int32_t		SetBoxcarWidth(uint32_t width);
		int32_t		SetElectricDarkCorrection(uint8_t enable);
		int32_t		SetTriggerMode(uint8_t mode);
		int32_t		SetLampEnable(uint8_t enable);
		int32_t		SetPowerEnable(uint8_t enable);
		int32_t		SetResponseTimeout(uint32_t millisec);

		int32_t		GetIntegrationTime();
		int32_t		GetScanToAverage();
		int32_t		GetBoxcarWidth();
		int32_t		GetElectricDarkCorrection();
		int32_t		GetTriggerMode();
		int32_t		GetLampEnable();
		int32_t		GetPowerEnable();
		int32_t		GetResponseTimeout();

		int32_t		SetTemperature(double celsius);
		int32_t		GetTemperature(double* celsius);

		int32_t		SetWavelengthCalibration(const double* coefs, uint32_t length);
		int32_t		GetWavelengthCalibration(double* coefs, uint32_t length);
		int32_t		GetWavelength(double* buffer, uint32_t length);

		int32_t		GetSpectrum(double* buffer, uint32_t length);
		int32_t		CancelSpectrum();
		int32_t		IsSaturated();
		int32_t		FireTrigger();

		int32_t		ReadInformation(uint8_t slot, char* buffer, uint32_t length);
		int32_t		WriteInformation(uint8_t slot, const char* text);
		int32_t		ReadRegister(uint8_t address);
		int32_t		WriteRegister(uint8_t address, uint16_t value);

	private:
		typedef std::vector<uint8_t> Bytes;
		typedef std::array<double, 4> Coefficients;

		int32_t		CheckIdle() const;
		int32_t		Query(const Bytes& command, size_t replyLength, Bytes& reply);
		int32_t		QueryStatus(size_t offset);
		int32_t		Configure(const Bytes& command);
		int32_t		StoreText(uint8_t slot, const char* text);
		int32_t		LoadText(uint8_t slot, std::string& text);
		int32_t		LoadCalibration();
		int32_t		Acquire(std::unique_lock<std::mutex>& lock, double* buffer);
		int32_t		ReadFrame(std::unique_lock<std::mutex>& lock, std::chrono::microseconds integration, Bytes& frame);
		int32_t		WaitFrame(std::unique_lock<std::mutex>& lock, std::chrono::microseconds integration, Bytes& frame);

		std::mutex							m_mutex;
		std::condition_variable				m_wake;
		const SIMULATION_OPTION				m_option;
		const std::vector<SPECTRAL_PEAK>	m_peaks;
		std::unique_ptr<SpectrometerDevice>	m_device;
		std::vector<Bytes>					m_settings;
		Coefficients						m_coefs = {};
		double								m_saturationScale = 1.0;
		double								m_temperature = 0.0;
		bool								m_hasTemperature = false;
		uint32_t							m_reconnectCount = 0;
		uint32_t							m_numOfPixel = 0;
		uint32_t							m_scanAvg = 1;
		uint32_t							m_boxcarWidth = 0;
		uint32_t							m_responseTimeoutMs = 500;
		bool								m_electricDark = false;
		bool								m_isOpen = false;
		bool								m_isAcquiring = false;
		bool								m_isCanceled = false;
		bool								m_isSaturated = false;
	};
}

#endif
