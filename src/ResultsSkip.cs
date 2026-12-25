#define DEBUG
using System;
using Il2CppInterop.Runtime;

namespace InFalsusAutoPlay;

internal static class ResultsSkip
{
	private static IntPtr _noopLoadedPtr = IntPtr.Zero;

	private static Il2CppSystem.Action<_B._sB> _keepAliveLoaded;

	private static int _redirectsCount;

	internal static int Skips => _redirectsCount;

	/// <summary>
	/// True when this run played by the mod must skip the results screen and go straight back
	/// to the song list (evaluated while still inside GameScene, before guards close).
	/// </summary>
	private static bool ShouldSkip =>
		Config.Enabled && Config.Autoplay && !Hooks.Faulted && !Config.ShowResults && Guards.RunByMod;

	/// <summary>
	/// Rewrite a GameScene -> ResultsScene transition directly to SongSelectScene in place.
	///
	/// Why onLoaded/onLoadedSecond must also be replaced:
	/// CoreScene._LF wraps its generic callbacks in CoreScene._Fb`1._vF, which casts the
	/// loaded scene handle to TLoadScene (= ResultsScene) before invoking GameScene's
	/// <>c::_LI callback (that only calls ResultsScene._MK and a resource release).
	/// Keeping those wrappers with loadName="SongSelectScene" throws InvalidCastException
	/// and aborts the transition coroutine. Supplying neutral Action&lt;_sB&gt; callbacks
	/// performs no cast, while onUnload and onReady remain the game's own so the transition
	/// coroutine finishes normally.
	/// </summary>
	internal static bool TryRewriteInPlace(IntPtr unloadName, IntPtr loadName, out IntPtr newLoadName, out IntPtr newOnLoaded, out IntPtr newOnLoadedSecond)
	{
		newLoadName = IntPtr.Zero;
		newOnLoaded = IntPtr.Zero;
		newOnLoadedSecond = IntPtr.Zero;
		if (!ShouldSkip) return false;

		string from = Memory.Text(unloadName);
		string to = Memory.Text(loadName);
		if (from != "GameScene" || to != "ResultsScene") return false;

		EnsureCallbacks();
		newLoadName = IL2CPP.il2cpp_string_new("SongSelectScene");
		if (newLoadName == IntPtr.Zero)
		{
			Diagnostics.Warn("results skip: could not allocate target scene string; falling back to ResultsScene");
			return false;
		}
		newOnLoaded = _noopLoadedPtr;
		newOnLoadedSecond = _noopLoadedPtr;
		_redirectsCount++;
		Diagnostics.Info("results skip: redirecting GameScene -> ResultsScene directly to SongSelectScene (neutral onLoaded)");
		return true;
	}

	private static void EnsureCallbacks()
	{
		if (_noopLoadedPtr != IntPtr.Zero) return;
		_keepAliveLoaded = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<_B._sB>>((Delegate)new Action<_B._sB>(delegate { }));
		_noopLoadedPtr = _keepAliveLoaded.Pointer;
	}

	internal static void NoteFailure(Exception e)
	{
		Diagnostics.Warn("results skip failed: " + Diagnostics.Describe(e));
	}
}
