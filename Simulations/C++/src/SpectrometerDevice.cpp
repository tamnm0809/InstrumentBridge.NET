#include "../include/SpectrometerDevice.h"

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <stdexcept>

namespace
{
	const size_t PixelCount = 2048;
	const size_t FirstActivePixel = 20;
	const double WellDepth = 160000.0;
	const uint32_t MinIntegrationUs = 1000;
	const uint32_t MaxIntegrationUs = 65535000;
	const double DegreesPerAdcCount = 0.003906;
	const uint8_t SyncByte = 0x69;
	const uint8_t PacketsPerSpectrum = 9;
	const size_t InformationTextSize = 15;
	const uint8_t SaturationSlot = 17;
	const uint8_t TriggerRegister = 0x2C;
	const uint8_t LampRegister = 0x40;

	const double SaturationCounts = 60000.0;
	const double BiasCounts = 500.0;
	const double BaselineRate = 5.0;
	const double DarkRateAt25C = 0.5;
	const double DarkDoublingC = 7.0;
	const double DriftLimit = 0.02;
	const uint32_t HotPixelMinScale = 100;
	const uint32_t HotPixelMaxScale = 500;

	struct RegisterInfo
	{
		uint8_t address;
		uint16_t defaultValue;
		uint16_t maxValue;
		bool writable;
	};

	const RegisterInfo Registers[] = {
		{ 0x00, 24,     0xFFFF, true  },
		{ 0x04, 0x0100, 0xFFFF, false },
		{ 0x08, 48000,  0xFFFF, true  },
		{ 0x0C, 4800,   0xFFFF, true  },
		{ 0x10, 480,    0xFFFF, true  },
		{ 0x14, 0,      1,      true  },
		{ 0x18, 0,      0xFFFF, true  },
		{ 0x28, 0,      0xFFFF, true  },
		{ 0x2C, 0,      3,      true  },
		{ 0x38, 1,      0xFFFF, true  },
		{ 0x3C, 5,      0xFFFF, true  },
		{ 0x40, 0,      1,      true  },
		{ 0x48, 0,      0x03FF, true  },
		{ 0x50, 0,      0x03FF, true  },
		{ 0x54, 0,      0x03FF, true  },
		{ 0x5C, 0,      0xFFFF, true  },
		{ 0x60, 0,      0xFFFF, true  },
		{ 0x64, 0x5501, 0xFFFF, false },
		{ 0x68, 0x55F0, 0xFFFF, true  },
	};

	std::array<double, 4> FactoryCoefficients()
	{
		const double last = static_cast<double>(PixelCount - 1);
		const double c2 = -2e-5;
		const double c3 = -1e-9;
		const double c1 = (1100.0 - 200.0 - c2 * last * last - c3 * last * last * last) / last;
		return { { 200.0, c1, c2, c3 } };
	}

	double PixelToWavelength(const std::array<double, 4>& c, size_t pixel)
	{
		const double p = static_cast<double>(pixel);
		return c[0] + p * (c[1] + p * (c[2] + p * c[3]));
	}

	size_t CommandLength(simspec::Command command)
	{
		switch (command)
		{
		case simspec::Command::Initialize:
		case simspec::Command::RequestSpectra:
		case simspec::Command::QueryPluginCount:
		case simspec::Command::ReadPcbTemperature:
		case simspec::Command::QueryStatus:
			return 1;
		case simspec::Command::QueryInformation:
		case simspec::Command::ReadRegister:
			return 2;
		case simspec::Command::SetStrobeEnable:
		case simspec::Command::SetShutdownMode:
		case simspec::Command::SetTriggerMode:
			return 3;
		case simspec::Command::WriteRegister:
			return 4;
		case simspec::Command::SetIntegrationTime:
			return 5;
		case simspec::Command::WriteInformation:
			return 2 + InformationTextSize;
		default:
			return 0;
		}
	}

	uint8_t Low(uint32_t value) { return static_cast<uint8_t>(value); }
	uint8_t High(uint32_t value) { return static_cast<uint8_t>(value >> 8); }
}

