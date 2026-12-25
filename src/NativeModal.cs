#define DEBUG
using System;
using Il2CppInterop.Runtime;
using ifapp.Game.UI.LayerCanvas;
using Str;
using UnityEngine;
using ModalAction = Il2CppSystem.Action<ifapp.Game.UI.LayerCanvas.LayerCanvasModal>;

namespace InFalsusAutoPlay;

/// <summary>
/// Thin wrapper over the game's own modal (1.5.0: <see cref="LayerCanvasModal"/>).
///
/// The game keeps a single modal instance, so every call has to go through the same guards:
/// refuse when one is already open, close before running the callback, and clean up if
/// showing it throws.  Leaving a second modal stacked unbalances the game's input ownership
/// and it stops responding.
///
/// 1.5.0 replaced the old <c>UiModal</c>: the singleton is <c>LayerCanvasModal._a</c>, the
/// "occupied" flag is <c>_A</c>, the two-button entry point is <c>_xjA</c>, closing is
/// <c>_yjA</c>, and the callbacks are <c>Il2CppSystem.Action&lt;LayerCanvasModal&gt;</c>.
/// The buttons do not close the dialog by themselves - the callback has to close it.
/// </summary>
internal static class NativeModal
{
	/// <summary>Held so the managed side keeps them alive for as long as the game might
	/// call back.  The game keeps one modal, so one pair is enough.</summary>
	private static ModalAction _cancelCallback;

	private static ModalAction _confirmCallback;

	/// <summary>
	/// Show a two-button confirmation.  The game routes Esc through the left-hand callback,
	/// so <paramref name="onCancel"/> covers both the cancel button and Esc.
	/// </summary>
	/// <returns>false when no modal could be shown, in which case nothing was changed.</returns>
	internal static bool TryConfirm(string title, string body, Action onCancel, Action onConfirm)
	{
		LayerCanvasModal modal = GetAvailable();
		if ((UnityEngine.Object)(object)modal == (UnityEngine.Object)null)
		{
			return false;
		}
		try
		{
			ModalAction cancel = Convert(delegate (LayerCanvasModal current)
			{
				Close(current);
				onCancel();
			});
			ModalAction confirm = Convert(delegate (LayerCanvasModal current)
			{
				Close(current);
				onConfirm();
			});
			_cancelCallback = cancel;
			_confirmCallback = confirm;
			// The two "default" arguments are the game's own button icon enums.
			// The bool is the show-exit flag: _XjA stores it in _jvA and sets
			// exitButton.SetActive(_jvA), so passing false hides the top-right X
			// that the prompt text tells the player to click.
			modal._xjA(title, body, default, default,
				Str.Strings.Key.Cancel, Str.Strings.Key.Modal_ButtonTextOk,
				cancel, confirm, true, null);
			return true;
		}
		catch (Exception e)
		{
			_cancelCallback = null;
			_confirmCallback = null;
			Close(modal);
			Diagnostics.Warn("could not show the modal: " + Diagnostics.Describe(e));
			return false;
		}
	}

	/// <summary>
	/// Whether a modal is on screen right now.  Used by the caller to tell "the player is
	/// still reading" apart from "the modal went away without answering us".
	/// </summary>
	internal static bool IsShowing()
	{
		try
		{
			LayerCanvasModal modal = LayerCanvasModal._a;
			if ((UnityEngine.Object)(object)modal == (UnityEngine.Object)null)
			{
				return false;
			}
			return modal._A;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read the modal state: " + Diagnostics.Describe(e));
			// Unknown state must not be read as "free": opening a second modal is worse.
			return true;
		}
	}

	/// <summary>
	/// The singleton may be missing while a scene is still coming up, so a destroyed or
	/// foreign-scene instance is rejected rather than used.
	/// </summary>
	private static LayerCanvasModal GetAvailable()
	{
		try
		{
			LayerCanvasModal modal = LayerCanvasModal._a;
			if ((UnityEngine.Object)(object)modal == (UnityEngine.Object)null)
			{
				return null;
			}
			GameObject gameObject = modal.gameObject;
			if ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null || !gameObject.scene.IsValid())
			{
				// A scene transition can leave the singleton pointing at a dead instance.
				return null;
			}
			if (modal._A)
			{
				// Already showing something: refuse rather than stack a second one.
				Diagnostics.Warn("a modal is already open; not stacking another");
				return null;
			}
			return modal;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("the modal singleton is unreadable: " + Diagnostics.Describe(e));
			return null;
		}
	}

	private static void Close(LayerCanvasModal modal)
	{
		try
		{
			if ((UnityEngine.Object)(object)modal != (UnityEngine.Object)null && modal._A)
			{
				modal._yjA();
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not close the modal: " + Diagnostics.Describe(e));
		}
	}

	private static ModalAction Convert(Action<LayerCanvasModal> action)
	{
		ModalAction converted = DelegateSupport.ConvertDelegate<ModalAction>((Delegate)action);
		if (converted == null)
		{
			throw new InvalidOperationException("could not build the native modal callback");
		}
		return converted;
	}
}
