#define DEBUG
using System;
using UnityEngine;

namespace InFalsusAutoPlay;

internal static class Tooltip
{
	private const string TooltipOwnerClass = "CoreScene";

	private static IntPtr _component;

	private static bool _looked;

	internal static IntPtr Resolve()
	{
		if (_looked)
		{
			return _component;
		}
		_looked = true;
		try
		{
			IntPtr intPtr = FieldResolver.ClassPointer("CoreScene");
			if (intPtr == IntPtr.Zero)
			{
				intPtr = Memory.Ptr(GameAssembly.FromRva(51969960L));
				if (Memory.LooksLikeObject(intPtr))
				{
					Diagnostics.Warn("CoreScene was not found by name; the tooltip is being reached through the address of its class slot");
				}
			}
			if (!Memory.LooksLikeObject(intPtr))
			{
				Diagnostics.Warn("the tooltip owner class is not initialised; the hover sentence cannot be replaced");
				return IntPtr.Zero;
			}
			IntPtr p = Memory.Ptr(intPtr + 184);
			if (!Memory.LooksLikeObject(p))
			{
				return IntPtr.Zero;
			}
			IntPtr intPtr2 = Memory.Ptr(p);
			if (!Memory.LooksLikeObject(intPtr2))
			{
				return IntPtr.Zero;
			}
			IntPtr intPtr3 = Memory.Ptr(intPtr2 + SettingsOffsets.Singleton_Tooltip);
			if (!Memory.LooksLikeObject(intPtr3))
			{
				return IntPtr.Zero;
			}
			_component = intPtr3;
			Diagnostics.Verbose($"AUTO row: hover tooltip is 0x{intPtr3.ToInt64():X} ('{((UnityEngine.Object)new Component(intPtr3).gameObject).name}')");
			return _component;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not reach the hover tooltip: " + Diagnostics.Describe(e));
			return IntPtr.Zero;
		}
	}

	internal static void Forget()
	{
		_component = IntPtr.Zero;
		_looked = false;
	}
}
