#define DEBUG
using System;
using ifapp.Game.Scenes;

namespace InFalsusAutoPlay;

/// <summary>
/// The entry question shown before a play starts.
///
/// The decisions live in <see cref="PromptLogic"/>, which knows nothing about Unity and is
/// exercised offline by the harness in <c>_tools/sim</c>.  This file only connects those
/// decisions to the game: the modal API, the held-back button, and the log.
///
/// The question is attached to the *start button*, not to the scene transition.  Asking at
/// the transition was the original design and it could not be made to work: by then the
/// game had already committed to the change, so withholding the coroutine either threw
/// inside the caller (leaving the button dead) or was retried every frame.
/// </summary>
internal static class PlayPrompt
{
	/// <summary>What the player chose.</summary>
	internal enum Answer
	{
		Auto,
		Manual,
		Abort
	}

	/// <summary>Replays the button that was held back, once the player answers.</summary>
	internal delegate void ButtonReplay(IntPtr self);

	private static readonly PromptLogic Logic = new PromptLogic();

	private static long _prompts;

	private static readonly RunSessionState Session = new RunSessionState();

	private static ButtonCall _pending;

	internal static long Prompts => _prompts;

	internal static bool RunManually => Session.RunManually;

	internal static PromptApproval Approval => Session.Approval;

	internal static bool DebugWasPromptAsked => Session.PromptAnswered;

	/// <summary>Monotonic millisecond clock for the logic layer.</summary>
	private static long Now => Environment.TickCount64;

	/// <summary>Allow the question again (startup, and after a run ends).</summary>
	internal static void Arm()
	{
		Logic.Armed = true;
	}

	/// <summary>Drop a pending question because the game moved on by itself.</summary>
	internal static void Discard()
	{
		Logic.Forget();
		_pending = null;
		Session.ResetApproval();
	}

	/// <summary>
	/// The gameplay scene is being left: the run is over, forget the manual choice and
	/// re-arm for the next entry.
	/// </summary>
	internal static void RunFinished()
	{
		Logic.RunFinished();
		Session.ResetApproval();
	}

	/// <summary>
	/// A start button was pressed.  Returns true when the press was consumed: either the
	/// question was opened, or a repeat of a press already being asked about came in.
	/// A consumed press must NOT call the original button.
	/// </summary>
	internal static bool HandleStart(IntPtr self, string scene, ButtonReplay replay)
	{
		if (!Config.Enabled)
		{
			return false;
		}
		if (Hooks.ProtectionMissing)
		{
			// One of the guards that keeps a run out of the save file is missing.  Let the
			// button run normally: no question, no autoplay, no half-guarded run.
			Diagnostics.Verbose("protection hook missing; the entry question is skipped and the game runs normally");
			return false;
		}
		long now = Now;
		Logic.Enabled = Config.Autoplay;
		Logic.Faulted = Hooks.Faulted;
		if (!Logic.StartPressed(now))
		{
			return false;
		}
		if (_pending == null)
		{
			_pending = new ButtonCall(self, CoreOf(), scene, replay);
		}
		Diagnostics.Detailed("start button held back for the AutoPlay question (" + scene + ")");
		return true;
	}

