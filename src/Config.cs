using System.IO;
using BepInEx;

namespace InFalsusAutoPlay;

internal static class Config
{
	internal const bool AutoplayDefault = true;

	/// <summary>
	/// Whether the results screen is shown after a run played by this mod.
	///
	/// A run played by this mod never reaches the save file and never unlocks a gameplay
	/// achievement - those are blocked unconditionally (see <see cref="Guards"/>).  The only
	/// remaining choice is whether the player gets to see the results screen afterwards.
	///
	/// Historically this was <c>noscore</c>, whose sense was inverted (1 meant "do not save").
	/// <c>noscore</c> is still read as a legacy alias so existing configs keep working.
	/// </summary>
	internal static bool ShowResults = false;

	internal const bool ShowResultsDefault = false;

	internal static bool Autoplay = true;

	/// <summary>Master switch.  False means the mod installs nothing and has no effect.</summary>
	internal static bool Enabled = true;

	internal const bool EnabledDefault = true;

	/// <summary>
	/// MelonLoader kept this in <c>UserData</c>; the BepInEx equivalent is the config
	/// directory, so an existing <c>InFalsusAutoPlay.cfg</c> just has to be moved there.
	/// </summary>
	internal static readonly string Path = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "InFalsusAutoPlay.cfg");

	/// <summary>
	/// Where the MelonLoader build used to keep the same file.  Kept only so that an
	/// unmigrated config can be pointed out instead of silently replaced by defaults.
	/// </summary>
	internal static readonly string LegacyPath = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "UserData", "InFalsusAutoPlay.cfg");

	internal static readonly bool DryRun = false;

	internal static readonly bool PerNoteLog = false;

	internal const bool Floors = true;

	internal const bool Sky = true;

	internal const bool HideCursor = true;

	/// <summary>
	/// Whether the mod takes over the settings row it borrows.  The row is the game's own
	/// ``assistMode`` setting, so taking it over also freezes that setting.  Turning this
	/// off leaves the settings panel completely untouched - <see cref="Autoplay"/> is then
	/// driven by the config file alone, which is enough for recording a chart demo.
	/// Read from ``settings_row``, defaulting to on so existing behaviour is unchanged.
	/// </summary>
	internal static bool SettingsRow = true;

	internal const bool SettingsRowDefault = true;

	/// <summary>Show the small "AUTOPLAY" label inside GameScene while the mod drives a run.</summary>
	internal static bool Watermark = true;

	internal const bool WatermarkDefault = true;



	/// <summary>
	/// The judgement guard.  The key is named the other way round from what it does, so
	/// the sense is spelled out here:
	///
	///   0 = intercept   any judgement that is not a critical EXACT is rewritten to BREAK
	///   1 = keep        judgements are left exactly as the game scored them
	///
	/// A critical EXACT is what a hit in the centre of the window produces; the game also
	/// grades EXACT Early/Late, which are inside the window but not critical.  Those are
	/// what the guard turns into BREAK.  A run that is EXACT everywhere, critical or not,
	/// is not touched, so a flawless preview can still end in a Full Combo.
	/// Only a run the mod played is guarded: a manual run is never intercepted.
	/// Read from ``missguard``.
	/// </summary>
	internal static bool MissGuard = false;

	internal const bool MissGuardDefault = false;
	/// <summary>
	/// Per-run and per-scene summaries: the cost line, the verdict tally, the scene
	/// transitions and the AutoPlay question.  These repeat every run, so they are off
	/// by default and an ordinary log stays short.
	/// Read from ``log_detailed``.
	/// </summary>
	internal static bool LogDetailed = false;

	internal const bool LogDetailedDefault = false;

	/// <summary>
	/// Per-widget dumps and the one-shot probes: the borrowed row's sync, the string-key
	/// lookups, the font fix, and the results / settings / chart probes.  Noisy on
	/// purpose - turn it on when something on a screen looks wrong.
	/// Read from ``debug_verbose``.
	/// </summary>
	internal const bool DebugVerbose = false;
	/// <summary>
	/// Experimental: clone the settings row instead of borrowing the game's assist row,
	/// so autoplay stops turning assist mode on.  Round zero of that work only clones
	/// the row and logs what it contains - it does not place or register anything.
	/// Off by default; read from ``separate_row``.
	/// </summary>
	internal const bool SeparateRow = false;

	internal const double PressLeadMs = 8.0;

	internal const double TapHoldMs = 50.0;

	internal const double HoldSlackMs = 40.0;

	/// <summary>Master switch for the built-in copy below.  Off means every key is left
	/// exactly as the game produced it, which is the escape hatch if a replacement ever
	/// breaks a screen.
	/// </summary>
	internal static bool TextOverrides = true;

	internal const bool TextOverridesDefault = true;
	/// <summary>Replacement copy for a handful of the game's own assist-mode keys.  Empty
	/// means "leave that key exactly as the game produced it" - the overrides are opt-in
	/// so they cannot fight a separate localization overlay for the same keys.</summary>
	internal static string TextDisabledLabel;
	/// <summary>
	/// Write the chart this mod loaded to a CSV next to the plugin.  Diagnostic only: it
	/// exists so the note grid can be inspected offline (do charts contain patterns that
	/// cannot be hit EXACT?).
	/// </summary>
	internal const bool ChartDump = false;
	internal const float ReportSeconds = 10f;

	internal static string Summary()
	{
		return $"enabled={(Enabled ? "on" : "off")} autoplay={(Autoplay ? "on" : "off")} showresults={(ShowResults ? "on" : "off")} settingsrow={(SettingsRow ? "on" : "off")} missguard={(MissGuard ? "on" : "off")} presslead={8.0:F0}ms taphold={50.0:F0}ms holdslack={40.0:F0}ms";
	}
}
