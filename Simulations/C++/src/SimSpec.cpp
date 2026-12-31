#include "../include/SimSpec.h"
#include "../include/Spec.h"
#include "../include/LastError.h"
#include "../include/Version.h"

#include <cstring>
#include <exception>
#include <mutex>
#include <new>

using namespace simspec;

std::atomic<int32_t>		SIMSPEC_LastError(0);
SimSpec*					SimSpec::m_instance = nullptr;

namespace
{
	std::mutex					muxInstance;
	std::mutex					muxControl;
	SIMULATION_OPTION			simulationOption = { sizeof(SIMULATION_OPTION), { 0, 0 }, 1, 1.0, 5.0, 0.0, 0, 0, 0, 0 };
	std::vector<SPECTRAL_PEAK>	simulationPeaks = SpectrometerDevice::DefaultPeaks();
}

SimSpec* SimSpec::GetInstance()
{
	std::lock_guard<std::mutex> lock(muxInstance);
	if (m_instance == nullptr)
		m_instance = new (std::nothrow) SimSpec();
	return m_instance;
}

void SimSpec::Shutdown()
{
	std::lock_guard<std::mutex> lock(muxInstance);
	delete m_instance;
	m_instance = nullptr;
}

int32_t SimSpec::GetLastError()
{
	return SIMSPEC_GET_LAST_ERROR();
}

int32_t SimSpec::GetAPIVersion(char* buffer, uint32_t bufferSize)
{
	const size_t length = std::strlen(SIMSPEC_VERSION_STRING);
	if (buffer == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_PARAMS_INVALID);
	if (bufferSize <= length)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_BUFFER_TOO_SMALL);

	std::memcpy(buffer, SIMSPEC_VERSION_STRING, length + 1);
	SIMSPEC_RETURN_WITH_LAST_ERROR(length);
}

std::shared_ptr<Spec> SimSpec::GetSpec()
{
	std::lock_guard<std::mutex> lock(muxControl);
	return m_spec;
}

int32_t SimSpec::OpenSystem()
{
	std::lock_guard<std::mutex> lock(muxControl);
	if (m_spec != nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_NEED_CLOSE_SYSTEM);

	int32_t retval = SIMSPEC_ERROR_INIT_FAILED;
	try
	{
		std::shared_ptr<Spec> spec = std::make_shared<Spec>(simulationOption, simulationPeaks);
		retval = spec->Open();
		if (retval >= 0)
			m_spec = spec;
	}
	catch (const std::exception&)
	{
		retval = SIMSPEC_ERROR_INIT_FAILED;
	}
	SIMSPEC_RETURN_WITH_LAST_ERROR(retval);
}

int32_t SimSpec::CloseSystem()
{
	std::lock_guard<std::mutex> lock(muxControl);
	if (m_spec != nullptr)
	{
		m_spec->Close();
		m_spec = nullptr;
	}
	SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_SUCCESS);
}

int32_t SimSpec::ConfigureSimulation(const SIMULATION_OPTION* option)
{
	if (option == nullptr || option->Length != sizeof(SIMULATION_OPTION))
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_PARAMS_INVALID);

	try
	{
		SpectrometerDevice::ValidateOption(*option);
	}
	catch (const std::exception&)
	{
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_PARAMS_INVALID);
	}

	std::lock_guard<std::mutex> lock(muxControl);
	if (m_spec != nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_NEED_CLOSE_SYSTEM);

	simulationOption = *option;
	SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_SUCCESS);
}

int32_t SimSpec::ConfigurePeaks(const SPECTRAL_PEAK* peaks, uint32_t count)
{
	if (peaks == nullptr && count > 0)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_PARAMS_INVALID);

	std::vector<SPECTRAL_PEAK> values;
	try
	{
		if (peaks == nullptr)
			values = SpectrometerDevice::DefaultPeaks();
		else
			values.assign(peaks, peaks + count);

		ValidatePeaks(values);
	}
	catch (const std::exception&)
	{
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_PARAMS_INVALID);
	}

	std::lock_guard<std::mutex> lock(muxControl);
	if (m_spec != nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_NEED_CLOSE_SYSTEM);

	simulationPeaks.swap(values);
	SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_SUCCESS);
}

int32_t SimSpec::Reconnect()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->Reconnect());
}

int32_t SimSpec::GetSerialNumber(char* buffer, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->ReadInformation(0, buffer, length));
}

int32_t SimSpec::GetNumOfPixel()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetNumOfPixel());
}

int32_t SimSpec::GetMaxIntensity()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(65535);
}

int32_t SimSpec::GetPluginCount()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetPluginCount());
}

