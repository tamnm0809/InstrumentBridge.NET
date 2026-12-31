#ifndef SIMSPEC_SPECTROMETER_DEVICE_H
#define SIMSPEC_SPECTROMETER_DEVICE_H

#include "SpectrometerSimulation.h"

#include <array>
#include <chrono>
#include <cstddef>
#include <stdint.h>
#include <map>
#include <mutex>
#include <random>
#include <vector>

namespace simspec
{
	enum class Status : int32_t
	{
		Ok = 0,
		Busy = 1,
		InvalidParameter = 2,
		InvalidRequest = 3,
		Unsupported = 4,
		Disconnected = 5,
		NoData = 6
	};

	enum class Command : uint8_t
	{
		Initialize = 0x01,
		SetIntegrationTime = 0x02,
		SetStrobeEnable = 0x03,
		SetShutdownMode = 0x04,
		QueryInformation = 0x05,
		WriteInformation = 0x06,
		RequestSpectra = 0x09,
		SetTriggerMode = 0x0A,
		QueryPluginCount = 0x0B,
		WriteRegister = 0x6A,
		ReadRegister = 0x6B,
		ReadPcbTemperature = 0x6C,
		QueryStatus = 0xFE
	};

	enum class Endpoint : uint8_t
	{
		CommandOut = 0x01,
		CommandIn = 0x81,
		SpectraIn = 0x82
	};

	class SpectrometerDevice
	{
	public:
		SpectrometerDevice(const SIMULATION_OPTION& option, uint32_t seed, const std::vector<SPECTRAL_PEAK>& peaks);
		static void ValidateOption(const SIMULATION_OPTION& option);

		static std::vector<SPECTRAL_PEAK> DefaultPeaks();

		Status Write(Endpoint endpoint, const uint8_t* data, size_t length);
		Status Read(Endpoint endpoint, uint8_t* buffer, size_t capacity, size_t& length);
		Status AbortPipe(Endpoint endpoint);

		Status SetTemperature(double celsius);
		Status FireTrigger();

	private:
		typedef std::vector<uint8_t> Bytes;

		void Initialize();
		void SetIntegrationTime(uint32_t microseconds);
		void WriteRegister(uint8_t address, uint16_t value);
		Status RequestSpectra();
		Bytes InformationReply(uint8_t slot) const;
		Bytes StatusReply() const;
		void StoreInformation(uint8_t slot, const char* text, size_t length);
		bool FrameReady() const;
		Bytes GenerateFrame();

		std::mutex m_mutex;
		SIMULATION_OPTION m_option;
		std::mt19937 m_noiseEngine;
		std::mt19937 m_faultEngine;
		std::vector<double> m_signalRate;
		std::vector<double> m_darkScale;
		std::array<Bytes, 20> m_information;
		std::map<uint8_t, uint16_t> m_registers;
		Bytes m_commandReply;
		Bytes m_spectraReply;
		std::chrono::steady_clock::time_point m_frameReadyAt;
		uint32_t m_integrationTimeUs = 10000;
		double m_temperatureC = 25.0;
		double m_drift = 1.0;
		bool m_initialized = false;
		bool m_poweredUp = true;
		bool m_acquiring = false;
		bool m_waitingForTrigger = false;
		bool m_frameLost = false;
		bool m_disconnected = false;
	};
}

#endif
