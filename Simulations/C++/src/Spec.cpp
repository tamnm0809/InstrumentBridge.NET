#include "../include/Spec.h"

#include <algorithm>
#include <climits>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <exception>
#include <string>

using namespace simspec;

namespace
{
	const size_t	InformationTextSize = 15;
	const uint8_t	InformationSlots = 20;
	const uint8_t	SaturationSlot = 17;
	const uint32_t	OpticalBlackPixels = 18;
	const uint32_t	FirstActivePixel = 20;
	const uint8_t	SyncByte = 0x69;
	const uint8_t	TemperatureOk = 0x08;
	const double	DegreesPerAdcCount = 0.003906;
	const double	MaxIntensity = 65535.0;

	int32_t ToErrorCode(Status status)
	{
		switch (status)
		{
		case Status::Ok:				return SIMSPEC_SUCCESS;
		case Status::Busy:				return SIMSPEC_ERROR_SPECTROMETER_BUSY;
		case Status::InvalidParameter:	return SIMSPEC_ERROR_PARAMS_INVALID;
		case Status::Unsupported:		return SIMSPEC_ERROR_FEATURE_NOT_SUPPORTED;
		case Status::Disconnected:		return SIMSPEC_ERROR_IO_CONNECTION_FAILED;
		case Status::NoData:			return SIMSPEC_ERROR_IO_INVALID_RESPONSE;
		default:						return SIMSPEC_ERROR_IO_TRANSFERED_FAILED;
		}
	}

	uint8_t Code(Command command)
	{
		return static_cast<uint8_t>(command);
	}

	uint16_t ToUInt16(const uint8_t* data)
	{
		return static_cast<uint16_t>(data[0] | data[1] << 8);
	}

	double ToWavelength(const std::array<double, 4>& c, uint32_t pixel)
	{
		return c[0] + pixel * (c[1] + pixel * (c[2] + pixel * c[3]));
	}

	std::vector<double> Smooth(const std::vector<double>& counts, uint32_t width)
	{
		std::vector<double> smoothed(counts);
		const uint32_t last = static_cast<uint32_t>(counts.size()) - 1;
		for (uint32_t i = FirstActivePixel; i <= last; i++)
		{
			uint32_t from = FirstActivePixel;
			if (i > FirstActivePixel + width)
				from = i - width;

			uint32_t to = i + width;
			if (to > last)
				to = last;

			double sum = 0.0;
			for (uint32_t j = from; j <= to; j++)
				sum += counts[j];
			smoothed[i] = sum / (to - from + 1);
		}
		return smoothed;
	}
}

Spec::Spec(const SIMULATION_OPTION& option, const std::vector<SPECTRAL_PEAK>& peaks)
	: m_option(option)
	, m_peaks(peaks)
	, m_device(new SpectrometerDevice(option, option.Seed, peaks))
{
}

int32_t Spec::Open()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	const uint8_t initialize = Code(Command::Initialize);
	int32_t retval = ToErrorCode(m_device->Write(Endpoint::CommandOut, &initialize, 1));
	if (retval < 0)
		return retval;

	Bytes reply;
	retval = Query({ Code(Command::QueryStatus) }, 16, reply);
	if (retval < 0)
		return retval;
	m_numOfPixel = ToUInt16(&reply[0]);

	retval = Query({ Code(Command::QueryInformation), SaturationSlot }, 2 + InformationTextSize, reply);
	if (retval < 0)
		return retval;
	const uint16_t level = ToUInt16(&reply[6]);
	m_saturationScale = level == 0 ? 1.0 : MaxIntensity / level;

	retval = LoadCalibration();
	if (retval < 0)
		return retval;

	m_isOpen = true;
	return SIMSPEC_SUCCESS;
}

void Spec::Close()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	m_isOpen = false;
	m_wake.notify_all();
}

