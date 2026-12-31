#ifndef SIMSPEC_H
#define SIMSPEC_H

#include "DllDecl.h"
#include "Typedef.h"

#ifdef __cplusplus

#include <memory>

namespace simspec {
	class Spec;
}

class SimSpec
{
private:
	static SimSpec*					m_instance;
	std::shared_ptr<simspec::Spec>	m_spec;

	std::shared_ptr<simspec::Spec>	GetSpec();

public:
	static SimSpec*	GetInstance();
	static void		Shutdown();
	static int32_t	GetLastError();
	static int32_t	GetAPIVersion(char* buffer, uint32_t bufferSize);

	int32_t		OpenSystem();
	int32_t		CloseSystem();
	int32_t		Reconnect();

	int32_t		ConfigureSimulation(const SIMULATION_OPTION* option);
	int32_t		ConfigurePeaks(const SPECTRAL_PEAK* peaks, uint32_t count);

	int32_t		GetSerialNumber(char* buffer, uint32_t length);
	int32_t		GetNumOfPixel();
	int32_t		GetMaxIntensity();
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
};

extern "C" {
#endif

	SIMSPEC_API void*		SimSpec_GetInstance();
	SIMSPEC_API void		SimSpec_Shutdown();
	SIMSPEC_API int32_t		SimSpec_GetLastError();
	SIMSPEC_API int32_t		SimSpec_GetAPIVersion(char* buffer, uint32_t bufferSize);

	SIMSPEC_API int32_t		SimSpec_OpenSystem();
	SIMSPEC_API int32_t		SimSpec_CloseSystem();
	SIMSPEC_API int32_t		SimSpec_Reconnect();

	SIMSPEC_API int32_t		SimSpec_ConfigureSimulation(const SIMULATION_OPTION* option);
	SIMSPEC_API int32_t		SimSpec_ConfigurePeaks(const SPECTRAL_PEAK* peaks, uint32_t count);

	SIMSPEC_API int32_t		SimSpec_GetSerialNumber(char* buffer, uint32_t length);
	SIMSPEC_API int32_t		SimSpec_GetNumOfPixel();
	SIMSPEC_API int32_t		SimSpec_GetMaxIntensity();
	SIMSPEC_API int32_t		SimSpec_GetPluginCount();

	SIMSPEC_API int32_t		SimSpec_SetIntegrationTime(uint32_t microsec);
	SIMSPEC_API int32_t		SimSpec_SetScanToAverage(uint32_t scanAvg);
	SIMSPEC_API int32_t		SimSpec_SetBoxcarWidth(uint32_t width);
	SIMSPEC_API int32_t		SimSpec_SetElectricDarkCorrection(uint8_t enable);
	SIMSPEC_API int32_t		SimSpec_SetTriggerMode(uint8_t mode);
	SIMSPEC_API int32_t		SimSpec_SetLampEnable(uint8_t enable);
	SIMSPEC_API int32_t		SimSpec_SetPowerEnable(uint8_t enable);
	SIMSPEC_API int32_t		SimSpec_SetResponseTimeout(uint32_t millisec);

	SIMSPEC_API int32_t		SimSpec_GetIntegrationTime();
	SIMSPEC_API int32_t		SimSpec_GetScanToAverage();
	SIMSPEC_API int32_t		SimSpec_GetBoxcarWidth();
	SIMSPEC_API int32_t		SimSpec_GetElectricDarkCorrection();
	SIMSPEC_API int32_t		SimSpec_GetTriggerMode();
	SIMSPEC_API int32_t		SimSpec_GetLampEnable();
	SIMSPEC_API int32_t		SimSpec_GetPowerEnable();
	SIMSPEC_API int32_t		SimSpec_GetResponseTimeout();

	SIMSPEC_API int32_t		SimSpec_SetTemperature(double celsius);
	SIMSPEC_API int32_t		SimSpec_GetTemperature(double* celsius);

	SIMSPEC_API int32_t		SimSpec_SetWavelengthCalibration(const double* coefs, uint32_t length);
	SIMSPEC_API int32_t		SimSpec_GetWavelengthCalibration(double* coefs, uint32_t length);
	SIMSPEC_API int32_t		SimSpec_GetWavelength(double* buffer, uint32_t length);

	SIMSPEC_API int32_t		SimSpec_GetSpectrum(double* buffer, uint32_t length);
	SIMSPEC_API int32_t		SimSpec_CancelSpectrum();
	SIMSPEC_API int32_t		SimSpec_IsSaturated();
	SIMSPEC_API int32_t		SimSpec_FireTrigger();

	SIMSPEC_API int32_t		SimSpec_ReadInformation(uint8_t slot, char* buffer, uint32_t length);
	SIMSPEC_API int32_t		SimSpec_WriteInformation(uint8_t slot, const char* text);
	SIMSPEC_API int32_t		SimSpec_ReadRegister(uint8_t address);
	SIMSPEC_API int32_t		SimSpec_WriteRegister(uint8_t address, uint16_t value);

#ifdef __cplusplus
}
#endif

#endif
