#define DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ifapp.Game.UI.LayerCanvas;
using ifapp.Game.UI.LayerCanvas.Settings;
using UnityEngine;
using InteropFastText = FastText.FastText;

namespace InFalsusAutoPlay;

internal sealed class AssistRow
{
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void BarIndexFn(IntPtr self, int index, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void BarValueFn(IntPtr self, int value, IntPtr methodInfo);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void TextNonLocalizedFn(IntPtr self, IntPtr str, byte updateType);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	private delegate void SetTextParametersFn(IntPtr self, IntPtr textParameters, byte updateType);

	private sealed class SavedText
	{
		internal IntPtr Text;

		internal byte[] Parameters;
	}

	private const int OptionOn = 1;

	private const int RowStateUsable = 1;

	private const int FlagAssistUnavailable = 46;

	/// <summary>
	/// The row this mod borrows is the game's own <c>assistMode</c> setting, not a slot of
	/// its own.  Toggling it really does turn the game's assist mode on and off, which
	/// cancels the card-making / encounter / character-building systems - a change the
	/// player would normally have to confirm in a modal.  The label therefore names the
	/// borrowed setting instead of hiding it.
	/// </summary>
	/// <summary>Title the borrowed row is given.  Comes from the config when the player
	/// supplied replacement copy; otherwise the built-in English label is used.</summary>
	private static string RowLabel => TextOverrides.RowTitle ?? TextOverrides.RowTitleZh;

	/// <summary>Section heading.  Has no string key, so it is the one piece of the row
	/// this mod still writes itself.</summary>
	private const string SectionLabel = "自动演奏（单独开关）";

	/// <summary>Kept short: this is written into a description line on every rebuild.</summary>
	private static string DescriptionLabel => TextOverrides.RowExplain ?? TextOverrides.RowExplainZh;

	private static BarIndexFn _select;

	private static BarValueFn _setValue;

	private static TextNonLocalizedFn _setText;

	private static SetTextParametersFn _setTextParameters;

	private static bool _resolved;

	private readonly IntPtr _panel;

	private readonly IntPtr _row;

	private readonly List<SavedText> _saved = new List<SavedText>();

	private readonly List<IntPtr> _descriptions = new List<IntPtr>();

	/// <summary>Section heading widgets, same treatment.</summary>
	private readonly List<IntPtr> _headings = new List<IntPtr>();

	internal long Syncs;

	internal long Presses;

	private const string NotReadable = "its assist row is not readable";

	private const string AnotherPage = "another page is up";

	private const string Unloading = "the mod is unloading";

	private static int _failures;

	private static Il2CppSystem.Action _newPanelOff;

	private static Il2CppSystem.Action _newPanelOn;

	private sealed class HijackEntry
	{
		internal LayerCanvasSettingsSegmentedSelector Row;

		internal Il2CppSystem.Action OrigLeft;

		internal Il2CppSystem.Action OrigRight;
	}

	/// <summary>
	/// Selectors currently taken over in non-title scenes, keyed by native pointer.
	/// Tracking every taken-over selector (rather than only the last seen one) lets us
	/// restore callbacks on settings_row=0, on entering TitleSceneV2 and on unload,
	/// and recover cleanly when the game's pooled list reassigns callbacks.
	/// </summary>
	private static readonly Dictionary<IntPtr, HijackEntry> _hijacked = new Dictionary<IntPtr, HijackEntry>();

	internal static AssistRow Current { get; private set; }

	private AssistRow(IntPtr panel, IntPtr row)
	{
		_panel = panel;
		_row = row;
	}

	internal static void SyncFromShow(IntPtr panel, IntPtr flags)
	{
		// settings_row=0 means the settings page is not ours to touch.  Bail out before the
		// first write, not after: taking the row over and giving it back would still have
		// flipped the game's assist mode once.
		if (!Config.Enabled || !Config.SettingsRow)
		{
			if (Current != null)
			{
				Release("settings_row is off");
			}
			return;
		}
		try
		{
			IntPtr intPtr = Memory.Ptr(panel + SettingsOffsets.Panel_AssistMode);
			if (!Memory.LooksLikeObject(intPtr))
			{
				if (Current != null)
				{
					Release("its assist row is not readable");
				}
				else
				{
					NoteFailure("the assist row is not readable");
				}
				return;
			}
			bool flag = FlagsContain(flags, 46);
			bool flag2 = IsUnavailable(intPtr, out var why);
			string text = $"flag{46}={flag} {FlagsText(flags)} looks[{why}]";
			if (!flag)
			{
				if (Current != null)
				{
					Release(text);
				}
				else
				{
					Diagnostics.Verbose("AUTO row: the page wants the row (" + text + "); not touching it");
				}
				return;
			}
			if (flag2 != flag)
			{
				Diagnostics.Verbose("AUTO row: the flag says unavailable but the row does not look it (" + text + "); taking it over anyway");
			}
			if (Current != null && (Current._panel != panel || Current._row != intPtr))
			{
				Release("another page is up");
			}
			if (Current != null || TryTakeOver(panel, intPtr) != null)
			{
				ConfigFile.Load();
				Current.Apply(Config.Autoplay);
				Current.Syncs++;
				Diagnostics.Info($"AUTO row: synced - autoplay={(Config.Autoplay ? 1 : 0)} from {Config.Path} ({text})");
			}
		}
		catch (Exception e)
		{
			NoteFailure("sync failed: " + Diagnostics.Describe(e));
		}
	}

	internal static void Reassert()
	{
		if (!Config.SettingsRow)
		{
			return;
		}
		AssistRow current = Current;
		if (_confirming && !NativeModal.IsShowing() && Environment.TickCount64 - _confirmSince > 500)
		{
			// Dismissed with the X: no callback runs, so clear the flag here.
			Diagnostics.Info("the switch confirmation was closed without an answer; switch unchanged");
			_confirming = false;
		}
		if (current != null && current.PageIsUp())
		{
			current.Apply(Config.Autoplay);
				if (_takenAt == 0)
			{
				_takenAt = Environment.TickCount64;
			}
			current.KeepDescription();
		}
	}

	internal static bool HandlePress(IntPtr bar, int index)
	{
		AssistRow current = Current;
		if (current == null || bar != current._row)
		{
			return false;
		}
		try
		{
			bool flag = index == 1;
			current.Presses++;
				if (flag == Config.Autoplay || _confirming)
				{
					// No change, or already asking: snap the visual back and do nothing.
					current.Apply(Config.Autoplay);
					return true;
				}
				// Put the value back before asking: the dialog describes a change that has
				// not happened yet, and a cancel must leave the switch where it was.
				current.Apply(Config.Autoplay);
				ConfirmToggle(flag);
				return true;
			}
		catch (Exception e)
		{
			NoteFailure("press failed: " + Diagnostics.Describe(e));
			return false;
		}
	}

	/// <summary>Confirmation shown before the switch is turned on.</summary>
	private const string EnableTitle = "确定单独激活自动演奏相关功能吗？";

	private const string EnableBody = "开启后，自动演奏相关功能将会激活。\n"
		+ "且除了以手动演奏进入游玩外，<b>任何成绩</b>都将不会保存，\n"
		+ "且<b>无法获得演奏相关成就和粒子奖励</b>。";

	/// <summary>Confirmation shown before the switch is turned off.</summary>
	private const string DisableTitle = "确定关闭自动演奏相关功能吗？";

	private const string DisableBody = "禁用后，自动演奏相关功能直到再次开启前都不会生效。";

	/// <summary>True while the toggle confirmation is on screen.</summary>
	private static bool _confirming;
	/// <summary>When the confirmation was opened, so a dialog dismissed without an
	/// answer cannot leave the switch frozen.</summary>
	private static long _confirmSince;

	/// <summary>
	/// Ask before changing the switch.  The answer is delivered through the dialog's
	/// callbacks; closing it without answering changes nothing.
	/// </summary>
	private static void ConfirmToggle(bool on)
	{
		try
		{
			string title = on ? EnableTitle : DisableTitle;
			string body = on ? EnableBody : DisableBody;
			bool shown = NativeModal.TryConfirm(title, body,
				delegate { _confirming = false; },
				delegate { _confirming = false; ApplyToggle(on); });
			_confirming = shown;
			_confirmSince = Environment.TickCount64;
			if (!shown)
			{
				Diagnostics.Warn("the switch confirmation could not be shown; leaving the switch unchanged");
			}
		}
		catch (Exception e)
		{
			_confirming = false;
			NoteFailure("showing the switch confirmation: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>Apply a confirmed change: persist it and mirror it on the row.</summary>
	private static void ApplyToggle(bool on)
	{
		try
		{
			bool written = ConfigFile.Write(on);
			Diagnostics.Info($"AUTO row: confirmed -> autoplay={(on ? 1 : 0)} (config {(written ? "written" : "NOT written")})");
			Current?.Apply(on);
			ReassertPanel();
		}
		catch (Exception e)
		{
			NoteFailure("applying the confirmed switch: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// 1.5.0 moved the settings screen to LayerCanvasSettingsGameplayPanel.  Its
	/// assist-mode row is a LayerCanvasSettingsSegmentedSelector (field _XWA), with the
	/// left option = off and the right option = on.  Take the same row over there.
	/// </summary>
	internal static void SyncFromNewPanel(IntPtr panel)
	{
		try
		{
			if (!Config.Enabled || !Config.SettingsRow)
			{
				RestoreAllHijacked("settings row disabled");
				return;
			}
			if (!Memory.LooksLikeObject(panel))
			{
				return;
			}
			// scene.name on this prefab is a hashed asset name; use the scene transition
			// name tracked by Hooks (TitleSceneV2 / HubScene / ...).
			string sceneName = Hooks.CurrentScene;
			if (string.IsNullOrEmpty(sceneName))
			{
				sceneName = new Component(panel).gameObject.scene.IsValid() ? new Component(panel).gameObject.scene.name : null;
			}
			PruneDeadHijacked();
			// TitleSceneV2 must never keep independent-switch callbacks. Restore any
			// still-live selectors (including cached panels from another scene).
			if (sceneName == "TitleSceneV2")
			{
				RestoreAllHijacked("TitleSceneV2 keeps the original assist switch");
				return;
			}
			LayerCanvasSettingsSegmentedSelector selector = FindAssistSelector(panel);
			if (selector == null)
			{
				Diagnostics.Verbose("AUTO row: new settings panel has no assist selector");
				return;
			}
			EnsureSelectorHijacked(selector);
			ApplyPanelTo(selector, Config.Autoplay);
			Diagnostics.Info($"AUTO row: synced - autoplay={(Config.Autoplay ? 1 : 0)} from {Config.Path} (LayerCanvasSettingsGameplayPanel, scene={sceneName ?? "?"})");
		}
		catch (Exception e)
		{
			NoteFailure("new settings panel takeover failed: " + Diagnostics.Describe(e));
		}
	}

	private static void EnsureSelectorHijacked(LayerCanvasSettingsSegmentedSelector selector)
	{
		if (selector == null || (UnityEngine.Object)(object)selector == (UnityEngine.Object)null)
		{
			return;
		}
		IntPtr key = selector.Pointer;
		EnsureOurActions();
		Il2CppSystem.Action curLeft = selector.OnLeftPressed;
		Il2CppSystem.Action curRight = selector.OnRightPressed;
		if (!_hijacked.TryGetValue(key, out HijackEntry entry) || entry.Row == null)
		{
			// Never record our own delegate as "original" if a previous entry leaked.
			if (IsOurAction(curLeft, _newPanelOff) || IsOurAction(curRight, _newPanelOn))
			{
				return;
			}
			entry = new HijackEntry { Row = selector, OrigLeft = curLeft, OrigRight = curRight };
			_hijacked[key] = entry;
		}
		else
		{
			// Pooled list rows get their callbacks reassigned on every rebuild/rebind.
			// Adopt the game's newest callback as the original before re-attaching ours,
			// so restore never writes back a stale closure from another row.
			if (!IsOurAction(curLeft, _newPanelOff))
			{
				entry.OrigLeft = curLeft;
			}
			if (!IsOurAction(curRight, _newPanelOn))
			{
				entry.OrigRight = curRight;
			}
		}
		if (!IsOurAction(curLeft, _newPanelOff))
		{
			selector.OnLeftPressed = _newPanelOff;
		}
		if (!IsOurAction(curRight, _newPanelOn))
		{
			selector.OnRightPressed = _newPanelOn;
		}
	}

	private static void EnsureOurActions()
	{
		if (_newPanelOff == null)
		{
			_newPanelOff = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
				(Delegate)new Action(OnNewPanelLeft));
			_newPanelOn = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(
				(Delegate)new Action(OnNewPanelRight));
		}
	}

	private static bool IsOurAction(Il2CppSystem.Action candidate, Il2CppSystem.Action ours)
	{
		return candidate != null && ours != null && candidate.Pointer == ours.Pointer;
	}

	private static void RestoreOneHijacked(HijackEntry entry)
	{
		if (entry == null || entry.Row == null || (UnityEngine.Object)(object)entry.Row == (UnityEngine.Object)null)
		{
			return;
		}
		try
		{
			// Only overwrite the callback if it is still ours; never clobber a newer
			// callback assigned by the game itself.
			if (IsOurAction(entry.Row.OnLeftPressed, _newPanelOff))
			{
				entry.Row.OnLeftPressed = entry.OrigLeft;
			}
			if (IsOurAction(entry.Row.OnRightPressed, _newPanelOn))
			{
				entry.Row.OnRightPressed = entry.OrigRight;
			}
		}
		catch (Exception e)
		{
			NoteFailure("restoring settings row callbacks failed: " + Diagnostics.Describe(e));
		}
	}

	private static void RestoreAllHijacked(string reason)
	{
		if (_hijacked.Count == 0)
		{
			return;
		}
		foreach (HijackEntry entry in _hijacked.Values)
		{
			RestoreOneHijacked(entry);
		}
		_hijacked.Clear();
		Diagnostics.Info("AUTO row: handed the new settings row back (" + reason + ")");
	}

	private static void PruneDeadHijacked()
	{
		List<IntPtr> dead = null;
		foreach (KeyValuePair<IntPtr, HijackEntry> kv in _hijacked)
		{
			if (kv.Value.Row == null || (UnityEngine.Object)(object)kv.Value.Row == (UnityEngine.Object)null)
			{
				dead ??= new List<IntPtr>();
				dead.Add(kv.Key);
			}
		}
		if (dead != null)
		{
			foreach (IntPtr key in dead)
			{
				_hijacked.Remove(key);
			}
		}
	}

	internal static void ReassertPanel()
	{
		if (!Config.Enabled || !Config.SettingsRow)
		{
			if (_hijacked.Count > 0)
			{
				RestoreAllHijacked("settings row disabled");
			}
			return;
		}
		if (Hooks.CurrentScene == "TitleSceneV2")
		{
			if (_hijacked.Count > 0)
			{
				RestoreAllHijacked("TitleSceneV2");
			}
			return;
		}
		PruneDeadHijacked();
		List<IntPtr> release = null;
		foreach (KeyValuePair<IntPtr, HijackEntry> kv in _hijacked)
		{
			try
			{
				LayerCanvasSettingsSegmentedSelector sel = kv.Value.Row;
				if (sel == null || (UnityEngine.Object)(object)sel == (UnityEngine.Object)null || !sel.gameObject.activeInHierarchy)
				{
					continue;
				}
				// Pooled list widgets are recycled between settings rows: if this selector
				// no longer displays the assist row's title, hand it back instead of turning
				// an unrelated row (e.g. mirror mode) into an AutoPlay switch.
				if (!IsAssistRowSelector(sel))
				{
					RestoreOneHijacked(kv.Value);
					release ??= new List<IntPtr>();
					release.Add(kv.Key);
					continue;
				}
				EnsureSelectorHijacked(sel);
				ApplyPanelTo(sel, Config.Autoplay);
			}
			catch (Exception e)
			{
				NoteFailure("reasserting the new settings row: " + Diagnostics.Describe(e));
			}
		}
		if (release != null)
		{
			foreach (IntPtr k in release) _hijacked.Remove(k);
		}
	}

	/// <summary>Whether the game's saved assist mode is currently on.</summary>
	internal static bool GameAssistMode()
	{
		try
		{
			_l._qI access = _l._qI._gOb;
			return access != null && access._yAb();
		}
		catch
		{
			return false;
		}
	}

	private static LayerCanvasSettingsSegmentedSelector FindAssistSelector(IntPtr panel)
	{
		GameObject root = new Component(panel).gameObject;
		if ((UnityEngine.Object)(object)root == (UnityEngine.Object)null)
		{
			return null;
		}
		Il2CppReferenceArray<Component> components = root.GetComponentsInChildren(
			Il2CppType.Of<LayerCanvasSettingsSegmentedSelector>(), true);
		if (components == null)
		{
			return null;
		}
		foreach (Component item in (Il2CppArrayBase<Component>)(object)components)
		{
			if ((UnityEngine.Object)(object)item == (UnityEngine.Object)null)
			{
				continue;
			}
			LayerCanvasSettingsSegmentedSelector selector =
				new LayerCanvasSettingsSegmentedSelector(((Il2CppObjectBase)item).Pointer);
			Il2CppReferenceArray<Lowiro.LayerCanvas.TextNode> nodes = selector.titleText;
			if (nodes == null)
			{
				continue;
			}
			for (int i = 0; i < nodes.Length; i++)
			{
				Lowiro.LayerCanvas.TextNode node = nodes[i];
				if ((UnityEngine.Object)(object)node == (UnityEngine.Object)null)
				{
					continue;
				}
				string text = null;
				try
				{
					text = node.Text.ToString();
				}
				catch
				{
					text = node.text;
				}
				string localizedKey1400 = null;
				try { localizedKey1400 = Str.Strings.Get((Str.Strings.Key)1400); } catch { }
				if (SettingsRowLogic.IsAssistRowTitle(text, TextOverrides.RowTitle, localizedKey1400))
				{
					return selector;
				}
				Diagnostics.Verbose($"AUTO row: segmented selector title = '{text ?? "<null>"}'");
			}
		}
		Diagnostics.Verbose($"AUTO row: scanned {components.Length} component(s), no assist selector matched");
		return null;
	}

	/// <summary>
	/// Whether a tracked selector still displays the assist-mode title. Pooling in the
	/// list view reuses selector instances for other rows; a title mismatch means the
	/// widget no longer represents our row and must not keep our callbacks.
	/// </summary>
	private static bool IsAssistRowSelector(LayerCanvasSettingsSegmentedSelector selector)
	{
		try
		{
			Il2CppReferenceArray<Lowiro.LayerCanvas.TextNode> nodes = selector.titleText;
			if (nodes == null || nodes.Length == 0) return true; // cannot tell: do not thrash callbacks
			string localizedKey1400 = null;
			try { localizedKey1400 = Str.Strings.Get((Str.Strings.Key)1400); } catch { }
			int nonNull = 0;
			for (int i = 0; i < nodes.Length; i++)
			{
				Lowiro.LayerCanvas.TextNode node = nodes[i];
				if (node == null || (UnityEngine.Object)(object)node == (UnityEngine.Object)null) continue;
				string text = null;
				try { text = node.Text.ToString(); } catch { try { text = node.text; } catch { } }
				if (string.IsNullOrEmpty(text)) continue;
				nonNull++;
				if (SettingsRowLogic.IsAssistRowTitle(text, TextOverrides.RowTitle, localizedKey1400))
				{
					return true;
				}
			}
			return nonNull == 0;
		}
		catch
		{
			return true; // conservative on read error: keep current state for this tick
		}
	}

	private static void ApplyPanelTo(LayerCanvasSettingsSegmentedSelector selector, bool on)
	{
		try
		{
			if (selector == null || (UnityEngine.Object)(object)selector == (UnityEngine.Object)null)
			{
				return;
			}
			bool assist = GameAssistMode();
			selector._rPA(!assist, (assist || on) ? LayerCanvasSettingsSegmentedSelector._Cg._yzA : LayerCanvasSettingsSegmentedSelector._Cg._XzA);
		}
		catch (Exception e)
		{
			NoteFailure("applying the new settings row: " + Diagnostics.Describe(e));
		}
	}

	private static void OnNewPanelLeft()
	{
		HandleNewPanelPress(false);
	}

	private static void OnNewPanelRight()
	{
		HandleNewPanelPress(true);
	}

	private static void HandleNewPanelPress(bool on)
	{
		if (!Config.Enabled || GameAssistMode())
		{
			ReassertPanel();
			return;
		}
		ReassertPanel();
		if (on == Config.Autoplay || _confirming)
		{
			return;
		}
		ConfirmToggle(on);
	}

	internal static bool IsHijacked(IntPtr selector)
	{
		return _hijacked.ContainsKey(selector);
	}

	/// <summary>
	/// Whether a settings row selector belongs to our independent AutoPlay row
	/// (as opposed to TitleSceneV2's original assist switch).
	/// </summary>
	internal static bool IsIndependentRowSelector(IntPtr selector)
	{
		return SettingsRowLogic.ShouldOwnIndependentRow(Config.Enabled, Config.SettingsRow, Hooks.CurrentScene)
			&& IsHijacked(selector);
	}

	/// <summary>
	/// Whether a LayerGroup belongs to the row of one of our hijacked selectors.
	/// Used by the tooltip detour so other settings rows (or TitleSceneV2) are untouched.
	/// </summary>
	internal static bool IsHijackedGroup(IntPtr group)
	{
		if (group == IntPtr.Zero || _hijacked.Count == 0 || !Memory.LooksLikeObject(group))
		{
			return false;
		}
		try
		{
			Il2CppArrayBase<LayerCanvasSettingsSegmentedSelector> selectors =
				new Component(group).GetComponentsInChildren<LayerCanvasSettingsSegmentedSelector>();
			if (selectors != null)
			{
				foreach (LayerCanvasSettingsSegmentedSelector sel in selectors)
				{
					if (sel != null && (UnityEngine.Object)(object)sel != (UnityEngine.Object)null
						&& IsHijacked(sel.Pointer))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static AssistRow TryTakeOver(IntPtr panel, IntPtr row)
	{
		if (!Resolve())
		{
			NoteFailure("the row calls could not be resolved; nothing was taken over");
			return null;
		}
		if (!Hooks.AttachBarValueChanged())
		{
			NoteFailure("the row option handler could not be hooked; the row is the game's");
			return null;
		}
		AssistRow assistRow = (Current = new AssistRow(panel, row));
		Diagnostics.Info($"AUTO row: took over the assist row @0x{row.ToInt64():X} as '{RowLabel}' in section '{SectionLabel}' " + "(the assist setting is frozen from here on)");
		assistRow.RetitleHeadings();
		assistRow.CollectDescriptions();
		return assistRow;
	}

	internal static void Unload()
	{
		Release("the mod is unloading");
		RestoreAllHijacked("plugin unloading");
	}

	private static void Release(string evidence)
	{
		AssistRow current = Current;
		if (current != null)
		{
			Current = null;
			Hooks.DetachBarValueChanged();
			current.RestoreAll();
			current._descriptions.Clear();
			current._headings.Clear();
			Tooltip.Forget();
			Diagnostics.Info("AUTO row: handed the row back to the game (" + evidence + ")");
		}
	}
	private void RetitleHeadings()
	{
		try
		{
			Transform parent = new Component(_row).transform.parent;
			if ((UnityEngine.Object)(object)parent == (UnityEngine.Object)null)
			{
				return;
			}
			Transform val = parent;
			for (int i = 0; i < 2; i++)
			{
				if (!((UnityEngine.Object)(object)val != (UnityEngine.Object)null))
				{
					break;
				}
				int childCount = val.childCount;
				int num = 0;
				for (int j = 0; j < childCount; j++)
				{
					Transform child = val.GetChild(j);
					if (!((UnityEngine.Object)(object)child == (UnityEngine.Object)null))
					{
						string name = ((UnityEngine.Object)child).name;
						if (name != null && name.IndexOf("title", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							num += SetAllTexts(((Component)child).gameObject, SectionLabel, name, _headings);
						}
					}
				}
				Diagnostics.Verbose($"AUTO row: heading search at '{((UnityEngine.Object)val).name}' ({childCount} children): {num} text(s) retitled");
				val = val.parent;
			}
		}
		catch (Exception e)
		{
			NoteFailure("retitling the surroundings: " + Diagnostics.Describe(e));
		}
	}

	private void CollectDescriptions()
	{
		WalkForDescriptions(new Component(_row).transform);
	}

	private void WalkForDescriptions(Transform t)
	{
		if ((UnityEngine.Object)(object)t == (UnityEngine.Object)null)
		{
			return;
		}
		string name = ((UnityEngine.Object)t).name;
		if (name != null && name.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			int value = SetAllTexts(((Component)t).gameObject, DescriptionLabel, name, _descriptions);
			Diagnostics.Verbose($"AUTO row: '{name}' will be kept saying '{DescriptionLabel}' ({value} text(s))");
		}
		else
		{
			int childCount = t.childCount;
			for (int i = 0; i < childCount; i++)
			{
				WalkForDescriptions(t.GetChild(i));
			}
		}
	}
	private void KeepDescription()
	{
		if (_descriptions.Count == 0)
		{
			return;
		}
		try
		{
			WriteAll(_descriptions, DescriptionLabel);
		}
		catch (Exception e)
		{
			NoteFailure("keeping the description text: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// What this mod last wrote into a widget.  Used to skip rewriting the same string every
	/// frame: each write dirties the mesh, and the tooltip path runs from LateUpdate.
	/// </summary>
	private static readonly Dictionary<IntPtr, string> Written = new Dictionary<IntPtr, string>();
	/// <summary>When the font of a widget was last verified, in milliseconds.</summary>
	private static readonly Dictionary<IntPtr, long> FontChecked = new Dictionary<IntPtr, long>();
	/// <summary>When the row was taken over; the font needs forcing while the game is
	/// still bringing its font sets up.</summary>
	private static long _takenAt;

	/// <summary>How long after takeover the font is re-rasterised unconditionally.</summary>
	/// <summary>How long after takeover the font is re-rasterised unconditionally.  Generous
	/// on purpose: it covers the game switching to its CJK locale after the page appears.</summary>
	private const long FontSettleMs = 30000L;

	/// <summary>Re-verify a widget's font at most this often.</summary>
	/// <summary>Steady-state font re-check interval.  Short enough that a rebuild by
	/// the game is corrected within a few frames, long enough not to matter per frame.</summary>
	private const long FontCheckIntervalMs = 250L;

	private static bool AlreadyWritten(IntPtr fastText, string text)
	{
		return Written.TryGetValue(fastText, out string value) && value == text;
	}

	/// <summary>
	/// Whether the object behind this pointer is still a live Unity object.  Checking
	/// the pointer's shape is not enough: a destroyed widget still looks like an object
	/// in memory, but writing it is undefined behaviour.
	/// </summary>
	private static bool Alive(IntPtr pointer)
	{
		if (!Memory.LooksLikeObject(pointer))
		{
			return false;
		}
		try
		{
			return (UnityEngine.Object)(object)new Component(pointer).gameObject != (UnityEngine.Object)null;
		}
		catch
		{
			return false;
		}
	}

	private static void RememberWritten(IntPtr fastText, string text)
	{
		Written[fastText] = text;
	}
	private void WriteAll(List<IntPtr> texts, string text)
	{
		IntPtr str = IL2CPP.ManagedStringToIl2Cpp(text);
		foreach (IntPtr text2 in texts)
		{
			if (Memory.LooksLikeObject(text2))
			{
				if (AlreadyWritten(text2, text))
				{
					// Text is already correct; check the font occasionally rather than every
					// frame, and immediately whenever it is on the wrong family.
					long nowMs = Environment.TickCount64;
					if (FontChecked.TryGetValue(text2, out long checkedAt)
						&& nowMs - checkedAt < FontCheckIntervalMs)
					{
						continue;
					}
					FontChecked[text2] = nowMs;
					bool settling = _takenAt != 0 && nowMs - _takenAt < FontSettleMs;
					// While the game is still loading its font sets, re-rasterise even when the
					// localization already matches - that is what makes a cold start render
					// correctly before the first hover.
					FontFix.Apply(text2, settling);
					continue;
				}
				_setText(text2, str, 0);
				RememberWritten(text2, text);
				// Same font problem as the row title: without this the description
				// renders with the Unset subset and silently drops characters.
				FontFix.Apply(text2);
			}
		}
	}

	private int SetAllTexts(GameObject go, string text, string label, List<IntPtr> keep = null)
	{
		IntPtr str = IL2CPP.ManagedStringToIl2Cpp(text);
		int num = 0;
		int num2 = 0;
		try
		{
			Il2CppReferenceArray<Component> componentsInChildren = go.GetComponentsInChildren(Il2CppType.Of<InteropFastText>(), true);
			if (componentsInChildren != null)
			{
				foreach (Component item in (Il2CppArrayBase<Component>)(object)componentsInChildren)
				{
					if (!((UnityEngine.Object)(object)item == (UnityEngine.Object)null))
					{
						num2++;
						if (SaveAndSet(((Il2CppObjectBase)item).Pointer, str))
						{
							num++;
						}
						if (keep != null && !keep.Contains(((Il2CppObjectBase)item).Pointer))
						{
							keep.Add(((Il2CppObjectBase)item).Pointer);
						}
						int value = Memory.I32(((Il2CppObjectBase)item).Pointer + SettingsOffsets.FastText_TextParameters);
						Diagnostics.Verbose($"AUTO row:   '{NameOf(item)}' key={value} -> '{text}'");
					}
				}
			}
		}
		catch (Exception e)
		{
			NoteFailure("GetComponentsInChildren<FastText> on '" + label + "': " + Diagnostics.Describe(e));
		}
		if (num2 == 0)
		{
			Diagnostics.Verbose("AUTO row:   '" + label + "' has no FastText under it");
		}
		return num;
	}

	private bool SaveAndSet(IntPtr fastText, IntPtr str)
	{
		try
		{
			Remember(fastText);
			_setText(fastText, str, 0);
			// The widget still carries the game's "Unset" font family, whose subset is
			// missing several of the characters this mod writes; point it at a family
			// that covers them before the player ever sees a blank glyph.
			FontFix.Apply(fastText);
			return true;
		}
		catch (Exception e)
		{
			NoteFailure("set text: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private void Remember(IntPtr fastText)
	{
		if (!Alive(fastText))
		{
			// A destroyed widget's bytes are not worth saving, and reading them is not safe.
			return;
		}
		foreach (SavedText item in _saved)
		{
			if (item.Text == fastText || !Alive(fastText))
			{
				return;
			}
		}
		byte[] array = new byte[SettingsOffsets.TextParameters_Size];
		Marshal.Copy(fastText + SettingsOffsets.FastText_TextParameters, array, 0, array.Length);
		_saved.Add(new SavedText
		{
			Text = fastText,
			Parameters = array
		});
	}

	private unsafe void RestoreAll()
	{
		if (_saved.Count == 0)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		foreach (SavedText item in _saved)
		{
			if (!Alive(item.Text))
			{
				// Destroyed with the page.  Its memory is not ours any more.
				num2++;
				continue;
			}
			try
			{
				Marshal.Copy(item.Parameters, 0, item.Text + SettingsOffsets.FastText_TextParameters, item.Parameters.Length);
				fixed (byte* parameters = item.Parameters)
				{
					_setTextParameters(item.Text, (IntPtr)parameters, 0);
				}
				num++;
			}
			catch (Exception e)
			{
				NoteFailure("restore text: " + Diagnostics.Describe(e));
			}
		}
		_saved.Clear();
		Diagnostics.Verbose($"AUTO row: handed back {num} text(s)");
	}

	private void Apply(bool on)
	{
		if (!Alive(_row))
		{
			return;
		}
		try
		{
			_setValue(_row, 1, IntPtr.Zero);
			_select(_row, on ? 1 : 0, IntPtr.Zero);
		}
		catch (Exception e)
		{
			NoteFailure("apply failed: " + Diagnostics.Describe(e));
		}
	}

	private static bool FlagsContain(IntPtr flags, int value)
	{
		if (!Memory.LooksLikeObject(flags))
		{
			return false;
		}
		int num = Memory.I32(flags + 24);
		if (num <= 0 || num > 64)
		{
			return false;
		}
		IntPtr intPtr = flags + 32;
		for (int i = 0; i < num; i++)
		{
			if (Memory.I32(intPtr + i * 4) == value)
			{
				return true;
			}
		}
		return false;
	}

	private static string FlagsText(IntPtr flags)
	{
		if (!Memory.LooksLikeObject(flags))
		{
			return "flags=<unreadable>";
		}
		int num = Memory.I32(flags + 24);
		if (num <= 0 || num > 64)
		{
			return $"flags=<implausible length {num}>";
		}
		IntPtr intPtr = flags + 32;
		StringBuilder stringBuilder = new StringBuilder("flags=[");
		for (int i = 0; i < num; i++)
		{
			if (i > 0)
			{
				stringBuilder.Append(',');
			}
			stringBuilder.Append(Memory.I32(intPtr + i * 4));
		}
		return stringBuilder.Append(']').ToString();
	}

	private static bool IsUnavailable(IntPtr row, out string why)
	{
		bool flag = false;
		try
		{
			flag = new Component(row).gameObject.activeInHierarchy;
		}
		catch (Exception e)
		{
			NoteFailure("reading the row's active state: " + Diagnostics.Describe(e));
		}
		bool flag2 = SubObjectActive(row, SettingsOffsets.Bar_DisabledElements);
		bool flag3 = SubObjectActive(row, SettingsOffsets.Bar_ActiveElements);
		why = $"live={flag} disabledVisual={flag2} activeVisual={flag3}";
		return !flag || (flag2 && !flag3);
	}

	private static bool SubObjectActive(IntPtr row, int offset)
	{
		try
		{
			IntPtr intPtr = Memory.Ptr(row + offset);
			if (!Memory.LooksLikeObject(intPtr))
			{
				return false;
			}
			GameObject gameObject = new Component(intPtr).gameObject;
			return (UnityEngine.Object)(object)gameObject != (UnityEngine.Object)null && gameObject.activeSelf;
		}
		catch
		{
			return false;
		}
	}

	private bool PageIsUp()
	{
		if (!Memory.LooksLikeObject(_panel))
		{
			return false;
		}
		try
		{
			GameObject gameObject = new Component(_panel).gameObject;
			if ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null || !gameObject.activeInHierarchy)
			{
				return false;
			}
			// The row can be rebuilt when the page is; a dead row must not be used.
			return Alive(_row);
		}
		catch
		{
			return false;
		}
	}

	private static bool Resolve()
	{
		if (_resolved)
		{
			return _select != null && _setValue != null && _setText != null && _setTextParameters != null;
		}
		_resolved = true;
		IntPtr intPtr = MethodResolver.ByName("UiSettingsMultiselectorBar", "_xG", 7152784L);
		IntPtr intPtr2 = MethodResolver.ByName("UiSettingsMultiselectorBar", "_YG", 7151728L);
		IntPtr intPtr3 = MethodResolver.BySignature("FastText", "SetTextNonLocalized", "System.String", 4385104L, "FastText.SetTextNonLocalized(string)");
		IntPtr intPtr4 = MethodResolver.BySignature("FastText", "SetText", "Str.TextParameters", 4385712L, "FastText.SetText(in TextParameters)");
		if (intPtr != IntPtr.Zero)
		{
			_select = Marshal.GetDelegateForFunctionPointer<BarIndexFn>(intPtr);
		}
		if (intPtr2 != IntPtr.Zero)
		{
			_setValue = Marshal.GetDelegateForFunctionPointer<BarValueFn>(intPtr2);
		}
		if (intPtr3 != IntPtr.Zero)
		{
			_setText = Marshal.GetDelegateForFunctionPointer<TextNonLocalizedFn>(intPtr3);
		}
		if (intPtr4 != IntPtr.Zero)
		{
			_setTextParameters = Marshal.GetDelegateForFunctionPointer<SetTextParametersFn>(intPtr4);
		}
		return _select != null && _setValue != null && _setText != null && _setTextParameters != null;
	}

	private static string NameOf(Component c)
	{
		try
		{
			GameObject gameObject = c.gameObject;
			return ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null) ? "?" : ((UnityEngine.Object)gameObject).name;
		}
		catch
		{
			return "?";
		}
	}

	[Conditional("DEBUG")]
	private static void NoteFailure(string what)
	{
		_failures++;
		if (_failures <= 5)
		{
			Diagnostics.Warn("AUTO row: " + what);
		}
	}

	[Conditional("DEBUG")]
	internal static void NotePressFailure(Exception e)
	{
		NoteFailure("press threw, the page will handle it: " + Diagnostics.Describe(e));
	}
}
