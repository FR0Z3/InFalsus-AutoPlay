#define DEBUG
using System;
using System.Runtime.InteropServices;
using ifapp.Game.Scenes;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.Startup;

namespace InFalsusAutoPlay;

internal static class Hooks
{
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Native signature of the gameplay tick.  Everything the mod plays is driven from it:
	/// pressing notes from here lands in the same frame the game judges them.
	/// </summary>
	private delegate void OzFn(IntPtr self, double time, IntPtr queue, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// LogicalNotePlayer._hb: the per-note entry the game uses when a press is consumed.
	/// Hook here to learn the chart as it is handed to the note player.
	/// </summary>
	private delegate void HbFn(IntPtr lnp, double chartTime, double trackTime, double unitsPerSecond, IntPtr laneLists, double window);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// The safe-area timer tick.  It carries the "inside the window" flag the sky
	/// judgement needs, which is why it is hooked separately from the gameplay tick.
	/// </summary>
	private delegate void OzTimerFn(IntPtr self, double delta, byte inWindow, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// CoreScene._bj *builds* the scene-transition coroutine; it does not run it.  The
	/// caller is expected to hand the result to StartCoroutine.
	/// </summary>
	private delegate IntPtr TransitionFn(IntPtr self, int flags, IntPtr unloadName, IntPtr loadName, IntPtr onUnload, IntPtr onLoaded, IntPtr onLoadedSecond, IntPtr onReady);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// The settings page being shown.  This is where the row the mod borrows is picked up.
	/// </summary>
	private delegate void ShowFn(IntPtr self, IntPtr flags);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Value-changed callback of the borrowed row.
	/// </summary>
	private delegate void BarValueChangedFn(IntPtr self, IntPtr bar, int index);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Sky judgement.  Returns whether the note was consumed and writes the grade through
	/// outGrade - the only place the sky path can be observed without guessing.
	/// </summary>
	private delegate byte NzFn(IntPtr self, IntPtr noteDict, IntPtr note, byte cursorOnNote, IntPtr outGrade, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Track.Update / Track.OnEnable - the per-lane plumbing behind the floor notes.
	/// </summary>
	private delegate void TrackFn(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Settings panel Awake: the first chance to look at the row we borrow.
	/// </summary>
	private delegate void AwakeFn(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// GameResultsV4.TryUpdate - the only method that writes a result into the save's
	/// highscores and history.
	/// </summary>
	private delegate int TryUpdateFn(IntPtr self, IntPtr songInfo, IntPtr newResult, IntPtr existingScore, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Steam achievement commit.  Every achievement the game unlocks goes through it.
	/// </summary>
	/// <summary>IL2CPP bool is one byte; a bool delegate would marshal four.</summary>
	private delegate byte SetAchievementFn(IntPtr name, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// Steam stats upload.  Blocking it keeps a suppressed achievement from being flushed.
	/// </summary>
	private delegate byte StoreStatsFn(IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	/// <summary>
	/// The start buttons (SongSelectScene._zm / ._Zm, StorySongTransitionScene._IO).
	/// </summary>
	private delegate void ButtonFn(IntPtr self);
	/// <summary>SongSelectScene._sN: the game's own "is this press a start?" answer.</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate byte BoolFn(IntPtr self);
	/// <summary>IotaInventory.Add: where the run's iota ("particle") reward lands.</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void IotaAddFn(IntPtr self, IntPtr instance, IntPtr methodInfo);
	/// <summary>ArcadeModeSaveStateV2.AddArcadeModeCurrency: the arcade/dive-record currency reward.</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void ArcadeCurrencyFn(IntPtr self, ushort amount, IntPtr methodInfo);
	/// <summary>DataAccess._YAb(bool): the assist mode setter behind the settings row.</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void AssistSetFn(IntPtr self, byte value, IntPtr methodInfo);
	/// <summary>LayerCanvasSettingsSegmentedSelector._rPA(bool enabled, _Cg state).</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void SegmentedStateFn(IntPtr self, byte enabled, int state);
	/// <summary>LayerCanvasSettingsGameplayPanel._ElA(group, enabled, flag, tooltipKey).</summary>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void HiliteFn(IntPtr self, IntPtr group, byte enabled, int flag, int key);

	/// <summary>
	/// RVA fallbacks.  Used only when the by-name lookup fails; they come from a dump of the
	/// shipped build, so a game update can move them and the resolver warns when it does.
	/// </summary>
	private const long RvaOz = 6243872L;

	private static IDetour _oz;

	private static OzFn _ozTramp;

	private const long RvaHb = 5438592L;

	private static IDetour _hb;

	private static HbFn _hbTramp;

	private const long RvaOzTimer = 6258144L;

	private static IDetour _ozTimer;

	private static OzTimerFn _ozTimerTramp;

	private const long RvaCoreTransition = 7224288L;

	private static IDetour _transition;

	private static TransitionFn _transitionTramp;

	private const long RvaSettingsShow = 7073888L;

	private const long RvaBarValueChanged = 7079440L;

	private static IDetour _settingsShow;

	private static ShowFn _settingsShowTramp;

	private static IDetour _settingsRebuild;

	private static AwakeFn _settingsRebuildTramp;

	private static IDetour _barValueChanged;

	private static BarValueChangedFn _barValueChangedTramp;

	private const long RvaNz = 6257296L;

	private static IDetour _nz;

	private static NzFn _nzTramp;

	private const long RvaTrackOnEnable = 6745024L;

	private const long RvaTrackUpdate = 6745040L;

	private static IDetour _trackOnEnable;

	private static TrackFn _trackOnEnableTramp;

	private static IDetour _trackUpdate;

	private static TrackFn _trackUpdateTramp;

	internal static long SkyJudgements;

	internal static long TrackEnables;

	private const long RvaSettingsAwake = 7067392L;

	private static IDetour _settingsAwake;

	private static AwakeFn _settingsAwakeTramp;

	private static readonly OzFn OzDetourRef = OzDetour;

	private static readonly HbFn HbDetourRef = HbDetour;

	private static readonly OzTimerFn OzTimerDetourRef = OzTimerDetour;

	private static readonly TransitionFn SceneTransitionDetourRef = SceneTransitionDetour;

	private static readonly ShowFn SettingsShowDetourRef = SettingsShowDetour;

	private static readonly BarValueChangedFn BarValueChangedDetourRef = BarValueChangedDetour;

	private static readonly NzFn NzDetourRef = NzDetour;

	private static readonly TrackFn TrackOnEnableDetourRef = TrackOnEnableDetour;

	private static readonly TrackFn TrackUpdateDetourRef = TrackUpdateDetour;

	private static readonly AwakeFn SettingsAwakeDetourRef = SettingsAwakeDetour;

	private static readonly AwakeFn SettingsRebuildDetourRef = SettingsRebuildDetour;

	private static readonly TryUpdateFn TryUpdateDetourRef = TryUpdateDetour;

	private static readonly SetAchievementFn SetAchievementDetourRef = SetAchievementDetour;

	private static readonly StoreStatsFn StoreStatsDetourRef = StoreStatsDetour;

	private static IDetour _tryUpdate;

	private static TryUpdateFn _tryUpdateTramp;

	private static IDetour _setAchievement;

	private static SetAchievementFn _setAchievementTramp;

	private static IDetour _storeStats;

	private static StoreStatsFn _storeStatsTramp;

	private static readonly ButtonFn SongStartDetourRef = SongStartDetour;

	private static readonly ButtonFn SongStartBDetourRef = SongStartBDetour;

	private static readonly ButtonFn StoryStartDetourRef = StoryStartDetour;

	private static IDetour _songStart;

	private static ButtonFn _songStartTramp;
	private static BoolFn _canStart;

	private static IDetour _songStartB;

	private static ButtonFn _songStartBTramp;

	private static IDetour _storyStart;

	private static ButtonFn _storyStartTramp;

	private static readonly IotaAddFn IotaAddDetourRef = IotaAddDetour;

	private static IDetour _iotaAdd;

	private static IotaAddFn _iotaAddTramp;
	private static readonly ArcadeCurrencyFn ArcadeCurrencyDetourRef = ArcadeCurrencyDetour;

	private static IDetour _arcadeCurrency;

	private static ArcadeCurrencyFn _arcadeCurrencyTramp;
	private static readonly AssistSetFn AssistSetDetourRef = AssistSetDetour;

	private static IDetour _assistSet;

	private static AssistSetFn _assistSetTramp;
	private static readonly SegmentedStateFn SegmentedStateDetourRef = SegmentedStateDetour;

	private static IDetour _segmentedState;

	private static SegmentedStateFn _segmentedStateTramp;
	private static readonly HiliteFn HiliteDetourRef = HiliteDetour;

	private static IDetour _hilite;

	private static HiliteFn _hiliteTramp;

	internal static bool Faulted { get; private set; }

	private static string _lastTransitionTarget;

	/// <summary>
	/// The real currently loaded game scene name. Prefer the loaded Unity scene table
	/// over the transition target recorded by CoreScene._lF, because _lF records the
	/// destination at coroutine construction time (and ResultsSkip can still rewrite
	/// the destination afterwards).
	/// </summary>
	internal static string CurrentScene
	{
		get
		{
			string loaded = LoadedGameSceneName();
			return string.IsNullOrEmpty(loaded) ? _lastTransitionTarget : loaded;
		}
	}

	private static readonly string[] KnownScenes =
	{
		"TitleSceneV2", "HubScene", "SongSelectScene", "DiveRecordsScene",
		"ResultsScene", "GameScene", "StoryScene", "StorySongTransitionScene",
		"TimelineScene", "RecipeScene", "PackSelectScene", "StartUpSceneV2", "StartUpScene"
	};

	private static string LoadedGameSceneName()
	{
		try
		{
			string other = null;
			int count = UnityEngine.SceneManagement.SceneManager.sceneCount;
			for (int i = 0; i < count; i++)
			{
				UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
				if (!s.IsValid() || !s.isLoaded) continue;
				string n = s.name;
				if (string.IsNullOrEmpty(n)) continue;
				for (int k = 0; k < KnownScenes.Length; k++)
				{
					if (n == KnownScenes[k]) return n;
				}
				// Skip additive LayerCanvas asset scenes (their names look like hashes).
				_ = other;
			}
			return other;
		}
		catch
		{
			return null;
		}
	}

	internal static int Faults { get; private set; }
	/// <summary>
	/// True when a hook that keeps a result out of the save file could not be installed
	/// (score, achievement or iota).  Autoplay is disabled while it is set: driving a
	/// chart whose result might still be recorded is worse than not driving it.
	/// </summary>
	internal static bool ProtectionMissing { get; private set; }

	/// <summary>
	/// Whether the mod should drive this run.  A manual run is one the player earns, so the
	/// manual choice is part of this and every guard keys off it.
	/// </summary>
	internal static bool Writing
	{
		get
		{
			// In-flight gate: reads the SAME per-run snapshot (Guards.RunByMod) that
			// score/achievement/currency guards read, plus GameScene and live health checks.
			// Initial snapshot is computed once per run in Song.Observe via RunApprovalAllowed.
			return Config.Enabled && Config.Autoplay
				&& RunDecision.ShouldDriveFrame(IsGameplayScene(), Guards.RunByMod, Faulted, ProtectionMissing);
		}
	}

	/// <summary>
	/// Pre-run permission check used ONLY once by Song.Observe to latch this run's
	/// snapshot (Guards.RunByMod). Never used per-frame, so no circular dependency.
	/// </summary>
	internal static bool RunApprovalAllowed =>
		RunDecision.CanDrive(Config.Enabled, Config.Autoplay, Faulted, ProtectionMissing, PlayPrompt.Approval);

	private static bool IsGameplayScene()
	{
		return CurrentScene == "GameScene";
	}

	/// <summary>
	/// Create + trampoline.  The caller applies the detour so a failed install can be
	/// reported before anything is changed.
	/// </summary>
	private static IDetour Detour<TDelegate>(IntPtr target, TDelegate detour, out TDelegate trampoline) where TDelegate : Delegate
	{
		IDetour val = Il2CppInteropRuntime.Instance.DetourProvider.Create<TDelegate>((IntPtr)target, detour);
		trampoline = val.GenerateTrampoline<TDelegate>();
		return val;
	}

	/// <summary>
	/// Hook the game's per-frame gameplay tick.
	/// </summary>
	private static bool InstallGameplayTick()
	{
		IntPtr num = MethodResolver.ByName("_lD", "_BY", 6243872L, 2);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_oz = Detour(num, OzDetourRef, out _ozTramp);
		_oz.Apply();
		Diagnostics.Info("_VD._Oz hooked");
		return true;
	}

	private static void DetachGameplayTick()
	{
		((IDisposable)_oz)?.Dispose();
		_oz = null;
		_ozTramp = null;
	}

	/// <summary>
	/// Per-frame gameplay entry.  Song.Frame does the playing, Cost keeps the frame budget
	/// visible, and the judgement guard runs here because this is where the chart clock is
	/// known to be live.
	/// </summary>
	private static void OzDetour(IntPtr self, double time, IntPtr queue, IntPtr methodInfo)
	{
		long start = Cost.Now();
		Sky.LastEngineTimeSeconds = time;
		try
		{
			if (!Faulted)
			{
				Song.Frame(self, time);
				if (Writing)
				{
					JudgementGuard.Tick(Song.Current.Chart, Song.Current.NowMs);
				}
			}
			else
			{
				Song.LetGo(self, time);
			}
		}
		catch (Exception e)
		{
			Fault("_Oz", e);
		}
		Cost.GameTick(start);
		_ozTramp(self, time, queue, methodInfo);
	}

	/// <summary>
	/// Hook the note player so the chart can be read as it is handed over.
	/// </summary>
	private static bool InstallNotePlayer()
	{
		IntPtr num = MethodResolver.ByName("LogicalNotePlayer", "_qb", 5438592L, 5);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_hb = Detour(num, HbDetourRef, out _hbTramp);
		_hb.Apply();
		Diagnostics.Info("LogicalNotePlayer._hb hooked");
		return true;
	}

	private static void DetachNotePlayer()
	{
		((IDisposable)_hb)?.Dispose();
		_hb = null;
		_hbTramp = null;
	}

	/// <summary>
	/// Chart observation.  Floor, sky and verdicts all start from the notes seen here.
	/// </summary>
	private static void HbDetour(IntPtr lnp, double chartTime, double trackTime, double unitsPerSecond, IntPtr laneLists, double window)
	{
		if (!Faulted)
		{
			try
			{
				Song.Observe(lnp, chartTime);
			}
			catch (Exception e)
			{
				Fault("_hb", e);
			}
		}
		_hbTramp(lnp, chartTime, trackTime, unitsPerSecond, laneLists, window);
	}

	/// <summary>
	/// Hook the timer that carries the sky window flag.
	/// </summary>
	private static bool InstallSafeAreaTimer()
	{
		IntPtr num = MethodResolver.ByName("_lD", "_bY", 6258144L, 2);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_ozTimer = Detour(num, OzTimerDetourRef, out _ozTimerTramp);
		_ozTimer.Apply();
		Diagnostics.Info("_VD._oz (safe-area timer) hooked");
		return true;
	}

	private static void DetachSafeAreaTimer()
	{
		((IDisposable)_ozTimer)?.Dispose();
		_ozTimer = null;
		_ozTimerTramp = null;
	}

	/// <summary>
	/// Feed the sky logic the same window flag the game uses; without it a sky bar's tick
	/// can be missed and the note stays unjudged.
	/// </summary>
	private static void OzTimerDetour(IntPtr self, double delta, byte inWindow, IntPtr methodInfo)
	{
		_ozTimerTramp(self, delta, inWindow, methodInfo);
		if (!Writing)
		{
			return;
		}
		try
		{
			Song.Current.Bar.Pin(self);
		}
		catch (Exception e)
		{
			Fault("_oz", e);
		}
	}

	/// <summary>
	/// Hook the scene transition builder.  It is no longer used to ask the entry question -
	/// that happens at the start button - only to name the scenes and to let the results
	/// redirect and the guard window work.
	/// </summary>
	private static bool InstallSceneTransition()
	{
		IntPtr num = MethodResolver.ByName("CoreScene", "_lF", 7224288L, 7);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_transition = Detour(num, SceneTransitionDetourRef, out _transitionTramp);
		_transition.Apply();
		if (GameAssembly.Base != IntPtr.Zero)
		{
			// Address of the transition builder as an RVA: the 1.5.0 disassembly dump
			// (Reference\dump-1.5.0) can then be searched for the methods that call it,
			// which is how the real start entry point gets identified.
			Diagnostics.Verbose($"CoreScene._lF -> RVA 0x{(num.ToInt64() - GameAssembly.Base.ToInt64()):X}");
		}
		Diagnostics.Info("CoreScene._bj hooked");
		return true;
	}

	private static void DetachSceneTransition()
	{
		((IDisposable)_transition)?.Dispose();
		_transition = null;
		_transitionTramp = null;
	}

	/// <summary>
	/// Scene changes pass straight through.  Two jobs: name the scenes for the log, and
	/// close the guard window / redirect the results scene where needed.
	/// </summary>
	private static IntPtr SceneTransitionDetour(IntPtr self, int flags, IntPtr unloadName, IntPtr loadName, IntPtr onUnload, IntPtr onLoaded, IntPtr onLoadedSecond, IntPtr onReady)
	{
		string text = null;
		string text2 = null;
		try
		{
			text2 = Memory.Text(unloadName);
			text = Memory.Text(loadName);
			Diagnostics.Info("scene transition: " + (text2 ?? "?") + " -> " + (text ?? "?"));
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read the scene names: " + Diagnostics.Describe(e));
		}
		// ResultsSkip redirect check runs BEFORE guard window updates so RunByMod is still true
		// for this run. Rewrites both loadName and the generic cast wrappers in onLoaded callbacks.
		IntPtr outLoadName = loadName;
		IntPtr outLoaded = onLoaded;
		IntPtr outLoadedSecond = onLoadedSecond;
		bool redirected = false;
		try
		{
			if (ResultsSkip.TryRewriteInPlace(unloadName, loadName, out var newLoad, out var newLoaded, out var newLoadedSecond))
			{
				outLoadName = newLoad;
				outLoaded = newLoaded;
				outLoadedSecond = newLoadedSecond;
				redirected = true;
				if (Memory.Text(newLoad) is string rn) text = rn;
			}
		}
		catch (Exception rex)
		{
			ResultsSkip.NoteFailure(rex);
		}

		if (text == "GameScene" && text2 != "GameScene")
		{
			PlayPrompt.ConsumeApprovalForSceneEntry();
		}
		if (text2 == "GameScene" && text != "GameScene")
		{
			PlayPrompt.RunFinished();
		}
		if (text == "GameScene" && !PlayPrompt.DebugWasPromptAsked && Config.Autoplay && Config.Enabled)
		{
			Diagnostics.Warn("GameScene entered without the AutoPlay question; caller stack follows");
			try
			{
				string[] array = Environment.StackTrace.Split('\n');
				for (int i = 0; i < array.Length && i < 8; i++)
				{
					Diagnostics.Warn("  stack: " + array[i].Trim());
				}
			}
			catch (Exception e2)
			{
				Diagnostics.Warn("could not read the stack: " + Diagnostics.Describe(e2));
			}
		}

		Guards.OnSceneTransition(text2, text);
		if (redirected || (text2 == "ResultsScene" && text != "ResultsScene") || text == "SongSelectScene")
		{
			Guards.EndRun();
		}
		_lastTransitionTarget = text;
		return _transitionTramp(self, flags, unloadName, outLoadName, onUnload, outLoaded, outLoadedSecond, onReady);
	}

	/// <summary>
	/// Hook the settings page so the borrowed row can be renamed and kept in sync.
	/// </summary>
	private static bool InstallSettingsShow()
	{
		IntPtr num = MethodResolver.ByName("UiSettingGameplayPanel", "_iEA", 7073888L, 1);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_settingsShow = Detour(num, SettingsShowDetourRef, out _settingsShowTramp);
		_settingsShow.Apply();
		Diagnostics.Info("UiSettingGameplayPanel._iEA hooked (rows handed in)");
		return true;
	}

	private static void DetachSettingsShow()
	{
		((IDisposable)_settingsShow)?.Dispose();
		_settingsShow = null;
		_settingsShowTramp = null;
	}

	/// <summary>
	/// Settings opened: pick up the row and remember its original text.
	/// </summary>
	private static void SettingsShowDetour(IntPtr self, IntPtr flags)
	{
		_settingsShowTramp(self, flags);
		try
		{
			AssistRow.SyncFromShow(self, flags);
			// After the page is shown rather than during Awake: the row template and the
			// container are serialized fields, but instantiating into a half-built page is
			// asking for trouble.
		}
		catch (Exception e)
		{
			Diagnostics.Warn("AUTO row: show hook failed: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// The row's callback is attached lazily: the row only exists while the page is up.
	/// </summary>
	internal static bool AttachBarValueChanged()
	{
		if (_barValueChanged != null)
		{
			return true;
		}
		IntPtr num = MethodResolver.ByName("UiSettingGameplayPanel", "_PEA", 7079440L, 2);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_barValueChanged = Detour(num, BarValueChangedDetourRef, out _barValueChangedTramp);
		_barValueChanged.Apply();
		Diagnostics.Info("UiSettingGameplayPanel._eg (row option handler) hooked - while the row is borrowed only");
		return true;
	}

	internal static void DetachBarValueChanged()
	{
		if (_barValueChanged != null)
		{
			((IDisposable)_barValueChanged).Dispose();
			_barValueChanged = null;
			_barValueChangedTramp = null;
			Diagnostics.Info("UiSettingGameplayPanel._eg unhooked - the page's handler is its own again");
		}
	}

	/// <summary>
	/// Mirror the row into the mod's own state and keep the row on the value it wants.
	/// </summary>
	private static void BarValueChangedDetour(IntPtr self, IntPtr bar, int index)
	{
		try
		{
			if (AssistRow.HandlePress(bar, index))
			{
				return;
			}
		}
		catch (Exception e)
		{
			AssistRow.NotePressFailure(e);
		}
		_barValueChangedTramp(self, bar, index);
	}

	/// <summary>
	/// Hook the sky judgement so its result can be observed.
	/// </summary>
	private static bool InstallSkyFlick()
	{
		IntPtr num = MethodResolver.ByName("_lD", "_aY", 6257296L, 4);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_nz = Detour(num, NzDetourRef, out _nzTramp);
		_nz.Apply();
		Diagnostics.Info("_VD._nz hooked");
		return true;
	}

	private static void DetachSkyFlick()
	{
		((IDisposable)_nz)?.Dispose();
		_nz = null;
		_nzTramp = null;
	}

	/// <summary>
	/// Aim the sky cursor at the bar about to be judged, then let the game judge it.
	/// </summary>
	private static byte NzDetour(IntPtr self, IntPtr noteDict, IntPtr note, byte cursorOnNote, IntPtr outGrade, IntPtr methodInfo)
	{
		if (Writing)
		{
			SkyJudgements++;
			cursorOnNote = 1;
			try
			{
				Song.Current.Sky.AimAt(self, note);
			}
			catch (Exception e)
			{
				Fault("_nz", e);
			}
		}
		return _nzTramp(self, noteDict, note, cursorOnNote, outGrade, methodInfo);
	}

	/// <summary>
	/// Hook Track.OnEnable, which fires whenever a lane appears.
	/// </summary>
	private static bool InstallTrackEnable()
	{
		IntPtr num = MethodResolver.ByName("Track", "OnEnable", 6745024L);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_trackOnEnable = Detour(num, TrackOnEnableDetourRef, out _trackOnEnableTramp);
		_trackOnEnable.Apply();
		Diagnostics.Info("Track.OnEnable hooked");
		return true;
	}

	private static void DetachTrackEnable()
	{
		((IDisposable)_trackOnEnable)?.Dispose();
		_trackOnEnable = null;
		_trackOnEnableTramp = null;
	}

	/// <summary>
	/// Count lane enables and suppress the judgement point while the mod is playing.
	/// </summary>
	private static void TrackOnEnableDetour(IntPtr self)
	{
		_trackOnEnableTramp(self);
		TrackEnables++;
		try
		{
			// No config reload here: a lane enabling mid-chart used to re-read the file,
			// so an external edit could flip autoplay or show_results halfway through.
			JudgementPoint.SuppressAt(self);
		}
		catch (Exception e)
		{
			JudgementPoint.NoteFailure(e);
		}
	}

	/// <summary>
	/// Hook Track.Update, the per-lane frame callback.
	/// </summary>
	private static bool InstallTrackUpdate()
	{
		IntPtr num = MethodResolver.ByName("Track", "Update", 6745040L);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_trackUpdate = Detour(num, TrackUpdateDetourRef, out _trackUpdateTramp);
		_trackUpdate.Apply();
		Diagnostics.Info("Track.Update hooked");
		return true;
	}

	private static void DetachTrackUpdate()
	{
		((IDisposable)_trackUpdate)?.Dispose();
		_trackUpdate = null;
		_trackUpdateTramp = null;
	}

	/// <summary>
	/// Let the game run first, then restore what the mod keeps in sync.
	/// </summary>
	internal static IntPtr ActiveTrackPtr;

	private static void TrackUpdateDetour(IntPtr self)
	{
		_trackUpdateTramp(self);
		try
		{
			ActiveTrackPtr = self;
			Song.Current.Sky.NoteTrackInstance(self);
		}
		catch { }
		try
		{
			JudgementPoint.KeepOff(self);
		}
		catch (Exception e)
		{
			JudgementPoint.NoteFailure(e);
		}
	}

	/// <summary>
	/// Install every hook.  Each install is counted so a missing one is reported instead of
	/// silently doing nothing.
	/// </summary>
	internal static void Install()
	{
		// Fail closed from the first line: anything that throws below must not leave the
		// mod driving a chart it cannot guard.  It is cleared only when every piece that
		// the guards depend on is known to be installed.
		ProtectionMissing = true;
		int installed = 0;
		int attempted = 0;
		// Entry points first.  After an update these are the first thing to break, and
		// if neither resolves nothing could ever drive a chart - so the per-frame
		// gameplay hooks are skipped rather than detoured on a guess.
		bool songStart = InstallSongStart();
		Count(songStart);
		bool storyStart = InstallStoryStart();
		Count(storyStart);
		if (songStart || storyStart)
		{
			Count(InstallGameplayTick());
			Count(InstallSkyFlick());
			Count(InstallSafeAreaTimer());
			Count(InstallNotePlayer());
		}
		else
		{
			Diagnostics.Warn("no start entry point resolved; the gameplay hooks are not installed (nothing could drive them)");
		}
		Count(InstallTrackUpdate());
		Count(InstallTrackEnable());
		bool transition = InstallSceneTransition();
		Count(transition);
		Count(InstallSettingsShow());
		Count(InstallSettingsAwake());
		Count(InstallSettingsRebuild());
		bool scoreGuard = InstallScoreGuard();
		bool achievementGuard = InstallAchievementGuard();
		bool iotaGuard = InstallIotaGuard();
		bool arcadeCurrencyGuard = InstallArcadeCurrencyGuard();
		bool assistSetter = InstallAssistSetter();
		bool segmentedState = InstallSegmentedState();
		bool hilite = InstallHilite();
		Count(scoreGuard);
		Count(achievementGuard);
		Count(iotaGuard);
		Count(arcadeCurrencyGuard);
		Count(assistSetter);
		Count(segmentedState);
		Count(hilite);
		Count(InstallCursorInput());
		ProtectionMissing = !scoreGuard || !achievementGuard || !iotaGuard
			|| !arcadeCurrencyGuard
			|| !transition || !songStart || !storyStart
			// A method or field that only resolved through its RVA fallback is a guess:
			// the value would land somewhere the guards cannot verify.
			|| MethodResolver.AnyRvaFallback
			|| FieldResolver.AnyUnresolved;
		if (ProtectionMissing)
		{
			Diagnostics.Warn("protection is incomplete; autoplay stays disabled this session");
		}
		else
		{
			Diagnostics.Load("protection complete; autoplay may drive a chart");
		}
		Diagnostics.Load($"{installed}/{attempted} hooks installed");
		if (installed < attempted)
		{
			Diagnostics.Warn("a hook is missing; whatever it drives will silently do nothing");
		}
		void Count(bool ok)
		{
			attempted++;
			if (ok)
			{
				installed++;
			}
		}
	}

	/// <summary>
	/// Detach everything in the reverse order of installation.
	/// </summary>
	internal static void Uninstall()
	{
		DetachGameplayTick();
		DetachSkyFlick();
		DetachSafeAreaTimer();
		DetachNotePlayer();
		DetachTrackUpdate();
		DetachTrackEnable();
		DetachSceneTransition();
		DetachSettingsAwake();
		DetachSettingsRebuild();
		DetachSettingsShow();
		DetachScoreGuard();
		DetachAchievementGuard();
		DetachSongStart();
		DetachIotaGuard();
		DetachArcadeCurrencyGuard();
		DetachAssistSetter();
		DetachSegmentedState();
		DetachHilite();
		DetachStoryStart();
		DetachCursorInput();
		AutoWatermark.Unload();
		AssistRow.Unload();
		DetachBarValueChanged();
	}

	/// <summary>
	/// GameResultsV4.TryUpdate is the only writer of a result into the save file, and
	/// ResultsScene.Start is its only caller.  Refusing it keeps a run out of the save
	/// without touching the file itself.
	/// </summary>
	private static bool InstallScoreGuard()
	{
		IntPtr num = MethodResolver.ByName("GameResultsV4", "TryUpdate", 4860320L, 3);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_tryUpdate = Detour(num, TryUpdateDetourRef, out _tryUpdateTramp);
		_tryUpdate.Apply();
		Diagnostics.Info("GameResultsV4.TryUpdate hooked (score guard)");
		return true;
	}

	private static void DetachScoreGuard()
	{
		((IDisposable)_tryUpdate)?.Dispose();
		_tryUpdate = null;
		_tryUpdateTramp = null;
	}

	/// <summary>
	/// Refuse to record when the run was played by the mod: NoChange and a stored score of
	/// zero, which is what the caller expects when nothing was written.
	/// </summary>
	private unsafe static int TryUpdateDetour(IntPtr self, IntPtr songInfo, IntPtr newResult, IntPtr existingScore, IntPtr methodInfo)
	{
		if (Guards.RunByMod)
		{
			try
			{
				if (existingScore != IntPtr.Zero)
				{
					*(long*)(void*)existingScore = 0L;
				}
			}
			catch
			{
			}
			Diagnostics.Info("score guard: Score from this run will not be saved (mod-played run)");
			return 2;
		}
		return _tryUpdateTramp(self, songInfo, newResult, existingScore, methodInfo);
	}

	/// <summary>
	/// Every achievement goes through SteamUserStats.  Blocking the two commit calls while
	/// a mod-played run is in flight limits the block to gameplay achievements - login and
	/// story progress happen outside that window.
	/// </summary>
	private static bool InstallAchievementGuard()
	{
		IntPtr num = MethodResolver.ByName("SteamUserStats", "SetAchievement", 4288272L, 1);
		IntPtr num2 = MethodResolver.ByName("SteamUserStats", "StoreStats", 4288768L, 0);
		if (num == IntPtr.Zero || num2 == IntPtr.Zero)
		{
			return false;
		}
		_setAchievement = Detour(num, SetAchievementDetourRef, out _setAchievementTramp);
		_storeStats = Detour(num2, StoreStatsDetourRef, out _storeStatsTramp);
		_setAchievement.Apply();
		_storeStats.Apply();
		Diagnostics.Info("SteamUserStats.SetAchievement / StoreStats hooked (achievement guard)");
		return true;
	}

	private static void DetachAchievementGuard()
	{
		((IDisposable)_setAchievement)?.Dispose();
		_setAchievement = null;
		_setAchievementTramp = null;
		((IDisposable)_storeStats)?.Dispose();
		_storeStats = null;
		_storeStatsTramp = null;
	}

	/// <summary>
	/// Swallow the commit while a mod-played run is in flight.
	/// </summary>
	private static byte SetAchievementDetour(IntPtr name, IntPtr methodInfo)
	{
		// Never let a managed exception escape into native code: that kills the process.
		try
		{
			if (Guards.RunByMod)
			{
				Diagnostics.Info("achievement guard: '" + Memory.Text(name) + "' not unlocked (mod-played run)");
				return 0;
			}
			return _setAchievementTramp(name, methodInfo);
		}
		catch (Exception e)
		{
			Fault("SetAchievement", e);
			return 0;
		}
	}

	/// <summary>
	/// Swallow the upload too; a queued achievement would otherwise be flushed later.
	/// </summary>
	private static byte StoreStatsDetour(IntPtr methodInfo)
	{
		try
		{
			if (Guards.RunByMod)
			{
				Diagnostics.Info("achievement guard: stats upload skipped (mod-played run)");
				return 0;
			}
			return _storeStatsTramp(methodInfo);
		}
		catch (Exception e)
		{
			Fault("StoreStats", e);
			return 0;
		}
	}

	/// <summary>
	/// The song list's start button.  Holding it back is what makes the question come
	/// *before* the chart: the original method only runs once the player answered, so a
	/// cancel leaves no coroutine, no retry and no half-finished scene change.
	/// </summary>
	private static void SongStartDetour(IntPtr self)
	{
		try
		{
			if (!IsStart(self))
			{
				// The pack page's "get this pack" and the loadout screen arrive here too;
				// the game's own predicate says whether this press is a start.
				Diagnostics.Verbose("_zm: the game says this press is not a start; passing it through");
				_songStartTramp(self);
				return;
			}
			if (PlayPrompt.HandleStart(self, "SongSelectScene(_zm)", SongStartReplay))
			{
				return;
			}
		}
		catch (Exception e)
		{
			Fault("_zm", e);
		}
		_songStartTramp(self);
	}

	/// <summary>
	/// Ask the game whether this press starts a run.  Its own method calls this first and
	/// leaves when it is false, so answering the same way keeps the store page and the
	/// loadout screen working.  When the lookup failed, assume yes: asking one time too
	/// often is recoverable, silently starting a run is not.
	/// </summary>
	private static bool IsStart(IntPtr self)
	{
		try
		{
			return _canStart == null || _canStart(self) != 0;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not ask the game whether this press starts a run: " + Diagnostics.Describe(e));
			return true;
		}
	}

	/// <summary>
	/// Run the button the player approved.
	/// </summary>
	private static void SongStartBDetour(IntPtr self)
	{
		try
		{
			if (!IsStart(self))
			{
				Diagnostics.Verbose("_Zm: the game says this press is not a start; passing it through");
				_songStartBTramp(self);
				return;
			}
			if (PlayPrompt.HandleStart(self, "SongSelectScene(_Zm)", SongStartBReplay))
			{
				return;
			}
		}
		catch (Exception e)
		{
			Fault("_Zm", e);
		}
		_songStartBTramp(self);
	}

	private static void SongStartBReplay(IntPtr self)
	{
		_songStartBTramp(self);
	}

	private static void SongStartReplay(IntPtr self)
	{
		_songStartTramp(self);
	}

	/// <summary>
	/// The story encounter page's start button, same treatment.
	/// </summary>
	private static void StoryStartDetour(IntPtr self)
	{
		try
		{
			if (PlayPrompt.HandleStart(self, "StorySongTransitionScene(_IO)", StoryStartReplay))
			{
				return;
			}
		}
		catch (Exception e)
		{
			Fault("_IO", e);
		}
		_storyStartTramp(self);
	}

	/// <summary>
	/// Run the story start button the player approved.
	/// </summary>
	private static void StoryStartReplay(IntPtr self)
	{
		_storyStartTramp(self);
	}

	/// <summary>
	/// Hook the song list's start button.
	/// </summary>
	private static bool InstallSongStart()
	{
		// _Ym is the "start with the current selection" helper that the scene's own
		// selection update also calls; the press entry points are the methods that use it.
		IntPtr num = MethodResolver.ByName("SongSelectScene", "_zm", 7658352L, 0);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		IntPtr intPtr = MethodResolver.ByName("SongSelectScene", "_ym", 7657872L, 0);
		if (intPtr != IntPtr.Zero)
		{
			_canStart = Marshal.GetDelegateForFunctionPointer<BoolFn>(intPtr);
		}
		else
		{
			// Without it every press that lands here is treated as a start, so the question
			// would come up on the pack page and the loadout screen again.
			Diagnostics.Warn("SongSelectScene._ym was not found; the entry question will be asked on every press of the primary action");
		}
		_songStart = Detour(num, SongStartDetourRef, out _songStartTramp);
		_songStart.Apply();
		IntPtr second = MethodResolver.ByName("SongSelectScene", "_Zm", 7658352L, 0);
		if (second != IntPtr.Zero)
		{
			_songStartB = Detour(second, SongStartBDetourRef, out _songStartBTramp);
			_songStartB.Apply();
		}
		Diagnostics.Info("SongSelectScene._zm/_Zm hooked (start button)");
		return true;
	}

	private static void DetachSongStart()
	{
		((IDisposable)_songStart)?.Dispose();
		_songStart = null;
		_songStartTramp = null;
		((IDisposable)_songStartB)?.Dispose();
		_songStartB = null;
		_songStartBTramp = null;
	}
	private static bool InstallStoryStart()
	{
		IntPtr num = MethodResolver.ByName("StorySongTransitionScene", "_IO", 0L, 0);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_storyStart = Detour(num, StoryStartDetourRef, out _storyStartTramp);
		_storyStart.Apply();
		Diagnostics.Info("StorySongTransitionScene._IO hooked (start button)");
		return true;
	}

	private static void DetachStoryStart()
	{
		((IDisposable)_storyStart)?.Dispose();
		_storyStart = null;
		_storyStartTramp = null;
	}

	/// <summary>
	/// A detour threw.  Mark the mod as faulted so it stops driving the game, and count it
	/// so the log reports it once instead of every frame.
	/// </summary>
	/// <summary>
	/// Iota is the "particle" reward.  It is stored outside GameResults, so the score
	/// guard cannot stop it; two of the four call sites of IotaInventory.Add sit in
	/// ResultsScene.Start, which is exactly where a run is paid out.
	/// </summary>
	private static bool InstallIotaGuard()
	{
		IntPtr intPtr = MethodResolver.ByName("IotaInventory", "Add", 4889216L, 1);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		_iotaAdd = Detour(intPtr, IotaAddDetourRef, out _iotaAddTramp);
		_iotaAdd.Apply();
		Diagnostics.Info("IotaInventory.Add hooked (iota guard)");
		return true;
	}

	private static void DetachIotaGuard()
	{
		_iotaAdd?.Dispose();
		_iotaAdd = null;
		_iotaAddTramp = null;
	}

	private static void IotaAddDetour(IntPtr self, IntPtr instance, IntPtr methodInfo)
	{
		try
		{
			if (Guards.RunByMod)
		{
			// The reward belongs to the run the mod played, so it is not granted.
			Diagnostics.Info("iota guard: reward not granted (mod-played run)");
			return;
		}
			_iotaAddTramp(self, instance, methodInfo);
		}
		catch (Exception e)
		{
			Fault("IotaInventory.Add", e);
		}
	}
	/// <summary>
	/// Arcade / Dive Record currency is stored in ArcadeModeSaveStateV2, outside
	/// GameResultsV4 and IotaInventory, so it needs its own guard while the mod plays.
	/// </summary>
	private static bool InstallArcadeCurrencyGuard()
	{
		IntPtr intPtr = MethodResolver.ByName("ArcadeModeSaveStateV2", "AddArcadeModeCurrency", 0L, 1);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		_arcadeCurrency = Detour(intPtr, ArcadeCurrencyDetourRef, out _arcadeCurrencyTramp);
		_arcadeCurrency.Apply();
		Diagnostics.Info("ArcadeModeSaveStateV2.AddArcadeModeCurrency hooked (arcade currency guard)");
		return true;
	}

	private static void DetachArcadeCurrencyGuard()
	{
		_arcadeCurrency?.Dispose();
		_arcadeCurrency = null;
		_arcadeCurrencyTramp = null;
	}

	private static void ArcadeCurrencyDetour(IntPtr self, ushort amount, IntPtr methodInfo)
	{
		try
		{
			if (Guards.RunByMod)
			{
				Diagnostics.Info("arcade currency guard: reward not granted (mod-played run)");
				return;
			}
			_arcadeCurrencyTramp(self, amount, methodInfo);
		}
		catch (Exception e)
		{
			Fault("AddArcadeModeCurrency", e);
		}
	}
	/// <summary>
	/// In TitleSceneV2 the game's own assist-mode switch also drives autoplay: toggling
	/// it writes the same value to the config, so assist mode and autoplay move together.
	/// </summary>
	private static bool InstallAssistSetter()
	{
		IntPtr intPtr = MethodResolver.ByName("_qI", "_YAb", 0L, 1);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		_assistSet = Detour(intPtr, AssistSetDetourRef, out _assistSetTramp);
		_assistSet.Apply();
		Diagnostics.Info("DataAccess._YAb hooked (title assist switch -> autoplay)");
		return true;
	}

	private static void DetachAssistSetter()
	{
		_assistSet?.Dispose();
		_assistSet = null;
		_assistSetTramp = null;
	}

	private static void AssistSetDetour(IntPtr self, byte value, IntPtr methodInfo)
	{
		_assistSetTramp(self, value, methodInfo);
		try
		{
			if (!Config.Enabled || CurrentScene != "TitleSceneV2")
			{
				return;
			}
			bool on = value != 0;
			if (Config.Autoplay != on)
			{
				bool written = ConfigFile.Write(on);
				Diagnostics.Info($"AUTO row: title assist switch -> autoplay={(on ? 1 : 0)} (config {(written ? "written" : "NOT written")})");
				AssistRow.ReassertPanel();
			}
		}
		catch (Exception e)
		{
			Fault("DataAccess._YAb", e);
		}
	}
	/// <summary>
	/// The new settings row is refreshed by the game through this method.  For the
	/// independent AutoPlay row in non-title scenes, keep it enabled and show the
	/// configured value even when the game's own assist setting is unavailable there.
	/// </summary>
	private static bool InstallSegmentedState()
	{
		IntPtr intPtr = MethodResolver.ByName("LayerCanvasSettingsSegmentedSelector", "_rPA", 0L, 2);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		_segmentedState = Detour(intPtr, SegmentedStateDetourRef, out _segmentedStateTramp);
		_segmentedState.Apply();
		Diagnostics.Info("LayerCanvasSettingsSegmentedSelector._rPA hooked (settings row state)");
		return true;
	}

	private static void DetachSegmentedState()
	{
		_segmentedState?.Dispose();
		_segmentedState = null;
		_segmentedStateTramp = null;
	}

	private static void SegmentedStateDetour(IntPtr self, byte enabled, int state)
	{
		try
		{
			if (AssistRow.IsIndependentRowSelector(self))
			{
				if (AssistRow.GameAssistMode())
				{
					enabled = 0;
					state = 1;
				}
				else
				{
					enabled = 1;
					state = Config.Autoplay ? 1 : 0;
				}
			}
		}
		catch
		{
		}
		_segmentedStateTramp(self, enabled, state);
	}
	/// <summary>
	/// Tooltip lookup for a settings row: pass an unflagged id for our borrowed assist
	/// row in non-title scenes so the game uses the normal description (key 1403, which
	/// TextOverrides replaces) instead of the "only on title screen" disabled reason.
	/// </summary>
	private static bool InstallHilite()
	{
		IntPtr intPtr = MethodResolver.ByName("LayerCanvasSettingsGameplayPanel", "_ElA", 0L, 4);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		_hilite = Detour(intPtr, HiliteDetourRef, out _hiliteTramp);
		_hilite.Apply();
		Diagnostics.Info("LayerCanvasSettingsGameplayPanel._ElA hooked (settings row tooltip)");
		return true;
	}

	private static void DetachHilite()
	{
		_hilite?.Dispose();
		_hilite = null;
		_hiliteTramp = null;
	}

	private static void HiliteDetour(IntPtr self, IntPtr group, byte enabled, int flag, int key)
	{
		try
		{
			if (flag == 46 && key == 1403 && !AssistRow.GameAssistMode()
				&& AssistRow.IsHijackedGroup(group))
			{
				flag = 255;
			}
		}
		catch
		{
		}
		_hiliteTramp(self, group, enabled, flag, key);
	}

	private static IDetour _cursorInput;

	private static Sky.ZyFn _cursorInputTramp;

	private static readonly Sky.ZyFn CursorInputDetourRef = Sky.OnZyDetour;

	private static bool InstallCursorInput()
	{
		IntPtr target = MethodResolver.ByName("_lD", "_Zy", 0L, 2);
		if (target == IntPtr.Zero)
		{
			Diagnostics.Warn("_lD._Zy not found by name; cursor will be driven without mouse-delta blocking");
			// Still install native drive (Sky drives via its own trampoline pointer) if possible.
			return false;
		}
		_cursorInput = Detour(target, CursorInputDetourRef, out _cursorInputTramp);
		_cursorInput.Apply();
		Sky.SetTrampoline(_cursorInputTramp);
		Diagnostics.Info("_lD._Zy hooked (native cursor displacement + mouse input block during autoplay)");
		return true;
	}

	private static void DetachCursorInput()
	{
		Sky.ClearTrampoline();
		_cursorInput?.Dispose();
		_cursorInput = null;
		_cursorInputTramp = null;
	}

	/// <summary>
	/// Hook the settings panel's Awake: the earliest point where the row exists.
	/// </summary>
	internal static bool InstallSettingsAwake()
	{
		IntPtr num = MethodResolver.ByName("UiSettingGameplayPanel", "Awake", 7067392L);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_settingsAwake = Detour(num, SettingsAwakeDetourRef, out _settingsAwakeTramp);
		_settingsAwake.Apply();
		Diagnostics.Info("UiSettingGameplayPanel.Awake hooked");
		return true;
	}

	internal static void DetachSettingsAwake()
	{
		((IDisposable)_settingsAwake)?.Dispose();
		_settingsAwake = null;
		_settingsAwakeTramp = null;
	}

	/// <summary>
	/// Take a first look at the row before the page is shown.
	/// </summary>
	private static void SettingsAwakeDetour(IntPtr self)
	{
		_settingsAwakeTramp(self);
		try
		{
			if (Memory.LooksLikeObject(self))
			{
				SettingsProbe.RowState(self, "awake");
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("AUTO row: awake hook failed: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>1.5.0's real settings panel rebuilds its rows in LayerCanvasSettingsGameplayPanel._DlA.</summary>
	private static bool InstallSettingsRebuild()
	{
		IntPtr num = MethodResolver.ByName("LayerCanvasSettingsGameplayPanel", "_DlA", 0L, 0);
		if (num == IntPtr.Zero)
		{
			return false;
		}
		_settingsRebuild = Detour(num, SettingsRebuildDetourRef, out _settingsRebuildTramp);
		_settingsRebuild.Apply();
		Diagnostics.Info("LayerCanvasSettingsGameplayPanel._DlA hooked (rows rebuilt)");
		return true;
	}

	private static void DetachSettingsRebuild()
	{
		_settingsRebuild?.Dispose();
		_settingsRebuild = null;
		_settingsRebuildTramp = null;
	}

	private static void SettingsRebuildDetour(IntPtr self)
	{
		_settingsRebuildTramp(self);
		try
		{
			AssistRow.SyncFromNewPanel(self);
		}
		catch (Exception e)
		{
			Diagnostics.Warn("AUTO row: new panel hook failed: " + Diagnostics.Describe(e));
		}
	}

private static void Fault(string where, Exception e)
	{
		Faulted = true;
		Faults++;
		if (Faults <= 1)
		{
			Diagnostics.Error(where + " detour faulted, autoplay disabled: " + Diagnostics.Describe(e));
		}
	}
}
