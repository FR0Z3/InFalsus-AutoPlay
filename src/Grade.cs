namespace InFalsusAutoPlay;

internal static class Grade
{
	internal const byte None = 0;

	internal const byte Miss = 1;

	internal const byte FarEarly = 2;

	internal const byte FarLate = 3;

	internal const byte NearEarly = 4;

	internal const byte NearLate = 5;

	internal const byte Perfect = 6;

	internal const byte Unreadable = byte.MaxValue;
}