int32_t SimSpec::SetIntegrationTime(uint32_t microsec)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetIntegrationTime(microsec));
}

int32_t SimSpec::SetScanToAverage(uint32_t scanAvg)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetScanToAverage(scanAvg));
}

int32_t SimSpec::SetBoxcarWidth(uint32_t width)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetBoxcarWidth(width));
}

int32_t SimSpec::SetElectricDarkCorrection(uint8_t enable)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetElectricDarkCorrection(enable));
}

int32_t SimSpec::SetTriggerMode(uint8_t mode)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetTriggerMode(mode));
}

int32_t SimSpec::SetLampEnable(uint8_t enable)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetLampEnable(enable));
}

int32_t SimSpec::SetPowerEnable(uint8_t enable)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetPowerEnable(enable));
}

int32_t SimSpec::SetResponseTimeout(uint32_t millisec)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetResponseTimeout(millisec));
}

int32_t SimSpec::GetIntegrationTime()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetIntegrationTime());
}

int32_t SimSpec::GetScanToAverage()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetScanToAverage());
}

int32_t SimSpec::GetBoxcarWidth()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetBoxcarWidth());
}

int32_t SimSpec::GetElectricDarkCorrection()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetElectricDarkCorrection());
}

int32_t SimSpec::GetTriggerMode()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetTriggerMode());
}

int32_t SimSpec::GetLampEnable()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetLampEnable());
}

int32_t SimSpec::GetPowerEnable()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetPowerEnable());
}

int32_t SimSpec::GetResponseTimeout()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetResponseTimeout());
}

int32_t SimSpec::SetTemperature(double celsius)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetTemperature(celsius));
}

int32_t SimSpec::GetTemperature(double* celsius)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetTemperature(celsius));
}

int32_t SimSpec::SetWavelengthCalibration(const double* coefs, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->SetWavelengthCalibration(coefs, length));
}

int32_t SimSpec::GetWavelengthCalibration(double* coefs, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetWavelengthCalibration(coefs, length));
}

int32_t SimSpec::GetWavelength(double* buffer, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetWavelength(buffer, length));
}

int32_t SimSpec::GetSpectrum(double* buffer, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->GetSpectrum(buffer, length));
}

int32_t SimSpec::CancelSpectrum()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->CancelSpectrum());
}

int32_t SimSpec::IsSaturated()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->IsSaturated());
}

int32_t SimSpec::FireTrigger()
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->FireTrigger());
}

int32_t SimSpec::ReadInformation(uint8_t slot, char* buffer, uint32_t length)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->ReadInformation(slot, buffer, length));
}

int32_t SimSpec::WriteInformation(uint8_t slot, const char* text)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->WriteInformation(slot, text));
}

int32_t SimSpec::ReadRegister(uint8_t address)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->ReadRegister(address));
}

int32_t SimSpec::WriteRegister(uint8_t address, uint16_t value)
{
	std::shared_ptr<Spec> spec = GetSpec();
	if (spec == nullptr)
		SIMSPEC_RETURN_WITH_LAST_ERROR(SIMSPEC_ERROR_HANDLE_INVALID);

	SIMSPEC_RETURN_WITH_LAST_ERROR(spec->WriteRegister(address, value));
}

void* SimSpec_GetInstance()
{
	return SimSpec::GetInstance();
}

void SimSpec_Shutdown()
{
	SimSpec::Shutdown();
}

int32_t SimSpec_GetLastError()
{
	return SimSpec::GetLastError();
}

int32_t SimSpec_GetAPIVersion(char* buffer, uint32_t bufferSize)
{
	return SimSpec::GetAPIVersion(buffer, bufferSize);
}

int32_t SimSpec_OpenSystem()
{
	return SimSpec::GetInstance()->OpenSystem();
}

int32_t SimSpec_CloseSystem()
{
	return SimSpec::GetInstance()->CloseSystem();
}

int32_t SimSpec_Reconnect()
{
	return SimSpec::GetInstance()->Reconnect();
}

int32_t SimSpec_ConfigureSimulation(const SIMULATION_OPTION* option)
{
	return SimSpec::GetInstance()->ConfigureSimulation(option);
}

int32_t SimSpec_ConfigurePeaks(const SPECTRAL_PEAK* peaks, uint32_t count)
{
	return SimSpec::GetInstance()->ConfigurePeaks(peaks, count);
}

int32_t SimSpec_GetSerialNumber(char* buffer, uint32_t length)
{
	return SimSpec::GetInstance()->GetSerialNumber(buffer, length);
}

