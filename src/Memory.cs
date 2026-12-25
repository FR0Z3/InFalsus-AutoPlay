using System;
using Il2CppInterop.Runtime;

namespace InFalsusAutoPlay;

internal static class Memory
{
	internal unsafe static float F32(IntPtr p)
	{
		return *(float*)(void*)p;
	}

	internal unsafe static double F64(IntPtr p)
	{
		return *(double*)(void*)p;
	}

	internal unsafe static int I32(IntPtr p)
	{
		return *(int*)(void*)p;
	}

	internal unsafe static long I64(IntPtr p)
	{
		return *(long*)(void*)p;
	}

	/// <summary>Write a byte at a raw address.  Used by the judgement guard, which
	/// rewrites a grade the game has already stored.</summary>
	internal unsafe static void SetU8(IntPtr p, byte value)
	{
		*(byte*)(void*)p = value;
	}
	internal unsafe static byte U8(IntPtr p)
	{
		return *(byte*)(void*)p;
	}

	internal unsafe static IntPtr Ptr(IntPtr p)
	{
		return *(IntPtr*)(void*)p;
	}

	internal unsafe static void WriteF32(IntPtr p, float v)
	{
		*(float*)(void*)p = v;
	}

	internal unsafe static void WriteF64(IntPtr p, double v)
	{
		*(double*)(void*)p = v;
	}

	internal unsafe static void WriteU8(IntPtr p, byte v)
	{
		*(byte*)(void*)p = v;
	}

	internal unsafe static bool LooksLikeObject(IntPtr p)
	{
		if (p == IntPtr.Zero)
		{
			return false;
		}
		long num = p.ToInt64();
		if (num < 65536 || num > 140737488355327L || (num & 7) != 0)
		{
			return false;
		}
		long num2 = *(long*)(void*)p;
		return num2 > 65536 && num2 < 140737488355327L;
	}

	internal static bool LooksLikeNote(IntPtr p)
	{
		long num = p.ToInt64();
		if (num < 65536 || num > 140737488355327L || (num & 7) != 0)
		{
			return false;
		}
		int num2 = I32(p + Offsets.Note.Side);
		if (num2 < 0 || num2 > 4)
		{
			return false;
		}
		int num3 = I32(p + Offsets.Note.Type);
		return num3 >= 0 && num3 <= 8;
	}

	internal static string Text(IntPtr s, int limit = 64)
	{
		if (!LooksLikeObject(s))
		{
			return null;
		}
		int num = IL2CPP.il2cpp_string_length(s);
		if (num <= 0 || num > limit)
		{
			return null;
		}
		return IL2CPP.Il2CppStringToManaged(s);
	}

	internal static IntPtr InputLanes(IntPtr engine)
	{
		if (!LooksLikeObject(engine))
		{
			return IntPtr.Zero;
		}
		IntPtr intPtr = Ptr(engine + Offsets.Engine.Input);
		if (!LooksLikeObject(intPtr))
		{
			return IntPtr.Zero;
		}
		int num = I32(intPtr + 24);
		if (num < 6 || num > 64)
		{
			return IntPtr.Zero;
		}
		Offsets.InputLane.Stride = FieldResolver.ElementSize(intPtr, "InputLane.Stride", Offsets.InputLane.Stride);
		return intPtr + 32;
	}

	internal static IntPtr Lane(IntPtr lanes, int lane)
	{
		return lanes + lane * Offsets.InputLane.Stride;
	}
}
