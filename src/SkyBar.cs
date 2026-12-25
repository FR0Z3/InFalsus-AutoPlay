using System;

namespace InFalsusAutoPlay;

internal sealed class SkyBar
{
	internal long Pins;

	internal void Pin(IntPtr engine)
	{
		if (!Config.DryRun && Memory.LooksLikeObject(engine))
		{
			Memory.WriteF64(engine + Offsets.SafeArea.SafeDuration, 300.0);
			Memory.WriteF64(engine + Offsets.SafeArea.ForcedMiss, 0.0);
			Memory.WriteU8(engine + Offsets.SafeArea.StartOk, 1);
			Pins++;
		}
	}
}
