namespace InFalsusAutoPlay;

/// <summary>
/// What a run played by this mod must not leave behind.
///
/// The mod exists to preview charts. A result it produced was not earned by the player,
/// so it must not enter the save file and must not unlock a gameplay achievement. Both
/// are enforced at the point where they are committed, not by hiding the UI:
///
///   GameResultsV4.TryUpdate   - the only writer of highscores and history
///   SteamUserStats.SetAchievement / StoreStats - the layer every achievement goes through
///
/// The window is "a chart this mod is playing is running, plus the results screen that
/// follows it". Achievements driven by login or story progress happen outside that
/// window and are therefore untouched.
/// </summary>
internal static class Guards
{
	private static readonly RunGuardState State = new RunGuardState();

	/// <summary>
	/// True while a mod-played run may still commit something: set once when the chart
	/// starts and held fixed for the whole run, cleared at safe scene boundaries.
	/// </summary>
	internal static bool RunByMod => State.RunByMod;

	/// <summary>True while a run started in GameScene is still active (not yet at a boundary).</summary>
	internal static bool ChartRunActive => State.ChartRunActive;

	internal static void BeginRun(bool byMod)
	{
		State.BeginRun(byMod);
		// Snapshot the decision for the whole run. PlayPrompt's approval and the
		// manual flag are not re-read after this point.
		JudgementGuard.SetActive(byMod && !Config.MissGuard);
		if (byMod)
		{
			Diagnostics.Info("this run is being PLAYED by the mod, results and iota won't be saved, no achievements will be unlocked");
		}
		else
		{
			// Manual or unapproved run: driving is also off (see RunDecision.CanDrive).
			Diagnostics.Info("guards off: this run is NOT being played by the mod, nothing is blocked");
		}
	}

	/// <summary>
	/// Called when a chart is observed while a run is already in flight (e.g. a second
	/// lnp pointer during the same run). Keeps the original guard decision intact.
	/// </summary>
	internal static void KeepCurrentRun()
	{
		State.ObserveChartAgain();
		JudgementGuard.SetActive(RunByMod && !Config.MissGuard);
	}

	/// <summary>
	/// Apply scene transition to the guard window BEFORE ResultsSkip checks RunByMod.
	/// (If ResultsSkip redirects GameScene->ResultsScene to SongSelectScene, Redirects
	/// itself calls EndRun; non-GameScene boundaries are closed right here.)
	/// </summary>
	internal static void OnSceneTransition(string from, string to)
	{
		State.BeforeTransition(from, to);
		JudgementGuard.SetActive(RunByMod && !Config.MissGuard);
	}

	internal static void EndRun()
	{
		State.EndRun();
		JudgementGuard.SetActive(false);
	}
}