namespace simspec
{
	std::vector<SPECTRAL_PEAK> SpectrometerDevice::DefaultPeaks()
	{
		return {
			{ 253.65, 1500.0, 1.5 },
			{ 435.83, 2500.0, 1.5 },
			{ 546.07, 4000.0, 1.5 },
			{ 696.54, 1800.0, 1.5 },
			{ 811.53, 3000.0, 1.5 },
			{ 912.30, 1200.0, 1.5 }
		};
	}

	void SpectrometerDevice::ValidateOption(const SIMULATION_OPTION& option)
	{
		for (double value : { option.SignalScale, option.ReadNoise, option.DriftStep })
		{
			if (!std::isfinite(value) || value < 0.0)
				throw std::invalid_argument("Signal scale, read noise and drift must be finite and not negative.");
		}
		if (option.HotPixels < 0 || option.HotPixels > static_cast<int>(PixelCount))
			throw std::invalid_argument("Hot pixel count is out of range.");

		int remaining = 100;
		for (int percent : { option.BusyPercent, option.DisconnectPercent, option.LostFramePercent })
		{
			if (percent < 0 || percent > remaining)
				throw std::invalid_argument("Fault percentages must be 0-100 and add up to at most 100.");
			remaining -= percent;
		}
	}

	SpectrometerDevice::SpectrometerDevice(const SIMULATION_OPTION& option, uint32_t seed, const std::vector<SPECTRAL_PEAK>& peaks)
		: m_option(option),
		  m_noiseEngine(seed),
		  m_faultEngine(~seed),
		  m_signalRate(PixelCount),
		  m_darkScale(PixelCount, 1.0)
	{
		ValidateOption(option);
		ValidatePeaks(peaks);

		const std::array<double, 4> coefficients = FactoryCoefficients();
		for (size_t pixel = FirstActivePixel; pixel < PixelCount; ++pixel)
		{
			const double rate = SumGaussians(BaselineRate, peaks, PixelToWavelength(coefficients, pixel));
			m_signalRate[pixel] = std::max(0.0, rate * m_option.SignalScale);
		}

		for (int i = 0; i < m_option.HotPixels; ++i)
		{
			const size_t pixel = m_noiseEngine() % PixelCount;
			m_darkScale[pixel] = HotPixelMinScale + m_noiseEngine() % (HotPixelMaxScale - HotPixelMinScale);
		}

		for (const RegisterInfo& info : Registers)
			m_registers[info.address] = info.defaultValue;

		char text[32];
		StoreInformation(0, "SIM00001", 8);
		for (uint8_t i = 0; i < 4; ++i)
		{
			const int length = std::snprintf(text, sizeof(text), "%.8e", coefficients[i]);
			StoreInformation(static_cast<uint8_t>(1 + i), text, length);
		}
		StoreInformation(5, "0", 1);
		StoreInformation(6, "1", 1);
		for (uint8_t slot = 7; slot <= 13; ++slot)
			StoreInformation(slot, "0", 1);
		StoreInformation(14, "7", 1);
	}

	Status SpectrometerDevice::Write(Endpoint endpoint, const uint8_t* data, size_t length)
	{
		std::lock_guard<std::mutex> lock(m_mutex);
		if (m_disconnected)
			return Status::Disconnected;
		if (endpoint != Endpoint::CommandOut || length == 0)
			return Status::InvalidRequest;

		const Command command = static_cast<Command>(data[0]);
		const size_t expected = CommandLength(command);
		if (expected == 0)
			return Status::Unsupported;
		if (length != expected)
			return Status::InvalidRequest;
		if (m_acquiring && command != Command::QueryStatus)
			return Status::Busy;

		switch (command)
		{
		case Command::Initialize:
			Initialize();
			break;
		case Command::SetIntegrationTime:
		{
			uint32_t microseconds;
			std::memcpy(&microseconds, data + 1, sizeof(microseconds));
			SetIntegrationTime(microseconds);
			break;
		}
		case Command::SetStrobeEnable:
			WriteRegister(LampRegister, static_cast<uint16_t>(data[1] | data[2] << 8));
			break;
		case Command::SetShutdownMode:
			m_poweredUp = data[1] != 0 || data[2] != 0;
			break;
		case Command::QueryInformation:
			if (data[1] >= m_information.size())
				return Status::InvalidParameter;
			m_commandReply = InformationReply(data[1]);
			break;
		case Command::WriteInformation:
			if (data[1] >= m_information.size())
				return Status::InvalidParameter;
			if (data[1] != SaturationSlot)
			{
				const char* text = reinterpret_cast<const char*>(data + 2);
				StoreInformation(data[1], text, strnlen(text, InformationTextSize));
			}
			break;
		case Command::RequestSpectra:
			return RequestSpectra();
		case Command::SetTriggerMode:
			WriteRegister(TriggerRegister, static_cast<uint16_t>(data[1] | data[2] << 8));
			break;
		case Command::QueryPluginCount:
			m_commandReply = { 0 };
			break;
		case Command::WriteRegister:
			WriteRegister(data[1], static_cast<uint16_t>(data[2] | data[3] << 8));
			break;
		case Command::ReadRegister:
		{
			const auto found = m_registers.find(data[1]);
			const uint16_t value = found == m_registers.end() ? 0 : found->second;
			m_commandReply = { data[1], Low(value), High(value) };
			break;
		}
		case Command::ReadPcbTemperature:
		{
			const int adc = static_cast<int>(std::lround(m_temperatureC / DegreesPerAdcCount));
			m_commandReply = { 0x08, Low(adc), High(adc) };
			break;
		}
		case Command::QueryStatus:
			m_commandReply = StatusReply();
			break;
		}
		return Status::Ok;
	}