	private static IntPtr CoreOf()
	{
		try
		{
			CoreScene coreScene = CoreScene._B;
			if (coreScene != null)
			{
				return coreScene.Pointer;
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read the CoreScene singleton: " + Diagnostics.Describe(e));
		}
		return IntPtr.Zero;
	}

	/// <summary>
	/// A replayed press that never reached the gameplay scene.  Holding the press back is
	/// only right when it was the start of a run; another button that happens to share the
	/// entry point (the loadout screen, for one) must not leave the state stuck in run,
	/// or the next start would skip the question and play with the old answer.
	/// </summary>
	private static void CheckReplay()
	{
		if (Session.CheckReplayTimeout(Now, NativeModal.IsShowing(), 30000L))
		{
			Logic.InRun = false;
			Logic.Armed = true;
			Diagnostics.Warn("the replayed press did not start a run; the question will be asked again");
		}
	}
	/// <summary>The gameplay scene really started: the replayed press did what it said.</summary>
	internal static void ConfirmedRun()
	{
		Session.OnSceneConfirmed();
	}

	/// <summary>
	/// Called on a non-GameScene -> GameScene transition: keep the approval only if a
	/// button replay we approved is actively waiting for this scene; otherwise drop it.
	/// </summary>
	internal static void ConsumeApprovalForSceneEntry()
	{
		if (Session.AwaitingScene)
		{
			Session.OnSceneConfirmed();
		}
		else
		{
			Session.ResetApproval();
		}
	}
	/// <summary>Per-frame driver: opens the dialog when it is time and acts on the outcome.</summary>
	internal static void Tick()
	{
		CheckReplay();
		if (!Logic.Pending)
		{
			// Nothing is being asked, so do not touch the modal every frame: asking the
			// game whether a dialog is up is an interop call and this runs at frame rate.
			return;
		}
		long now = Now;
		Logic.Enabled = Config.Autoplay;
		Logic.Faulted = Hooks.Faulted;
		PromptAction action = Logic.Tick(now, NativeModal.IsShowing());
		switch (action)
		{
			case PromptAction.Ask:
				Ask(now);
				return;
			case PromptAction.ReplayAuto:
				Diag("自动演奏");
				Finish(Answer.Auto);
				return;
			case PromptAction.ReplayManual:
				Diag("手动演奏（本局不自动接管）");
				Finish(Answer.Manual);
				return;
			case PromptAction.Cancel:
				Diag("取消，留在选歌界面");
				_pending = null;
				Session.ResetApproval();
				_prompts++;
				return;
		}
	}

	private static void Ask(long now)
	{
		ButtonCall pending = _pending;
		if (pending == null)
		{
			Logic.Forget();
			return;
		}
		bool shown = NativeModal.TryConfirm("即将发起自动演奏请求", Body(Config.ShowResults),
			delegate { Answered(automatic: false); },
			delegate { Answered(automatic: true); });
		Logic.ShowResult(shown, now);
		if (shown)
		{
			Diagnostics.Detailed("the AutoPlay question is on screen");
		}
	}

	/// <summary>A dialog button was pressed.</summary>
	private static void Answered(bool automatic)
	{
		PromptAction action = Logic.Answer(automatic);
		if (action == PromptAction.ReplayAuto)
		{
			Diag("自动演奏");
			Finish(Answer.Auto);
		}
		else if (action == PromptAction.ReplayManual)
		{
			Diag("手动演奏（本局不自动接管）");
			Finish(Answer.Manual);
		}
	}

	private static void Finish(Answer answer)
	{
		ButtonCall pending = _pending;
		_pending = null;
		_prompts++;
		Session.OnAnswer(answer == Answer.Auto, Now);
		Logic.InRun = true;
		if (pending != null)
		{
			Run(pending);
		}
		else
		{
			Diagnostics.Warn("no held-back button to replay; the press is lost");
			Session.ResetApproval();
			Logic.Armed = true;
			Logic.InRun = false;
		}
	}

	private static void Run(ButtonCall pending)
	{
		if (SceneDefinitelyChanged(pending))
		{
			Diagnostics.Warn("the scene this AutoPlay answer belonged to is gone; not replaying the button");
			Session.ResetApproval();
			Logic.Armed = true;
			Logic.InRun = false;
			return;
		}
		try
		{
			Diagnostics.Detailed("replaying the held back start button for " + pending.Scene);
			pending.Replay(pending.Self);
		}
		catch (Exception e)
		{
			Diagnostics.Error("could not replay the start button: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// The button belonged to a particular <see cref="CoreScene"/>.  If the singleton has
	/// since been replaced - a reload, a crash recovery, or another mod forcing a scene
	/// change while the question was on screen - replaying it would call into a destroyed
	/// object.  Only a positive answer is reported; "cannot tell" proceeds.
	/// </summary>
	private static bool SceneDefinitelyChanged(ButtonCall pending)
	{
		try
		{
			CoreScene coreScene = CoreScene._B;
			if (coreScene == null || pending.Core == IntPtr.Zero)
			{
				return false;
			}
			return coreScene.Pointer != pending.Core;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read the CoreScene singleton: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private static string Body(bool showResults)
	{
		// Line breaks have to be real newline characters here: CreateDirectString does not decode literal "\n".
		string head = "你即将通过<b>自动演奏</b>预览当前谱面。\n";
		string tail = "\n确定继续让自动演奏演示当前谱面的话，点击右下角的“OK”"
			+ "\n通过点击<b>取消</b>改为<b>手动演奏</b>时，成绩、粒子、残迹与成就均可正常获得。"
			+ "\n若想取消本次待定的演奏请求，请点击右上角的叉号。";
		string autoLine = showResults
			? "让<b>自动演奏</b>演示时，完成后会正常进入结算界面；但<b>成绩不会写入存档</b>，也不获得粒子、残迹或成就。"
			: "让<b>自动演奏</b>演示时，完成后将<b>直接返回选歌界面</b>；<b>成绩直接作废</b>，粒子、残迹与成就也不会获得。";
		return head + autoLine + tail;
	}

	private static void Diag(string what)
	{
		Diagnostics.Detailed($"AutoPlay prompt: {what} (show_results={(Config.ShowResults ? 1 : 0)})");
	}

	/// <summary>A start button that was held back until the player answered.</summary>
	internal sealed class ButtonCall
	{
		internal ButtonCall(IntPtr self, IntPtr core, string scene, ButtonReplay replay)
		{
			Self = self;
			Core = core;
			Scene = scene;
			Replay = replay;
		}

		/// <summary>The scene object the button belonged to.</summary>
		internal readonly IntPtr Self;

		/// <summary>The CoreScene singleton at the time, used to detect a reload.</summary>
		internal readonly IntPtr Core;

		/// <summary>Which entry point this was, for logging.</summary>
		internal readonly string Scene;

		/// <summary>Calls the original button method.</summary>
		internal readonly ButtonReplay Replay;
	}
}
