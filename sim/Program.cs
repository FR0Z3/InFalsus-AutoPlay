using System;
using InFalsusAutoPlay;

/// <summary>
/// Offline harness for <see cref="PromptLogic"/>.  Drives the same sequences the game
/// produces - press, dialog shown, dialog dismissed, another press - on a fake clock, so
/// ordering bugs are caught without launching the game.
/// </summary>
internal static class Program
{
	private static int _failures;

	private static void Check(string name, bool ok, string detail = "")
	{
		if (!ok)
		{
			_failures++;
			Console.WriteLine($"FAIL {name}: {detail}");
			return;
		}
		Console.WriteLine($"ok   {name}");
	}

	/// <summary>Open the dialog the way the plugin does: Ask, then ShowResult(true).</summary>
	private static PromptAction Open(PromptLogic logic, long now)
	{
		PromptAction action = logic.Tick(now, modalShowing: false);
		if (action == PromptAction.Ask)
		{
			logic.ShowResult(shown: true, now);
		}
		return action;
	}

	private static void Main()
	{
		SingleClickAsks();
		InstantCloseAsksAgain();
		RealCloseCancels();
		CancelDoesNotBlockTheNextPress();
		DoublePressIsSwallowed();
		AnswersReplay();
		OpenFailureGivesUp();
		TimeoutDoesNotCancel();
		DrivingAndGuardsNeverDisagree();
		UnpromptedRetryIsManualAndGuarded();
		GuardSurvivesResultsAndRetryTransitions();
		ReplayTimeoutClearsApproval();
		ReplayTimeoutDoesNotFireWhileModalUp();
		GuardDecisionIsStableWithinOneRun();
		SettingsRowOwnershipRules();
		AssistRowTitleMatchingRules();
		DrivingReadsRunSnapshotInsideGameplay();
		StaleApprovalIsNotConsumedByUnpromptedEntry();
		CursorMotionDirectionAndSmoothness();
		CursorMotionFlickArcStaysInWindowAndRange();
		CursorMotionContinuityDenseChart();
		ResultHeaderLocalizationMapping();
		ResultBadgeAndScoreHelpers();

		Console.WriteLine(_failures == 0 ? "ALL PASS" : $"{_failures} FAILURE(S)");
		Environment.Exit(_failures == 0 ? 0 : 1);
	}

