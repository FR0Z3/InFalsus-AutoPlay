using System;
using System.Runtime.InteropServices;

namespace InFalsusAutoPlay;

internal static class GameAssembly
{
	private const string Module = "GameAssembly.dll";

	private static IntPtr _base;

	internal static IntPtr Base
	{
		get
		{
			if (_base == IntPtr.Zero)
			{
				_base = GetModuleHandleW("GameAssembly.dll");
			}
			return _base;
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr GetModuleHandleW(string moduleName);

	internal static IntPtr FromRva(long rva)
	{
		if (rva <= 0)
		{
			// RVA 0 is the PE header, not a method entry.  Returning it would hand a
			// detour a plausible-looking pointer into the image header.
			return IntPtr.Zero;
		}
		IntPtr intPtr = Base;
		return (intPtr == IntPtr.Zero) ? IntPtr.Zero : ((IntPtr)(intPtr.ToInt64() + rva));
	}
}
