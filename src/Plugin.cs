using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace InFalsusAutoPlay;

/// <summary>
/// BepInEx entry point.  The MelonLoader original split startup across
/// <c>OnInitializeMelon</c> / <c>OnLateInitializeMelon</c>; here both halves run from
/// <see cref="Load"/>, which the chainloader calls after IL2CPP is up and the interop
/// assemblies are loaded — the equivalent point in the lifecycle.
/// </summary>
[BepInPlugin(Guid, Name, Version)]
public sealed class Plugin : BasePlugin
{
	internal const string Guid = "fr0z3.if.autoplay";

	internal const string Name = "In Falsus Auto Play";

	internal const string Version = "1.0.0";

	internal static ManualLogSource Logs;

	public override void Load()
	{
		Logs = Log;
		Diagnostics.Load("InFalsusAutoPlay loading...");
		try
		{
			ConfigFile.Initialize();
			if (!global::InFalsusAutoPlay.Config.Enabled)
			{
				Diagnostics.Load("disabled by config (enabled=0); nothing installed");
				return;
			}
			TextHooks.Install();
			Diagnostics.Info(global::InFalsusAutoPlay.Config.Summary());
			Diagnostics.Info("config: " + global::InFalsusAutoPlay.Config.Path + " (re-read on entering a chart)");
			Offsets.Resolve();
			SettingsOffsets.Resolve();
			Diagnostics.Load(FieldResolver.Stats());
			Hooks.Install();
			PlayPrompt.Arm();
			Diagnostics.Load(MethodResolver.Stats());
			if (FieldResolver.AnyUnresolved)
			{
				Diagnostics.Warn($"{FieldResolver.Unresolved} field offsets did not resolve on this build; "
					+ "the features that need them stay disabled");
			}
		}
		catch (Exception e)
		{
			Diagnostics.Error("hook installation failed: " + Diagnostics.Describe(e));
		}
		AddComponent<AutoPlayBehaviour>();
	}

	public override bool Unload()
	{
		Diagnostics.Load("final — " + Report.Line());
		Hooks.Uninstall();
		return true;
	}
}