	Status SpectrometerDevice::Read(Endpoint endpoint, uint8_t* buffer, size_t capacity, size_t& length)
	{
		std::lock_guard<std::mutex> lock(m_mutex);
		length = 0;
		if (m_disconnected)
			return Status::Disconnected;
		if (endpoint != Endpoint::CommandIn && endpoint != Endpoint::SpectraIn)
			return Status::InvalidRequest;

		if (endpoint == Endpoint::SpectraIn && FrameReady())
		{
			m_spectraReply = GenerateFrame();
			m_acquiring = false;
		}

		Bytes& pending = endpoint == Endpoint::CommandIn ? m_commandReply : m_spectraReply;
		if (pending.empty())
			return Status::NoData;
		length = std::min(capacity, pending.size());
		std::copy_n(pending.begin(), length, buffer);
		pending.erase(pending.begin(), pending.begin() + length);
		return Status::Ok;
	}

	Status SpectrometerDevice::AbortPipe(Endpoint endpoint)
	{
		std::lock_guard<std::mutex> lock(m_mutex);
		if (m_disconnected)
			return Status::Disconnected;
		if (endpoint == Endpoint::CommandIn)
		{
			m_commandReply.clear();
		}
		else if (endpoint == Endpoint::SpectraIn)
		{
			m_spectraReply.clear();
			m_acquiring = false;
			m_waitingForTrigger = false;
		}
		return Status::Ok;
	}

	Status SpectrometerDevice::SetTemperature(double celsius)
	{
		std::lock_guard<std::mutex> lock(m_mutex);
		if (!(celsius >= -30.0 && celsius <= 70.0))
		{
			return Status::InvalidParameter;
		}
		m_temperatureC = celsius;
		return Status::Ok;
	}

	Status SpectrometerDevice::FireTrigger()
	{
		std::lock_guard<std::mutex> lock(m_mutex);
		if (m_disconnected)
			return Status::Disconnected;
		if (m_waitingForTrigger)
		{
			m_waitingForTrigger = false;
			m_frameReadyAt = std::chrono::steady_clock::now() + std::chrono::microseconds(m_integrationTimeUs);
		}
		return Status::Ok;
	}

	void SpectrometerDevice::Initialize()
	{
		m_registers[TriggerRegister] = 0;
		m_initialized = true;
	}

	void SpectrometerDevice::SetIntegrationTime(uint32_t microseconds)
	{
		if (microseconds < MinIntegrationUs || microseconds > MaxIntegrationUs)
			return;
		m_integrationTimeUs = microseconds - microseconds % (microseconds < 655000 ? 10 : 1000);
	}

	void SpectrometerDevice::WriteRegister(uint8_t address, uint16_t value)
	{
		for (const RegisterInfo& info : Registers)
		{
			if (info.address == address && info.writable && value <= info.maxValue)
				m_registers[address] = value;
		}
	}