int32_t Spec::Reconnect()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	int32_t retval = CheckIdle();
	if (retval < 0)
		return retval;

	m_reconnectCount++;
	std::unique_ptr<SpectrometerDevice> device(
		new SpectrometerDevice(m_option, m_option.Seed + m_reconnectCount, m_peaks));

	const uint8_t initialize = Code(Command::Initialize);
	retval = ToErrorCode(device->Write(Endpoint::CommandOut, &initialize, 1));
	if (retval < 0)
		return retval;

	for (size_t i = 0; i < m_settings.size(); i++)
	{
		retval = ToErrorCode(device->Write(Endpoint::CommandOut, m_settings[i].data(), m_settings[i].size()));
		if (retval < 0)
			return retval;
	}

	if (m_hasTemperature)
	{
		retval = ToErrorCode(device->SetTemperature(m_temperature));
		if (retval < 0)
			return retval;
	}

	m_device = std::move(device);
	return SIMSPEC_SUCCESS;
}

int32_t Spec::GetNumOfPixel()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return m_isOpen ? static_cast<int32_t>(m_numOfPixel) : SIMSPEC_ERROR_HANDLE_INVALID;
}

int32_t Spec::GetPluginCount()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	Bytes reply;
	const int32_t retval = Query({ Code(Command::QueryPluginCount) }, 1, reply);
	return retval < 0 ? retval : reply[0];
}

int32_t Spec::SetIntegrationTime(uint32_t microsec)
{
	if (microsec < 1000 || microsec > 65535000)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	Bytes command(5, Code(Command::SetIntegrationTime));
	std::memcpy(&command[1], &microsec, sizeof(microsec));

	std::lock_guard<std::mutex> lock(m_mutex);
	return Configure(command);
}

int32_t Spec::SetScanToAverage(uint32_t scanAvg)
{
	if (scanAvg == 0 || scanAvg > INT_MAX)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	std::lock_guard<std::mutex> lock(m_mutex);
	m_scanAvg = scanAvg;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::SetBoxcarWidth(uint32_t width)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (width > m_numOfPixel)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	m_boxcarWidth = width;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::SetElectricDarkCorrection(uint8_t enable)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	m_electricDark = enable != 0;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::SetTriggerMode(uint8_t mode)
{
	if (mode > TRIGGER_EXTERNAL_EDGE)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	std::lock_guard<std::mutex> lock(m_mutex);
	return Configure({ Code(Command::SetTriggerMode), mode, 0 });
}

int32_t Spec::SetLampEnable(uint8_t enable)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return Configure({ Code(Command::SetStrobeEnable), static_cast<uint8_t>(enable != 0), 0 });
}

int32_t Spec::SetPowerEnable(uint8_t enable)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return Configure({ Code(Command::SetShutdownMode), static_cast<uint8_t>(enable != 0), 0 });
}

int32_t Spec::SetResponseTimeout(uint32_t millisec)
{
	if (millisec > INT_MAX)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	std::lock_guard<std::mutex> lock(m_mutex);
	m_responseTimeoutMs = millisec;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::GetIntegrationTime()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	Bytes reply;
	const int32_t retval = Query({ Code(Command::QueryStatus) }, 16, reply);
	if (retval < 0)
		return retval;

	int32_t microsec;
	std::memcpy(&microsec, &reply[2], sizeof(microsec));
	return microsec;
}

int32_t Spec::GetScanToAverage()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return static_cast<int32_t>(m_scanAvg);
}

int32_t Spec::GetBoxcarWidth()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return static_cast<int32_t>(m_boxcarWidth);
}

int32_t Spec::GetElectricDarkCorrection()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return m_electricDark ? 1 : 0;
}

int32_t Spec::GetTriggerMode()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return QueryStatus(7);
}

int32_t Spec::GetLampEnable()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return QueryStatus(6);
}

int32_t Spec::GetPowerEnable()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return QueryStatus(10);
}

int32_t Spec::GetResponseTimeout()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return static_cast<int32_t>(m_responseTimeoutMs);
}