int32_t SimSpec_GetNumOfPixel()
{
	return SimSpec::GetInstance()->GetNumOfPixel();
}

int32_t SimSpec_GetMaxIntensity()
{
	return SimSpec::GetInstance()->GetMaxIntensity();
}

int32_t SimSpec_GetPluginCount()
{
	return SimSpec::GetInstance()->GetPluginCount();
}

int32_t SimSpec_SetIntegrationTime(uint32_t microsec)
{
	return SimSpec::GetInstance()->SetIntegrationTime(microsec);
}

int32_t SimSpec_SetScanToAverage(uint32_t scanAvg)
{
	return SimSpec::GetInstance()->SetScanToAverage(scanAvg);
}

int32_t SimSpec_SetBoxcarWidth(uint32_t width)
{
	return SimSpec::GetInstance()->SetBoxcarWidth(width);
}

int32_t SimSpec_SetElectricDarkCorrection(uint8_t enable)
{
	return SimSpec::GetInstance()->SetElectricDarkCorrection(enable);
}

int32_t SimSpec_SetTriggerMode(uint8_t mode)
{
	return SimSpec::GetInstance()->SetTriggerMode(mode);
}

int32_t SimSpec_SetLampEnable(uint8_t enable)
{
	return SimSpec::GetInstance()->SetLampEnable(enable);
}

int32_t SimSpec_SetPowerEnable(uint8_t enable)
{
	return SimSpec::GetInstance()->SetPowerEnable(enable);
}

int32_t SimSpec_SetResponseTimeout(uint32_t millisec)
{
	return SimSpec::GetInstance()->SetResponseTimeout(millisec);
}

int32_t SimSpec_GetIntegrationTime()
{
	return SimSpec::GetInstance()->GetIntegrationTime();
}

int32_t SimSpec_GetScanToAverage()
{
	return SimSpec::GetInstance()->GetScanToAverage();
}

int32_t SimSpec_GetBoxcarWidth()
{
	return SimSpec::GetInstance()->GetBoxcarWidth();
}

int32_t SimSpec_GetElectricDarkCorrection()
{
	return SimSpec::GetInstance()->GetElectricDarkCorrection();
}

int32_t SimSpec_GetTriggerMode()
{
	return SimSpec::GetInstance()->GetTriggerMode();
}

int32_t SimSpec_GetLampEnable()
{
	return SimSpec::GetInstance()->GetLampEnable();
}

int32_t SimSpec_GetPowerEnable()
{
	return SimSpec::GetInstance()->GetPowerEnable();
}

int32_t SimSpec_GetResponseTimeout()
{
	return SimSpec::GetInstance()->GetResponseTimeout();
}

int32_t SimSpec_SetTemperature(double celsius)
{
	return SimSpec::GetInstance()->SetTemperature(celsius);
}

int32_t SimSpec_GetTemperature(double* celsius)
{
	return SimSpec::GetInstance()->GetTemperature(celsius);
}

int32_t SimSpec_SetWavelengthCalibration(const double* coefs, uint32_t length)
{
	return SimSpec::GetInstance()->SetWavelengthCalibration(coefs, length);
}

int32_t SimSpec_GetWavelengthCalibration(double* coefs, uint32_t length)
{
	return SimSpec::GetInstance()->GetWavelengthCalibration(coefs, length);
}

int32_t SimSpec_GetWavelength(double* buffer, uint32_t length)
{
	return SimSpec::GetInstance()->GetWavelength(buffer, length);
}

int32_t SimSpec_GetSpectrum(double* buffer, uint32_t length)
{
	return SimSpec::GetInstance()->GetSpectrum(buffer, length);
}

int32_t SimSpec_CancelSpectrum()
{
	return SimSpec::GetInstance()->CancelSpectrum();
}

int32_t SimSpec_IsSaturated()
{
	return SimSpec::GetInstance()->IsSaturated();
}

int32_t SimSpec_FireTrigger()
{
	return SimSpec::GetInstance()->FireTrigger();
}

int32_t SimSpec_ReadInformation(uint8_t slot, char* buffer, uint32_t length)
{
	return SimSpec::GetInstance()->ReadInformation(slot, buffer, length);
}

int32_t SimSpec_WriteInformation(uint8_t slot, const char* text)
{
	return SimSpec::GetInstance()->WriteInformation(slot, text);
}

int32_t SimSpec_ReadRegister(uint8_t address)
{
	return SimSpec::GetInstance()->ReadRegister(address);
}

int32_t SimSpec_WriteRegister(uint8_t address, uint16_t value)
{
	return SimSpec::GetInstance()->WriteRegister(address, value);
}
