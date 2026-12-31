#ifndef SIMSPEC_LAST_ERROR_H
#define SIMSPEC_LAST_ERROR_H

#include <atomic>
#include <stdint.h>

extern std::atomic<int32_t> SIMSPEC_LastError;

#define SIMSPEC_GET_LAST_ERROR()	(SIMSPEC_LastError.load())

#define SIMSPEC_RETURN_WITH_LAST_ERROR(res) do { \
	const int32_t simspec_result_ = (int32_t)(res); \
	SIMSPEC_LastError = simspec_result_ < 0 ? simspec_result_ : 0; \
	return simspec_result_; \
} while (0)

#endif