int32_t Spec::SetTemperature(double celsius)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	const int32_t retval = ToErrorCode(m_device->SetTemperature(celsius));
	if (retval < 0)
		return retval;

	m_temperature = celsius;
	m_hasTemperature = true;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::GetTemperature(double* celsius)
{
	if (celsius == nullptr)
		return SIMSPEC_ERROR_PARAMS_INVALID;

	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	Bytes reply;
	const int32_t retval = Query({ Code(Command::ReadPcbTemperature) }, 3, reply);
	if (retval < 0)
		return retval;
	if (reply[0] != TemperatureOk)
		return SIMSPEC_ERROR_IO_INVALID_RESPONSE;

	*celsius = static_cast<int16_t>(ToUInt16(&reply[1])) * DegreesPerAdcCount;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::SetWavelengthCalibration(const double* coefs, uint32_t length)
{
	Coefficients values;
	if (coefs == nullptr || length != values.size())
		return SIMSPEC_ERROR_PARAMS_INVALID;
	std::copy_n(coefs, values.size(), values.begin());

	std::lock_guard<std::mutex> lock(m_mutex);
	int32_t retval = CheckIdle();
	if (retval < 0)
		return retval;

	for (uint32_t pixel = 0; pixel < m_numOfPixel; pixel++)
	{
		const double current = ToWavelength(values, pixel);
		if (!std::isfinite(current) || (pixel > 0 && current <= ToWavelength(values, pixel - 1)))
			return SIMSPEC_ERROR_PARAMS_INVALID;
	}

	char texts[4][32];
	for (size_t i = 0; i < values.size(); i++)
	{
		if (std::snprintf(texts[i], sizeof(texts[i]), "%.8e", values[i]) > static_cast<int>(InformationTextSize))
			return SIMSPEC_ERROR_PARAMS_INVALID;
	}
	for (uint8_t i = 0; i < 4; i++)
	{
		retval = StoreText(i + 1, texts[i]);
		if (retval < 0)
			return retval;
	}
	return LoadCalibration();
}

int32_t Spec::GetWavelengthCalibration(double* coefs, uint32_t length)
{
	if (coefs == nullptr)
		return SIMSPEC_ERROR_PARAMS_INVALID;

	std::lock_guard<std::mutex> lock(m_mutex);
	if (length < m_coefs.size())
		return SIMSPEC_ERROR_BUFFER_TOO_SMALL;

	std::copy(m_coefs.begin(), m_coefs.end(), coefs);
	return static_cast<int32_t>(m_coefs.size());
}

int32_t Spec::GetWavelength(double* buffer, uint32_t length)
{
	if (buffer == nullptr)
		return SIMSPEC_ERROR_PARAMS_INVALID;

	std::lock_guard<std::mutex> lock(m_mutex);
	if (length < m_numOfPixel)
		return SIMSPEC_ERROR_BUFFER_TOO_SMALL;

	for (uint32_t i = 0; i < m_numOfPixel; i++)
		buffer[i] = ToWavelength(m_coefs, i);
	return static_cast<int32_t>(m_numOfPixel);
}

int32_t Spec::GetSpectrum(double* buffer, uint32_t length)
{
	if (buffer == nullptr)
		return SIMSPEC_ERROR_PARAMS_INVALID;

	std::unique_lock<std::mutex> lock(m_mutex);
	const int32_t idle = CheckIdle();
	if (idle < 0)
		return idle;
	if (length < m_numOfPixel)
		return SIMSPEC_ERROR_BUFFER_TOO_SMALL;

	m_isAcquiring = true;
	m_isCanceled = false;

	int32_t retval;
	try
	{
		retval = Acquire(lock, buffer);
	}
	catch (const std::exception&)
	{
		retval = SIMSPEC_ERROR_IO_TRANSFERED_FAILED;
	}

	m_isAcquiring = false;
	return retval;
}

int32_t Spec::CancelSpectrum()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isAcquiring)
		return 0;

	m_isCanceled = true;
	m_wake.notify_all();
	return 1;
}

int32_t Spec::IsSaturated()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return m_isSaturated ? 1 : 0;
}

int32_t Spec::FireTrigger()
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return m_isOpen ? ToErrorCode(m_device->FireTrigger()) : SIMSPEC_ERROR_HANDLE_INVALID;
}

int32_t Spec::ReadInformation(uint8_t slot, char* buffer, uint32_t length)
{
	if (buffer == nullptr)
		return SIMSPEC_ERROR_PARAMS_INVALID;
	if (slot >= InformationSlots)
		return SIMSPEC_ERROR_OUT_OF_RANGE;

	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	std::string text;
	const int32_t retval = LoadText(slot, text);
	if (retval < 0)
		return retval;
	if (length <= text.size())
		return SIMSPEC_ERROR_BUFFER_TOO_SMALL;

	std::memcpy(buffer, text.c_str(), text.size() + 1);
	return static_cast<int32_t>(text.size());
}