	private static void SingleClickAsks()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		bool consumed = logic.StartPressed(now);
		Check("single click consumed", consumed, "the press should be held back");
		PromptAction before = logic.Tick(now + 50, false);
		Check("no dialog before the delay", before == PromptAction.None, $"got {before}");
		PromptAction action = Open(logic, now + 250);
		Check("dialog asked", action == PromptAction.Ask, $"got {action}");
		Check("dialog open", logic.ModalOpen, "ModalOpen should be true");
	}

	/// <summary>The click that opened the dialog closes it a frame later.</summary>
	private static void InstantCloseAsksAgain()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		Open(logic, now + 250);
		PromptAction action = logic.Tick(now + 300, modalShowing: false);
		Check("instant close is not a cancel", action == PromptAction.None, $"got {action}");
		Check("still pending after instant close", logic.Pending, "Pending should still be true");

		action = Open(logic, now + 500);
		Check("asks again after instant close", action == PromptAction.Ask, $"got {action}");
	}

	private static void RealCloseCancels()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		Open(logic, now + 250);

		PromptAction action = logic.Tick(now + 2000, modalShowing: false);
		Check("first closed frame waits", action == PromptAction.None, $"got {action}");
		action = logic.Tick(now + 2200, modalShowing: false);
		Check("second closed frame cancels", action == PromptAction.Cancel, $"got {action}");
		Check("not pending after cancel", !logic.Pending, "Pending should be false");
	}

	private static void CancelDoesNotBlockTheNextPress()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		Open(logic, now + 250);
		logic.Tick(now + 2000, false);
		logic.Tick(now + 2200, false);

		// The next press comes right after the cancel.
		now += 2300;
		bool consumed = logic.StartPressed(now);
		Check("next press consumed after cancel", consumed, "the press should open a new question");
		PromptAction action = Open(logic, now + 250);
		Check("next press asks again", action == PromptAction.Ask, $"got {action}");
	}

	private static void DoublePressIsSwallowed()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		bool second = logic.StartPressed(now + 10);
		Check("second press swallowed", second, "should be consumed, not passed through");
		Check("one question only", logic.Pending, "Pending should be true");
		Check("no duplicate ask", logic.Tick(now + 5, false) == PromptAction.None, "should wait for the delay");
	}

	private static void AnswersReplay()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		Open(logic, now + 250);
		logic.Tick(now + 600, true);
		PromptAction auto = logic.Answer(true);
		Check("auto answer replays auto", auto == PromptAction.ReplayAuto, $"got {auto}");

		logic = new PromptLogic();
		logic.StartPressed(now);
		Open(logic, now + 250);
		PromptAction manual = logic.Answer(false);
		Check("manual answer replays manual", manual == PromptAction.ReplayManual, $"got {manual}");
	}

	private static void OpenFailureGivesUp()
	{
		PromptLogic logic = new PromptLogic();
		long now = 5000;
		logic.StartPressed(now);
		PromptAction action = PromptAction.None;
		for (int i = 0; i <= PromptLogic.MaxRetries; i++)
		{
			long attemptAt = now + PromptLogic.OpenDelayMs + i * PromptLogic.RetryIntervalMs;
			action = logic.Tick(attemptAt, false);
			if (action == PromptAction.Ask)
			{
				logic.ShowResult(shown: false, attemptAt);
			}
		}
		long giveUpAt = now + PromptLogic.OpenDelayMs + (PromptLogic.MaxRetries + 1) * PromptLogic.RetryIntervalMs;
		Check("keeps retrying until the retry budget is exhausted", action == PromptAction.Ask && logic.Pending,
			$"action={action} pending={logic.Pending}");
		action = logic.Tick(giveUpAt, false);
		Check("repeated open failures cancel without replay", action == PromptAction.Cancel && !logic.Pending,
			$"action={action} pending={logic.Pending}");
		Check("canceled request cannot be replayed by a later answer", logic.Answer(true) == PromptAction.None,
			"the canceled request should stay canceled");
		Check("a new press can ask after the failure", logic.StartPressed(giveUpAt + 1) &&
			Open(logic, giveUpAt + 1 + PromptLogic.OpenDelayMs) == PromptAction.Ask,
			"a fresh press should show a new question");
	}

	private static void TimeoutDoesNotCancel()
	{
		PromptLogic logic = new PromptLogic();
		long now = 1000;
		logic.StartPressed(now);
		Open(logic, now + 250);
		PromptAction action = PromptAction.None;
		for (long t = now + 500; t < now + PromptLogic.PromptTimeoutMs * 2; t += 500)
		{
			action = logic.Tick(t, modalShowing: true);
		}
		Check("visible dialog never cancels", action == PromptAction.None, $"got {action}");
		Check("still pending while visible", logic.Pending, "Pending should stay true");
	}

	private static bool DriveOk(PromptApproval approval, bool enabled = true, bool autoplay = true, bool faulted = false, bool protMissing = false)
		=> RunDecision.CanDrive(enabled, autoplay, faulted, protMissing, approval);

	private static void DrivingAndGuardsNeverDisagree()
	{
		foreach (PromptApproval a in new[] { PromptApproval.None, PromptApproval.Auto, PromptApproval.Manual })
		{
			bool drive = DriveOk(a);
			bool guard = RunDecision.ShouldDriveFrame(true, drive, false, false);
			Check($"driving implies guards (approval={a})", drive == guard, $"drive={drive} guard={guard}");
			if (a != PromptApproval.Auto)
				Check($"non-auto never drives (approval={a})", !drive, "should not drive");
		}
		Check("disabled master switch stops driving even with Auto approval", !DriveOk(PromptApproval.Auto, enabled: false));
		Check("autoplay=0 stops driving even with Auto approval", !DriveOk(PromptApproval.Auto, autoplay: false));
		Check("faulted stops driving even with Auto approval", !DriveOk(PromptApproval.Auto, faulted: true));
		Check("missing protection stops driving even with Auto approval", !DriveOk(PromptApproval.Auto, protMissing: true));
	}

	private static void UnpromptedRetryIsManualAndGuarded()
	{
		// 1. Player plays run #1 and chose Auto -> driving + guards on.
		var session = new RunSessionState();
		var guards = new RunGuardState();
		session.OnAnswer(true, 1000);
		guards.BeforeTransition("SongSelectScene", "GameScene");
		guards.BeginRun(DriveOk(session.Approval));
		Check("run 1 drives and guards", DriveOk(session.Approval) && guards.RunByMod, "expected driven run 1");

		// 2. Run #1 goes to ResultsScene; guards must stay on for score/reward commit.
		guards.BeforeTransition("GameScene", "ResultsScene");
		session.ResetApproval();
		Check("guards survive GameScene -> ResultsScene", guards.RunByMod, "results commit must stay guarded");

		// 3. Player hits Retry directly on ResultsScene (NO AutoPlay question): approval is None.
		guards.BeforeTransition("ResultsScene", "GameScene");
		bool drivingRun2 = DriveOk(session.Approval);
		guards.BeginRun(drivingRun2);
		Check("retry without prompt does NOT drive", !drivingRun2 && !session.RunManually, "must not autoplay unprompted retry");
		Check("retry without prompt has no guards (because it is manual)", !guards.RunByMod, "manual run is intentionally unguarded");
	}

	private static void GuardSurvivesResultsAndRetryTransitions()
	{
		var guards = new RunGuardState();
		guards.BeforeTransition("StorySongTransitionScene", "GameScene");
		guards.BeginRun(true);
		guards.BeforeTransition("GameScene", "ResultsScene");
		Check("results commit window still RunByMod", guards.RunByMod, "score/iota/currency must stay blocked on results");
		// show_results=1 leaves ResultsScene -> SongSelectScene: clear guard.
		guards.BeforeTransition("ResultsScene", "SongSelectScene");
		Check("leaving ResultsScene to SongSelect closes RunByMod", !guards.RunByMod, "guard should close after results");
		// show_results=0 skip GameScene -> SongSelectScene: closed immediately.
		guards.BeginRun(true);
		guards.BeforeTransition("GameScene", "SongSelectScene");
		Check("skip straight GameScene -> SongSelect closes RunByMod", !guards.RunByMod, "skip path closes guard");
		// Story exit GameScene -> TimelineScene must NOT close rewards window prematurely.
		guards.BeginRun(true);
		guards.BeforeTransition("GameScene", "TimelineScene");
		Check("GameScene -> TimelineScene keeps reward guard open until Story/SongSelect boundary", guards.RunByMod, "story rewards may commit after GameScene");

		// New auto run entering GameScene from Title/Hub directly without prompt:
		// BeforeTransition clears old state, so approval reset must happen on run end.
		guards.BeforeTransition("SongSelectScene", "GameScene");
		Check("entering GameScene never inherits previous run's guards", !guards.RunByMod && !guards.ChartRunActive, "must reset before BeginRun");
	}

	private static void ReplayTimeoutClearsApproval()
	{
		var s = new RunSessionState();
		s.OnAnswer(true, 1000);
		bool timedOut = s.CheckReplayTimeout(1000 + 30001, modalShowing: false, timeoutMs: 30000L);
		Check("replay timeout retracts approval", timedOut && s.Approval == PromptApproval.None && !DriveOk(s.Approval), "stale approval must not drive later runs");
	}

	private static void ReplayTimeoutDoesNotFireWhileModalUp()
	{
		var s = new RunSessionState();
		s.OnAnswer(true, 1000);
		// 40 seconds pass while game's own confirmation modal is up: never times out.
		for (long t = 2000; t < 40000; t += 500)
			s.CheckReplayTimeout(t, modalShowing: true, timeoutMs: 30000L);
		s.CheckReplayTimeout(40000, modalShowing: false, timeoutMs: 30000L);
		Check("modal hold keeps approval until transition", s.Approval == PromptApproval.Auto, "approval should survive game modal");
	}

	private static void GuardDecisionIsStableWithinOneRun()
	{
		var g = new RunGuardState();
		g.BeginRun(true);
		// Mid-run lnp pointer changes / config reloads must not flip guards off.
		g.ObserveChartAgain();
		g.ObserveChartAgain();
		Check("re-observe keeps RunByMod true for the run", g.RunByMod && g.ChartRunActive, "guard flipped mid-run");
	}

	private static void SettingsRowOwnershipRules()
	{
		Check("TitleSceneV2 never gets independent row", !SettingsRowLogic.ShouldOwnIndependentRow(true, true, "TitleSceneV2"));
		Check("HubScene gets independent row when enabled", SettingsRowLogic.ShouldOwnIndependentRow(true, true, "HubScene"));
		Check("settings_row=0 disables independent row", !SettingsRowLogic.ShouldOwnIndependentRow(true, false, "HubScene"));
		Check("enabled=0 disables independent row", !SettingsRowLogic.ShouldOwnIndependentRow(false, true, "HubScene"));
	}

	private static void AssistRowTitleMatchingRules()
	{
		Check("matches key 1400 Id decoration", SettingsRowLogic.IsAssistRowTitle("#01400", "自动演奏（辅助模式）", "辅助模式"));
		Check("matches key 1400 Prefix/Full decoration", SettingsRowLogic.IsAssistRowTitle("#01400 AssistMode", "自动演奏（辅助模式）", "辅助模式"));
		Check("rejects key 1401 decoration", !SettingsRowLogic.IsAssistRowTitle("#01401", "自动演奏（辅助模式）", "辅助模式"));
		Check("rejects unrelated English row", !SettingsRowLogic.IsAssistRowTitle("Mirror Mode", "自动演奏（辅助模式）", "Assist Mode"));
		Check("rejects null/empty title", !SettingsRowLogic.IsAssistRowTitle(null, "自动演奏", "辅助模式"));
	}


	private static void DrivingReadsRunSnapshotInsideGameplay()
	{
		// Snapshot true: drives only in GameScene and while not faulted / missing protection.
		Check("snapshot true + in GameScene -> drives", RunDecision.ShouldDriveFrame(true, true, false, false));
		Check("snapshot true + outside GameScene -> does not drive", !RunDecision.ShouldDriveFrame(false, true, false, false));
		Check("snapshot true + faulted -> does not drive", !RunDecision.ShouldDriveFrame(true, true, true, false));
		Check("snapshot true + missing protection -> does not drive", !RunDecision.ShouldDriveFrame(true, true, false, true));
		// Snapshot false: never drives in GameScene (unprompted retry / manual).
		Check("snapshot false + in GameScene -> never drives", !RunDecision.ShouldDriveFrame(true, false, false, false));

		// Full cycle with snapshot: run 1 auto, run 2 unprompted retry.
		var session = new RunSessionState();
		var guards = new RunGuardState();
		session.OnAnswer(true, 1000);
		session.OnSceneConfirmed();
		guards.BeforeTransition("SongSelectScene", "GameScene");
		guards.BeginRun(RunDecision.CanDrive(true, true, false, false, session.Approval));
		Check("cycle run1 drives with guard", guards.RunByMod && RunDecision.ShouldDriveFrame(true, guards.RunByMod, false, false));
		guards.BeforeTransition("GameScene", "ResultsScene");
		Check("on ResultsScene RunByMod stays for rewards but driving stops", guards.RunByMod && !RunDecision.ShouldDriveFrame(false, guards.RunByMod, false, false));
		session.ResetApproval();
		guards.BeforeTransition("ResultsScene", "GameScene");
		guards.BeginRun(RunDecision.CanDrive(true, true, false, false, session.Approval));
		Check("cycle run2 (retry) neither drives nor sets guard", !guards.RunByMod && !RunDecision.ShouldDriveFrame(true, guards.RunByMod, false, false));
	}

	private static void StaleApprovalIsNotConsumedByUnpromptedEntry()
	{
		// Mirror PlayPrompt.ConsumeApprovalForSceneEntry rules on RunSessionState:
		// if AwaitingScene is false, approval must be reset.
		var session = new RunSessionState();
		session.OnAnswer(true, 1000);
		session.OnSceneConfirmed(); // finished awaiting; if run ended without RunFinished:
		if (session.AwaitingScene) session.OnSceneConfirmed(); else session.ResetApproval();
		Check("stale non-awaiting approval is dropped before GameScene entry", session.Approval == PromptApproval.None);
	}


	private static void CursorMotionDirectionAndSmoothness()
	{
		Check("flag 0x400 -> right flick (+1)", CursorMotion.FlickDirection(0x400, 0.3f) == 1);
		Check("flag 0x1000 -> left flick (-1)", CursorMotion.FlickDirection(0x1000, 0.7f) == -1);
		Check("unflagged flick falls back to away from centre", CursorMotion.FlickDirection(0, 0.8f) == 1 && CursorMotion.FlickDirection(0, 0.2f) == -1);
	}

	private static void CursorMotionFlickArcStaysInWindowAndRange()
	{
		// CursorMotion uses BarGeometry only for Type==5 bars (activeBar checks EndMs-StartMs > 40 && activeBar=);
		// verify pure flick trajectory with a lightweight reflection-free fake chart not touching Unity (ChartNote is a pure struct).
		var motion = new CursorMotion();
		// Build notes array with a right flick at 1000ms (StartX=0.3 -> basePos=0.3) and left flick at 2000ms (StartX=0.7).
		var notes = new ChartNote[2];
		notes[0] = new ChartNote(1000, 1000, 0, 0, 4, 4, 0.3f, 0.3f, 0.2f, 0.2f, 0x400, 1);
		notes[1] = new ChartNote(2000, 2000, 0, 0, 4, 4, 0.7f, 0.7f, 0.2f, 0.2f, 0x1000, 2);
		// Chart constructor is non-public? Use default Chart and set Notes via reflection to stay pure (Chart is pure C# except Publish).
		ChartNote[] chartNotes = notes;
		// Advance lead-in from t=920 to t=1000 (16ms steps)
		float maxJump = 0f;
		float prev = motion.CurrentPos;
		for (double t = 920; t < 1000; t += 16.0)
		{
			float x = motion.AdvanceNotes(chartNotes, t, 16.0, out bool fl);
			if (x < 0f || x > 1f) Check("position stays in [0,1] during lead-in", false, $"x={x}");
			if (fl) Check("should not be flicking during pre-lead", false, $"t={t}");
			maxJump = Math.Max(maxJump, Math.Abs(x - prev));
			prev = x;
		}
		// Stroke window t=1000..1032: check position moves positive (right) and peak > 0.3
		float peakRight = prev;
		for (double t = 1000; t <= 1032; t += 8.0)
		{
			float x = motion.AdvanceNotes(chartNotes, t, 8.0, out bool fl);
			if (x > peakRight) peakRight = x;
		}
		Check("right flick moves cursor rightward past start pos", peakRight > 0.38f && peakRight <= 1.0f, $"peakRight={peakRight}");
		// Left flick lead-in and stroke
		for (double t = 1910; t < 2000; t += 10.0) motion.AdvanceNotes(chartNotes, t, 10.0, out _);
		float peakLeft = 1f;
		float preStrokePos = 0.7f;
		// sample just before stroke
		preStrokePos = motion.AdvanceNotes(chartNotes, 2000, 1.0, out _);
		for (double t = 2008; t <= 1032 + 1000; t += 8.0)
		{
			float x = motion.AdvanceNotes(chartNotes, t, 8.0, out _);
			if (x < peakLeft) peakLeft = x;
		}
		Check("left flick moves cursor leftward below start pos", peakLeft < 0.62f && peakLeft >= 0f, $"peakLeft={peakLeft}");
	}


	private static void CursorMotionContinuityDenseChart()
	{
		// Dense realistic sequence: field bar -> left flick -> right flick -> bar -> right flick -> left flick (150ms spacing)
		var notes = new[]
		{
			new ChartNote(1000, 1600, 0, 0, 5, 4, 0.2f, 0.4f, 0.2f, 0.2f, 0, 1),   // field bar 0.2 -> 0.4
			new ChartNote(1700, 1700, 0, 0, 4, 4, 0.45f, 0.45f, 0.2f, 0.2f, 0x400, 2), // right flick at 0.45
			new ChartNote(1880, 1880, 0, 0, 4, 4, 0.70f, 0.70f, 0.2f, 0.2f, 0x1000, 3), // left flick at 0.70 (flick left!)
			new ChartNote(2100, 2500, 0, 0, 5, 4, 0.6f, 0.25f, 0.2f, 0.2f, 0, 4),  // field bar 0.6 -> 0.25
			new ChartNote(2650, 2650, 0, 0, 4, 4, 0.3f, 0.3f, 0.2f, 0.2f, 0x400, 5),   // right flick
			new ChartNote(2800, 2800, 0, 0, 4, 4, 0.5f, 0.5f, 0.2f, 0.2f, 0x1000, 6),  // left flick
		};
		float prev = CursorMotion.Evaluate(notes, 900, out _);
		float maxStepPer8ms = 0f;
		int discontinuities = 0;
		for (double t = 900; t <= 3100; t += 8.0)
		{
			float x = CursorMotion.Evaluate(notes, t, out _);
			if (x < 0f || x > 1f) Check("dense chart x in [0,1]", false, $"t={t} x={x}");
			float step = Math.Abs(x - prev);
			if (step > maxStepPer8ms) maxStepPer8ms = step;
			// A flick stroke (30ms, 0.12 distance) peak step per 8ms is at most ~0.07; flag any jump > 0.09 per 8ms.
			if (step > 0.09f) discontinuities++;
			prev = x;
		}
		Check("dense chart has no positional jumps across segment boundaries", discontinuities == 0, $"discontinuities={discontinuities} maxStep={maxStepPer8ms:F4}");
		// Verify flick at 0.45 right flag actually sweeps right (to >0.50) and flick at 0.70 left flag sweeps left (to <0.64).
		Check("right flick at 0.45 sweeps right", CursorMotion.Evaluate(notes, 1728, out _) > 0.50f);
		Check("left flick at 0.70 sweeps left", CursorMotion.Evaluate(notes, 1908, out _) < 0.65f);
	}


	private static void ResultHeaderLocalizationMapping()
	{
		Check("key 313 is results title key", ResultHeaderText.KeyResultsTitle == 313);
		Check("English -> AUTOPLAY RESULT", ResultHeaderText.ForLocalization(1) == "AUTOPLAY RESULT");
		Check("ChineseTC (4) -> 自動演奏結果", ResultHeaderText.ForLocalization(4) == "自動演奏結果");
		Check("ChineseSC (5) -> 自动演奏结果", ResultHeaderText.ForLocalization(5) == "自动演奏结果");
		Check("Unset/other fallback -> 自动演奏结果", ResultHeaderText.ForLocalization(0) == "自动演奏结果" && ResultHeaderText.ForLocalization(2) == "自动演奏结果");
		Check("繁简文本不混用", ResultHeaderText.ForLocalization(4) != ResultHeaderText.ForLocalization(5));
		Check("458 English -> SCORE newline (REF-ONLY)", ResultHeaderText.ScoreLabelForLocalization(1) == "SCORE\n(REF-ONLY)");
		Check("458 ChineseTC -> 得分(僅參考)", ResultHeaderText.ScoreLabelForLocalization(4) == "得分(僅參考)");
		Check("458 ChineseSC -> 得分(仅参考)", ResultHeaderText.ScoreLabelForLocalization(5) == "得分(仅参考)");
	}


	private static void ResultBadgeAndScoreHelpers()
	{
		Check("badge key 301 label", ResultHeaderText.TryGetBadgeLabel(301, out string b1) && b1 == "AUTO-CLEAR");
		Check("badge key 302 label", ResultHeaderText.TryGetBadgeLabel(302, out string b2) && b2 == "AUTO-FULLCOMBO");
		Check("badge key 303 label", ResultHeaderText.TryGetBadgeLabel(303, out string b3) && b3 == "AUTO-PERFECT");
		Check("non-badge key not matched", !ResultHeaderText.TryGetBadgeLabel(458, out _));
		Check("main score 043'832'700 matched", ResultHeaderText.LooksLikeMainScore("043'832'700"));
		Check("main score 1,692,000 matched", ResultHeaderText.LooksLikeMainScore("1,692,000"));
		Check("rich-text wrapped score matched", ResultHeaderText.LooksLikeMainScore(ResultHeaderText.StripRichText("<color=#fff>100'001'862</color>")));
		Check("unsplit 6-digit integer NOT matched", !ResultHeaderText.LooksLikeMainScore("166193"));
		Check("small count 748 NOT matched as main score", !ResultHeaderText.LooksLikeMainScore("748"));
		Check("5-digit number NOT matched as main score", !ResultHeaderText.LooksLikeMainScore("12345"));
		Check("non-numeric / label text NOT matched", !ResultHeaderText.LooksLikeMainScore("AUTO-PLAY-ED") && !ResultHeaderText.LooksLikeMainScore("EXACT"));
	}

}
