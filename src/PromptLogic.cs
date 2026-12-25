#define DEBUG
using System;

namespace InFalsusAutoPlay;

/// <summary>What the prompt wants done this frame.</summary>
internal enum PromptAction
{
	/// <summary>Nothing to do.</summary>
	None,

	/// <summary>Try to open the dialog.</summary>
	Ask,

	/// <summary>Replay the held-back button in automatic mode.</summary>
	ReplayAuto,

	/// <summary>Replay the held-back button in manual mode.</summary>
	ReplayManual,

	/// <summary>Drop the request and stay where we are.</summary>
	Cancel
}

/// <summary>
/// The decision part of the entry dialog, with no Unity or IL2CPP in it.
///
/// Kept separate so the whole thing can be exercised offline: the bugs this replaced were
/// all ordering problems (the press that opened the dialog also closing it, a repeat press
/// slipping past an open dialog, a cancelled question still blocking the next press) and
/// those are far cheaper to pin down in a harness than in a running game.
/// </summary>
internal sealed class PromptLogic
{
	internal const int OpenDelayMs = 200;

	internal const int InstantCloseMs = 400;

	internal const int PromptTimeoutMs = 40000;

	internal const int RetryIntervalMs = 50;

	internal const int MaxRetries = 20;

	internal bool Armed = true;

	internal bool Enabled = true;

	internal bool Faulted;

	internal bool InRun;

	internal bool Pending { get; private set; }

	internal bool ModalOpen { get; private set; }

	internal bool WaitingForSlot { get; private set; }

	internal int Retries { get; private set; }

	private long _notBefore;

	private long _shownAt;

	private long _openedAt;

	private long _nextRetry;

	private long _closedAt;

	/// <summary>
	/// A start button was pressed.  Returns true when the press was consumed - either the
	/// question was opened or a press already being asked about came in again - and false
	/// when the button should run normally.
	/// </summary>
	internal bool StartPressed(long now)
	{
		if (Pending)
		{
			// Repeat press while the question is up.  Swallow it: passing it through is
			// what used to start the chart behind the dialog.
			return true;
		}
		if (InRun || !Armed || !Enabled || Faulted)
		{
			return false;
		}
		Pending = true;
		ModalOpen = false;
		WaitingForSlot = false;
		Retries = 0;
		_notBefore = now + OpenDelayMs;
		_shownAt = 0;
		_openedAt = 0;
		_nextRetry = 0;
		_closedAt = 0;
		return true;
	}

	/// <summary>
	/// Advance.  <paramref name="now"/> is a monotonic millisecond clock,
	/// <paramref name="modalShowing"/> is the game's own "is a dialog up" answer.
	/// </summary>
	internal PromptAction Tick(long now, bool modalShowing)
	{
		if (!Pending)
		{
			return PromptAction.None;
		}
		if (now < _notBefore)
		{
			// The press that asked for this is still being dispatched.
			return PromptAction.None;
		}
		if (!ModalOpen)
		{
			if (WaitingForSlot)
			{
				if (now < _nextRetry)
				{
					return PromptAction.None;
				}
				Retries++;
				if (Retries > MaxRetries)
				{
					// Without an answer, drop the held press so the player can try again.
					Forget();
					return PromptAction.Cancel;
				}
				return PromptAction.Ask;
			}
			Retries = 0;
			return PromptAction.Ask;
		}
		if (modalShowing)
		{
			_closedAt = 0;
			if (now - _openedAt >= PromptTimeoutMs)
			{
				// Still up: never time out while it is on screen.
				_openedAt = now;
			}
			return PromptAction.None;
		}
		if (_shownAt != 0 && now - _shownAt < InstantCloseMs)
		{
			// Gone within a few frames of appearing: that is the click that opened it, not
			// an answer.  Ask again shortly instead of treating it as a cancel.
			ModalOpen = false;
			WaitingForSlot = false;
			Retries++;
			if (Retries > MaxRetries)
			{
				// Reopening forever is worse than giving up: with Pending stuck true every
				// press would be swallowed and the start button would look broken.
				Forget();
				return PromptAction.Cancel;
			}
			_shownAt = 0;
			_notBefore = now + OpenDelayMs;
			return PromptAction.None;
		}
		if (_closedAt == 0)
		{
			_closedAt = now;
			return PromptAction.None;
		}
		// Closed and it stayed closed: the player dismissed it without answering.
		Pending = false;
		ModalOpen = false;
		return PromptAction.Cancel;
	}

	/// <summary>Result of the attempt to open the dialog.</summary>
	internal void ShowResult(bool shown, long now)
	{
		if (!Pending)
		{
			return;
		}
		if (shown)
		{
			ModalOpen = true;
			WaitingForSlot = false;
			Retries = 0;
			_openedAt = now;
			_shownAt = now;
			_closedAt = 0;
			return;
		}
		WaitingForSlot = true;
		_nextRetry = now + RetryIntervalMs;
	}

	/// <summary>The player answered.  Returns the replay to perform.</summary>
	internal PromptAction Answer(bool automatic)
	{
		if (!Pending)
		{
			return PromptAction.None;
		}
		Pending = false;
		ModalOpen = false;
		WaitingForSlot = false;
		return automatic ? PromptAction.ReplayAuto : PromptAction.ReplayManual;
	}

	/// <summary>The run this mod started has ended.</summary>
	internal void RunFinished()
	{
		InRun = false;
		Armed = true;
	}

	/// <summary>Forget any pending question; used when the game moved on by itself.</summary>
	internal void Forget()
	{
		Pending = false;
		ModalOpen = false;
		WaitingForSlot = false;
		Retries = 0;
		_closedAt = 0;
		_shownAt = 0;
		Armed = true;
	}
}
