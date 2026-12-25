#define DEBUG
using System;
using System.Text;
using UnityEngine;

namespace InFalsusAutoPlay;

internal static class SettingsProbe
{
	internal static void RowState(IntPtr panel, string why)
	{
		IntPtr intPtr = Memory.Ptr(panel + SettingsOffsets.Panel_AssistMode);
		if (!Memory.LooksLikeObject(intPtr))
		{
			Diagnostics.Verbose($"AUTO row: probe ({why}) - the assist row at +0x{SettingsOffsets.Panel_AssistMode:X} is not readable");
			return;
		}
		StringBuilder stringBuilder = new StringBuilder($"AUTO row: probe ({why}) - assist row @0x{intPtr.ToInt64():X}");
		stringBuilder.Append(" name='").Append(Name(intPtr)).Append('\'');
		stringBuilder.Append(" live=").Append(Live(intPtr));
		stringBuilder.Append(" disabledVisual=").Append(SubActive(intPtr, SettingsOffsets.Bar_DisabledElements));
		stringBuilder.Append(" activeVisual=").Append(SubActive(intPtr, SettingsOffsets.Bar_ActiveElements));
		stringBuilder.Append(" options=").Append(Options(intPtr));
		stringBuilder.Append(" index=").Append(Memory.I32(intPtr + SettingsOffsets.Bar_Index));
		stringBuilder.Append(" value=").Append(Memory.I32(intPtr + SettingsOffsets.Bar_Value));
		stringBuilder.Append(" cb=").Append((Memory.Ptr(intPtr + SettingsOffsets.Bar_OnValueChanged) != IntPtr.Zero) ? "bound" : "null");
		Diagnostics.Verbose(stringBuilder.ToString());
		DumpSiblings(intPtr);
	}

	private static void DumpSiblings(IntPtr row)
	{
		try
		{
			Transform parent = new Component(row).transform.parent;
			if (!((UnityEngine.Object)(object)parent == (UnityEngine.Object)null))
			{
				StringBuilder stringBuilder = new StringBuilder("AUTO row: probe - container '" + ((UnityEngine.Object)parent).name + "' holds");
				int num = Math.Min(parent.childCount, 24);
				for (int i = 0; i < num; i++)
				{
					Transform child = parent.GetChild(i);
					stringBuilder.Append(" | ").Append(i).Append(":'")
						.Append(((UnityEngine.Object)(object)child == (UnityEngine.Object)null) ? "?" : ((UnityEngine.Object)child).name)
						.Append('\'');
				}
				Diagnostics.Verbose(stringBuilder.ToString());
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("AUTO row: probe could not walk the container (" + Diagnostics.Describe(e) + ")");
		}
	}

	private static string Name(IntPtr component)
	{
		try
		{
			GameObject gameObject = new Component(component).gameObject;
			return ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null) ? "?" : ((UnityEngine.Object)gameObject).name;
		}
		catch
		{
			return "?";
		}
	}

	private static string Live(IntPtr component)
	{
		try
		{
			GameObject gameObject = new Component(component).gameObject;
			return ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null) ? "?" : gameObject.activeInHierarchy.ToString();
		}
		catch
		{
			return "?";
		}
	}

	private static string SubActive(IntPtr row, int offset)
	{
		try
		{
			IntPtr intPtr = Memory.Ptr(row + offset);
			if (!Memory.LooksLikeObject(intPtr))
			{
				return "?";
			}
			GameObject gameObject = new Component(intPtr).gameObject;
			return ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null) ? "?" : gameObject.activeSelf.ToString();
		}
		catch
		{
			return "?";
		}
	}

	private static int Options(IntPtr row)
	{
		IntPtr intPtr = Memory.Ptr(row + SettingsOffsets.Bar_Buttons);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return -1;
		}
		return Memory.I32(intPtr + 24);
	}
}
