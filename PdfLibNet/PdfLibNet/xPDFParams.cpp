
#include "xPDFParams.h"
using namespace System;
using namespace System::Runtime::InteropServices;

#ifdef _WIN64
  namespace PDFLibNet64 {
#else
  namespace PDFLibNet32 {
#endif
	xPDFParams::!xPDFParams()
	{
			
	}

	xPDFParams::xPDFParams(System::String ^configFile)
		: _globalParams(0)
	{
		IntPtr ptr = Marshal::StringToCoTaskMemAnsi(configFile);
		char *singleByte= (char*)ptr.ToPointer();
//		int ret;
		try{
			_globalParams=new XPDFParamsInterop(singleByte);
		}finally{
			Marshal::FreeCoTaskMem(ptr);
		}
	}
}