int32_t Spec::WriteInformation(uint8_t slot, const char* text)
{
	if (text == nullptr || strnlen(text, InformationTextSize + 1) > InformationTextSize)
		return SIMSPEC_ERROR_PARAMS_INVALID;
	if (slot >= InformationSlots)
		return SIMSPEC_ERROR_OUT_OF_RANGE;
	for (const char* c = text; *c != 0; c++)
	{
		if (static_cast<uint8_t>(*c) > 0x7F)
			return SIMSPEC_ERROR_PARAMS_INVALID;
	}

	std::lock_guard<std::mutex> lock(m_mutex);
	return StoreText(slot, text);
}

int32_t Spec::ReadRegister(uint8_t address)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	Bytes reply;
	const int32_t retval = Query({ Code(Command::ReadRegister), address }, 3, reply);
	return retval < 0 ? retval : ToUInt16(&reply[1]);
}

int32_t Spec::WriteRegister(uint8_t address, uint16_t value)
{
	std::lock_guard<std::mutex> lock(m_mutex);
	return Configure({ Code(Command::WriteRegister), address,
		static_cast<uint8_t>(value), static_cast<uint8_t>(value >> 8) });
}

int32_t Spec::CheckIdle() const
{
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	return m_isAcquiring ? SIMSPEC_ERROR_SPECTROMETER_BUSY : SIMSPEC_SUCCESS;
}

int32_t Spec::Query(const Bytes& command, size_t replyLength, Bytes& reply)
{
	int32_t retval = ToErrorCode(m_device->Write(Endpoint::CommandOut, command.data(), command.size()));
	if (retval < 0)
		return retval;

	size_t length = 0;
	reply.assign(replyLength, 0);
	retval = ToErrorCode(m_device->Read(Endpoint::CommandIn, reply.data(), reply.size(), length));
	if (retval < 0)
		return retval;

	return length == replyLength ? SIMSPEC_SUCCESS : SIMSPEC_ERROR_IO_INVALID_RESPONSE;
}

int32_t Spec::QueryStatus(size_t offset)
{
	if (!m_isOpen)
		return SIMSPEC_ERROR_HANDLE_INVALID;

	Bytes reply;
	const int32_t retval = Query({ Code(Command::QueryStatus) }, 16, reply);
	return retval < 0 ? retval : reply[offset];
}

int32_t Spec::Configure(const Bytes& command)
{
	int32_t retval = CheckIdle();
	if (retval < 0)
		return retval;

	retval = ToErrorCode(m_device->Write(Endpoint::CommandOut, command.data(), command.size()));
	if (retval < 0)
		return retval;

	const bool hasAddress = command[0] == Code(Command::WriteInformation) || command[0] == Code(Command::WriteRegister);
	for (size_t i = 0; i < m_settings.size(); i++)
	{
		if (m_settings[i][0] == command[0] && (!hasAddress || m_settings[i][1] == command[1]))
		{
			m_settings.erase(m_settings.begin() + i);
			break;
		}
	}
	m_settings.push_back(command);
	return SIMSPEC_SUCCESS;
}

int32_t Spec::StoreText(uint8_t slot, const char* text)
{
	Bytes command(2 + InformationTextSize);
	command[0] = Code(Command::WriteInformation);
	command[1] = slot;
	std::memcpy(&command[2], text, std::strlen(text));
	return Configure(command);
}

int32_t Spec::LoadText(uint8_t slot, std::string& text)
{
	Bytes reply;
	const int32_t retval = Query({ Code(Command::QueryInformation), slot }, 2 + InformationTextSize, reply);
	if (retval < 0)
		return retval;

	const char* start = reinterpret_cast<const char*>(&reply[2]);
	text.assign(start, strnlen(start, InformationTextSize));
	return SIMSPEC_SUCCESS;
}

