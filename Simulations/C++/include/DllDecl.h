#ifndef SIMSPEC_DLL_DECL_H
#define SIMSPEC_DLL_DECL_H

#ifdef SIMSPEC_EXPORTS
	#define SIMSPEC_API __declspec(dllexport)
#else
	#define SIMSPEC_API __declspec(dllimport)
#endif

#endif
