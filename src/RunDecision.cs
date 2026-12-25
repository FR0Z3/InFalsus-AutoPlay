namespace InFalsusAutoPlay;

/// <summary>What the player explicitly chose in the entry question for the current run.</summary>
internal enum PromptApproval
{
	/// <summary>No question answered for this run (or already left the run).</summary>
	None = 0,

	/// <summary>The player chose automatic play.</summary>
	Auto = 1,

	/// <summary>The player chose manual play ("cancel" button in the entry question).</summary>
	Manual = 2
}

/// <summary>
/// Pure decision rules shared by gameplay driving and save/achievement guards.
/// </summary>
internal static class RunDecision
{
	internal static bool CanDrive(bool enabled, bool configAutoplay, bool faulted, bool protectionMissing, PromptApproval approval)
	{
		return enabled && configAutoplay && !faulted && !protectionMissing && approval == PromptApproval.Auto;
	}

	/// <summary>
	/// Per-frame gameplay driving gate. Driving is allowed ONLY inside GameScene and
	/// ONLY when the current run's committed snapshot says it is a mod-played run.
	/// The guard window (RunByMod) is the SAME snapshot, so inside GameScene
	/// "mod is driving" and "guards active" are identical by construction.
	/// </summary>
	internal static bool ShouldDriveFrame(bool inGameplayScene, bool currentRunByMod, bool faulted, bool protectionMissing)
	{
		return inGameplayScene && currentRunByMod && !faulted && !protectionMissing;
	}
}

/// <summary>
/// Approval + replay-wait state for the entry question. Pure C# so the offline harness
/// can exercise the exact state transitions used by PlayPrompt.
/// </summary>
internal sealed class RunSessionState
{
	internal PromptApproval Approval { get; private set; } = PromptApproval.None;

	internal bool AwaitingScene { get; private set; }

	private long _replayedAtMs;

	internal bool PromptAnswered => Approval != PromptApproval.None;

	internal bool RunManually => Approval == PromptApproval.Manual;

	internal void OnAnswer(bool automatic, long nowMs)
	{
		Approval = automatic ? PromptApproval.Auto : PromptApproval.Manual;
		AwaitingScene = true;
		_replayedAtMs = nowMs;
	}

	internal void OnSceneConfirmed()
	{
		AwaitingScene = false;
	}

	internal void ResetApproval()
	{
		Approval = PromptApproval.None;
		AwaitingScene = false;
	}

	internal bool CheckReplayTimeout(long nowMs, bool modalShowing, long timeoutMs)
	{
		if (!AwaitingScene) return false;
		if (modalShowing)
		{
			_replayedAtMs = nowMs;
			return false;
		}
		if (nowMs - _replayedAtMs < timeoutMs) return false;
		Approval = PromptApproval.None;
		AwaitingScene = false;
		return true;
	}
}

/// <summary>
/// Guard-window state machine. Pure C# so offline tests cover multi-transition runs.
/// `RunByMod` is the single per-run snapshot used by BOTH rewards/score guards and
/// (while inside GameScene) gameplay driving.
/// </summary>
internal sealed class RunGuardState
{
	internal bool RunByMod { get; private set; }

	/// <summary>True from BeginRun until EndRun (no mid-run re-evaluation).</summary>
	internal bool ChartRunActive { get; private set; }

	internal void BeginRun(bool byMod)
	{
		RunByMod = byMod;
		ChartRunActive = true;
	}

	internal void ObserveChartAgain()
	{
		// Re-observing inside an active run never flips RunByMod.
	}

	internal void EndRun()
	{
		RunByMod = false;
		ChartRunActive = false;
	}

	/// <summary>
	/// Apply a scene transition (unloadName -> loadName) BEFORE ResultsSkip runs.
	/// </summary>
	internal void BeforeTransition(string from, string to)
	{
		if (to == "GameScene")
		{
			// Clear any previous run's snapshot BEFORE the new chart is observed in GameScene.
			// Driving stays false until Song.Observe calls BeginRun for the new chart.
			EndRun();
			return;
		}
		if (from == "ResultsScene" || to == "SongSelectScene")
		{
			EndRun();
			return;
		}
		if (from == "GameScene")
		{
			// Keep RunByMod alive while heading into results / story reward screens;
			// driving is already blocked by inGameplayScene == false.
			return;
		}
		// Menu-to-menu transition: no chart should be running; close any leftover window.
		if (ChartRunActive) EndRun();
	}
}
