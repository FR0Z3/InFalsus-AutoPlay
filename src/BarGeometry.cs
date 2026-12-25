using System;

namespace InFalsusAutoPlay;

internal static class BarGeometry
{
	internal static float CurrentCentreX(IntPtr note)
	{
		double num = Memory.I32(note + Offsets.Note.EndMs) - Memory.I32(note + Offsets.Note.StartMs);
		if (num <= 0.5)
		{
			return Memory.F32(note + Offsets.Note.StartX);
		}
		double num2 = Memory.F64(note + Offsets.Note.DeltaMs);
		double num3 = ((num2 > 0.0) ? 0.0 : (0.0 - num2));
		double progress = Math.Min(1.0, num3 / num);
		return Centre(Memory.F32(note + Offsets.Note.StartX), Memory.F32(note + Offsets.Note.EndX), Memory.F32(note + Offsets.Note.StartWidth), Memory.F32(note + Offsets.Note.EndWidth), Memory.I32(note + Offsets.Note.Flags), progress);
	}

	internal static float CurrentCentreX(ChartNote note, double nowMs)
	{
		double num = note.EndMs - note.StartMs;
		if (num <= 0.5)
		{
			return note.StartX;
		}
		double num2 = (nowMs - (double)note.StartMs) / num;
		if (num2 < 0.0)
		{
			num2 = 0.0;
		}
		else if (num2 > 1.0)
		{
			num2 = 1.0;
		}
		return Centre(note.StartX, note.EndX, note.StartWidth, note.EndWidth, note.Flags, num2);
	}

	private static float Centre(float startX, float endX, float startW, float endW, int flags, double progress)
	{
		float num = startW * 0.5f;
		float num2 = endW * 0.5f;
		float num3 = endX - num2 - (startX - num);
		float num4 = endX + num2 - (startX + num);
		float num5 = 0f - num + startX + (float)((double)num3 * Ease(LeftEase(flags), progress));
		float num6 = num + startX + (float)((double)num4 * Ease(RightEase(flags), progress));
		return (num5 + num6) * 0.5f;
	}

	private static int LeftEase(int flags)
	{
		return ((flags & 8) != 0) ? 1 : (((flags & 0x10) != 0) ? 2 : 0);
	}

	private static int RightEase(int flags)
	{
		return ((flags & 0x40) != 0) ? 1 : (((flags & 0x80) != 0) ? 2 : 0);
	}

	private static double Ease(int kind, double p)
	{
		return kind switch
		{
			1 => Math.Sin(p * (Math.PI / 2.0)), 
			2 => 1.0 - Math.Cos(p * (Math.PI / 2.0)), 
			_ => p, 
		};
	}
}