int32_t Spec::LoadCalibration()
{
	Coefficients coefs;
	for (uint8_t i = 0; i < 4; i++)
	{
		std::string text;
		const int32_t retval = LoadText(i + 1, text);
		if (retval < 0)
			return retval;

		char* end = nullptr;
		coefs[i] = std::strtod(text.c_str(), &end);
		if (text.empty() || *end != 0)
			return SIMSPEC_ERROR_IO_INVALID_RESPONSE;
	}
	m_coefs = coefs;
	return SIMSPEC_SUCCESS;
}

int32_t Spec::Acquire(std::unique_lock<std::mutex>& lock, double* buffer)
{
	Bytes reply;
	int32_t retval = Query({ Code(Command::QueryStatus) }, 16, reply);
	if (retval < 0)
		return retval;

	uint32_t microsec;
	std::memcpy(&microsec, &reply[2], sizeof(microsec));

	const uint32_t scans = m_scanAvg;
	const uint32_t boxcarWidth = m_boxcarWidth;
	const bool electricDark = m_electricDark;

	std::vector<double> counts(m_numOfPixel);
	bool saturated = false;
	Bytes frame;
	for (uint32_t scan = 0; scan < scans; scan++)
	{
		retval = ReadFrame(lock, std::chrono::microseconds(microsec), frame);
		if (retval < 0)
			return retval;

		for (size_t i = 0; i < counts.size(); i++)
		{
			double value = ToUInt16(&frame[i * 2]) * m_saturationScale;
			if (value >= MaxIntensity)
			{
				value = MaxIntensity;
				saturated = true;
			}
			counts[i] += value / scans;
		}
	}

	if (electricDark)
	{
		double dark = 0.0;
		for (uint32_t i = 0; i < OpticalBlackPixels; i++)
			dark += counts[i];
		dark /= OpticalBlackPixels;

		for (size_t i = 0; i < counts.size(); i++)
			counts[i] -= dark;
	}

	if (boxcarWidth > 0)
		counts = Smooth(counts, boxcarWidth);

	std::copy(counts.begin(), counts.end(), buffer);
	m_isSaturated = saturated;
	return static_cast<int32_t>(counts.size());
}

int32_t Spec::ReadFrame(std::unique_lock<std::mutex>& lock, std::chrono::microseconds integration, Bytes& frame)
{
	const uint8_t request = Code(Command::RequestSpectra);
	int32_t retval = ToErrorCode(m_device->Write(Endpoint::CommandOut, &request, 1));
	if (retval < 0)
		return retval;

	retval = WaitFrame(lock, integration, frame);
	if (retval < 0)
		m_device->AbortPipe(Endpoint::SpectraIn);
	return retval;
}

int32_t Spec::WaitFrame(std::unique_lock<std::mutex>& lock, std::chrono::microseconds integration, Bytes& frame)
{
	typedef std::chrono::steady_clock Clock;

	const Clock::time_point start = Clock::now();
	const Clock::time_point deadline = start + integration + std::chrono::milliseconds(m_responseTimeoutMs);

	frame.assign(m_numOfPixel * 2 + 1, 0);
	size_t received = 0;
	Clock::time_point wakeAt = start + integration;
	while (received < frame.size())
	{
		while (m_isOpen && !m_isCanceled && Clock::now() < wakeAt)
			m_wake.wait_until(lock, wakeAt);

		if (!m_isOpen)
			return SIMSPEC_ERROR_HANDLE_INVALID;
		if (m_isCanceled)
			return SIMSPEC_ERROR_SPECTROMETER_CANCELED;

		size_t length = 0;
		const Status status = m_device->Read(Endpoint::SpectraIn, &frame[received], frame.size() - received, length);
		if (status == Status::NoData)
		{
			const Clock::time_point now = Clock::now();
			if (now >= deadline)
				return SIMSPEC_ERROR_IO_TIMEOUT;
			wakeAt = now + std::chrono::milliseconds(1);
			continue;
		}
		if (status != Status::Ok)
			return ToErrorCode(status);
		received += length;
	}
	return frame.back() == SyncByte ? SIMSPEC_SUCCESS : SIMSPEC_ERROR_IO_INVALID_RESPONSE;
}
