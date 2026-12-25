using System;
using System.Text;
using BepInEx.Logging;

namespace InFalsusAutoPlay;

internal static class Diagnostics
{
	private static ManualLogSource Sink => Plugin.Logs;

	internal static void Info(string message)
	{
		Sink?.LogInfo(message);
	}

	/// <summary>
	/// A per-run or per-scene summary.  Costs one call per event, nothing per frame.
	/// </summary>
	internal static void Detailed(string message)
	{
		if (Config.LogDetailed)
		{
			Sink?.LogInfo(message);
		}
	}

	/// <summary>
	/// A per-widget dump or a one-shot probe.  Expected to be verbose; never on in an
	/// ordinary session.
	/// </summary>
	internal static void Verbose(string message)
	{
		// Debug verbose logging is disabled in distribution builds.
	}
	internal static void Load(string message)
	{
		Sink?.LogInfo(message);
	}

	internal static void Error(string message)
	{
		Sink?.LogError(message);
	}

	internal static void Warn(string message)
	{
		Sink?.LogWarning(message);
	}

	internal static string Describe(Exception e)
	{
		if (e == null)
		{
			return "<null>";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (Exception ex = e; ex != null; ex = ex.InnerException)
		{
			if (stringBuilder.Length > 0)
			{
				stringBuilder.Append(" <- ");
			}
			stringBuilder.Append(ex.GetType().Name).Append(": ").Append(ex.Message);
		}
		return stringBuilder.ToString();
	}
}
