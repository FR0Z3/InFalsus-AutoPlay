#define DEBUG
using System;
using System.Text;

namespace InFalsusAutoPlay;

internal static class ChartProbe
{
	internal static void DumpPlanes(IntPtr lnp, bool viaPlanes)
	{
		IntPtr intPtr = Memory.Ptr(lnp + Offsets.NotePlayer.ChartObject);
		if (!Memory.LooksLikeObject(intPtr))
		{
			Diagnostics.Warn("_T (lnp+0x40) unreadable");
			return;
		}
		IntPtr intPtr2 = Memory.Ptr(intPtr + Offsets.ChartObject.PlaneArrays);
		if (!Memory.LooksLikeObject(intPtr2))
		{
			Diagnostics.Warn("_T._vC unreadable");
			return;
		}
		int value = Memory.I32(intPtr2 + 32);
		IntPtr intPtr3 = Memory.Ptr(intPtr2 + 24);
		if (!Memory.LooksLikeObject(intPtr3))
		{
			Diagnostics.Warn("_T._vC entries unreadable");
			return;
		}
		int num = Memory.I32(intPtr3 + 24);
		StringBuilder stringBuilder = new StringBuilder($"planes: count={value} capacity={num} via={(viaPlanes ? "B" : "A")}");
		IntPtr intPtr4 = intPtr3 + 32;
		for (int i = 0; i < num && i < 32; i++)
		{
			int num2 = i * 24;
			int num3 = Memory.I32(intPtr4 + num2);
			int value2 = Memory.I32(intPtr4 + num2 + 8);
			IntPtr intPtr5 = Memory.Ptr(intPtr4 + num2 + 16);
			if (num3 < 0)
			{
				stringBuilder.Append(" | [").Append(i).Append("] free");
				continue;
			}
			if (!Memory.LooksLikeObject(intPtr5))
			{
				stringBuilder.Append(" | [").Append(i).Append("] key=").Append(value2).Append(" holder=bad");
				continue;
			}
			IntPtr intPtr6 = Memory.Ptr(intPtr5 + Offsets.PlaneHolder.NoteArray);
			int num4 = (Memory.LooksLikeObject(intPtr6) ? Memory.I32(intPtr6 + 24) : (-1));
			int value3 = Memory.I32(intPtr5 + Offsets.PlaneHolder.Count);
			stringBuilder.Append(" | [").Append(i).Append("] key=").Append(value2)
				.Append(" notes=").Append(num4).Append(" live=").Append(value3);
			if (num4 > 0)
			{
				IntPtr intPtr7 = intPtr6 + 32;
				stringBuilder.Append(" first(side=").Append(Memory.I32(intPtr7 + Offsets.Note.Side))
					.Append(" type=").Append(Memory.I32(intPtr7 + Offsets.Note.Type))
					.Append(" t=").Append(Memory.I32(intPtr7 + Offsets.Note.StartMs))
					.Append(" lanes=").Append(Memory.I32(intPtr7 + Offsets.Note.LaneFirst))
					.Append("..").Append(Memory.I32(intPtr7 + Offsets.Note.LaneLast))
					.Append(")");
			}
		}
		Diagnostics.Verbose(stringBuilder.ToString());
	}
}