	Status SpectrometerDevice::RequestSpectra()
	{
		if (!m_spectraReply.empty())
			return Status::Busy;
		if (!m_initialized)
			Initialize();

		int roll = static_cast<int>(m_faultEngine() % 100);
		if (roll < m_option.BusyPercent)
			return Status::Busy;
		roll -= m_option.BusyPercent;
		if (roll < m_option.DisconnectPercent)
		{
			m_disconnected = true;
			return Status::Disconnected;
		}
		roll -= m_option.DisconnectPercent;
		m_frameLost = roll < m_option.LostFramePercent || !m_poweredUp;

		m_acquiring = true;
		m_waitingForTrigger = m_registers[TriggerRegister] != 0;
		m_frameReadyAt = std::chrono::steady_clock::now() + std::chrono::microseconds(m_integrationTimeUs);
		return Status::Ok;
	}

	SpectrometerDevice::Bytes SpectrometerDevice::InformationReply(uint8_t slot) const
	{
		Bytes reply(2 + InformationTextSize, 0xFF);
		reply[0] = static_cast<uint8_t>(Command::QueryInformation);
		reply[1] = slot;
		if (slot == SaturationSlot)
		{
			const uint32_t level = static_cast<uint32_t>(SaturationCounts);
			reply[6] = Low(level);
			reply[7] = High(level);
			return reply;
		}

		const Bytes& text = m_information[slot];
		std::copy(text.begin(), text.end(), reply.begin() + 2);
		if (text.size() < InformationTextSize)
			reply[2 + text.size()] = 0;
		return reply;
	}

	SpectrometerDevice::Bytes SpectrometerDevice::StatusReply() const
	{
		Bytes reply(16);
		reply[0] = Low(PixelCount);
		reply[1] = High(PixelCount);
		std::memcpy(&reply[2], &m_integrationTimeUs, sizeof(m_integrationTimeUs));
		reply[6] = Low(m_registers.at(LampRegister));
		reply[7] = Low(m_registers.at(TriggerRegister));
		reply[8] = m_acquiring ? 1 : 0;
		reply[9] = PacketsPerSpectrum;
		reply[10] = m_poweredUp ? 1 : 0;
		reply[11] = FrameReady() || !m_spectraReply.empty() ? PacketsPerSpectrum : 0;
		reply[14] = 0x80;
		return reply;
	}

	void SpectrometerDevice::StoreInformation(uint8_t slot, const char* text, size_t length)
	{
		m_information[slot].assign(text, text + std::min(length, InformationTextSize));
	}

	bool SpectrometerDevice::FrameReady() const
	{
		return m_acquiring && !m_frameLost && !m_waitingForTrigger && std::chrono::steady_clock::now() >= m_frameReadyAt;
	}

	SpectrometerDevice::Bytes SpectrometerDevice::GenerateFrame()
	{
		const double milliseconds = m_integrationTimeUs / 1000.0;
		const double darkRate = DarkRateAt25C * std::pow(2.0, (m_temperatureC - 25.0) / DarkDoublingC);
		const double countsPerElectron = SaturationCounts / WellDepth;
		const bool lampOn = m_registers[LampRegister] != 0;
		std::normal_distribution<double> normal(0.0, 1.0);

		m_drift = std::min(1.0 + DriftLimit, std::max(1.0 - DriftLimit, m_drift + m_option.DriftStep * normal(m_noiseEngine)));

		Bytes frame;
		frame.reserve(PixelCount * 2 + 1);
		for (size_t pixel = 0; pixel < PixelCount; ++pixel)
		{
			const double signal = lampOn ? m_signalRate[pixel] * m_drift : 0.0;
			const double mean = (signal + darkRate * m_darkScale[pixel]) * milliseconds;
			std::poisson_distribution<int> shot(std::min(mean, 1e9));
			const double counts = BiasCounts + countsPerElectron * shot(m_noiseEngine) + m_option.ReadNoise * normal(m_noiseEngine);
			const uint32_t value =
				static_cast<uint32_t>(std::min(SaturationCounts, std::max(0.0, std::round(counts))));
			frame.push_back(Low(value));
			frame.push_back(High(value));
		}
		frame.push_back(SyncByte);
		return frame;
	}
}
