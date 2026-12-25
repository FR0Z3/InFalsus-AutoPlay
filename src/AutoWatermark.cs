using System;
using ifapp.Game.Scenes;
using ifapp.Game.Scenes.Game;
using UnityEngine;

namespace InFalsusAutoPlay;

internal static class AutoWatermark
{
	private const string WatermarkName = "AutoPlayWatermark";
	private static GameObject _clone;
	private static int _logCount;

	internal static void OnFrame(bool writing, IntPtr trackPtr)
	{
		if (!Config.Enabled || !Config.Watermark || !writing)
		{
			Hide();
			return;
		}
		try
		{
			if (_clone != null && (UnityEngine.Object)(object)_clone == (UnityEngine.Object)null)
			{
				_clone = null;
			}
			if (_clone == null)
			{
				Create(trackPtr);
			}
			if (_clone != null)
			{
				// Keep the clone's own GameObject active (never touch ancestor settings panels/transitions).
				if (!_clone.activeSelf) _clone.SetActive(true);
			}
		}
		catch (Exception e)
		{
			if (_logCount < 6)
			{
				_logCount++;
				Diagnostics.Warn("watermark error: " + Diagnostics.Describe(e));
			}
		}
	}

	private static void Create(IntPtr trackPtr)
	{
		if (!Memory.LooksLikeObject(trackPtr))
		{
			Log("watermark: trackPtr not a live object yet");
			return;
		}
		var track = new Track(trackPtr);

		// Find GameScene component by walking up from Track's GameObject and its scene roots
		// (do NOT filter by Unity scene.name: scene names in SceneManager are hashed asset names).
		GameScene gameScene = null;
		Transform t = track.transform;
		var gsType = Il2CppInterop.Runtime.Il2CppType.Of<GameScene>();
		while (t != null && gameScene == null)
		{
			Component comp = t.gameObject.GetComponent(gsType);
			if (comp != null) gameScene = new GameScene(comp.Pointer);
			t = t.parent;
		}
		if (gameScene == null)
		{
			var scene = track.gameObject.scene;
			if (scene.IsValid())
			{
				GameObject[] roots = scene.GetRootGameObjects();
				for (int i = 0; i < roots.Length && gameScene == null; i++)
				{
					if (roots[i] == null) continue;
					var comps = roots[i].GetComponentsInChildren(gsType, true);
					if (comps != null && comps.Length > 0 && comps[0] != null)
					{
						gameScene = new GameScene(comps[0].Pointer);
					}
				}
				if (_logCount < 6)
				{
					Log($"watermark: looked in scene '{scene.name}' ({roots.Length} roots), gameScene found={gameScene != null}");
				}
			}
		}

		if (gameScene == null)
		{
			Log("watermark: GameScene component not found from Track hierarchy");
			return;
		}

		// Pick fpsCount (independent HUD text rarely shown in normal play) or comboText; fall back to any FastText under GameScene.
		FastText.FastText template = gameScene.fpsCount != null ? gameScene.fpsCount : gameScene.comboText;
		if (template == null)
		{
			var fts = gameScene.gameObject.GetComponentsInChildren(Il2CppInterop.Runtime.Il2CppType.Of<FastText.FastText>(), true);
			if (fts != null && fts.Length > 0 && fts[0] != null) template = new FastText.FastText(fts[0].Pointer);
		}
		if (template == null)
		{
			Log("watermark: GameScene has no FastText fields available");
			return;
		}

		Transform parent = template.transform.parent;
		if (parent == null)
		{
			Log("watermark: template has no parent Transform");
			return;
		}

		Transform existing = parent.Find(WatermarkName);
		if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

		// Ensure parent chain is visible (fpsCount itself may be inactive, so we place the clone as its sibling).
		Transform chain = parent;
		while (chain != null)
		{
			if (!chain.gameObject.activeSelf) chain.gameObject.SetActive(true);
			chain = chain.parent;
		}

		GameObject go = (GameObject)UnityEngine.Object.Instantiate(template.gameObject, parent);
		go.name = WatermarkName;
		go.transform.localRotation = Quaternion.identity;

		// Put clone at a clean position relative to template's native parent coordinates:
		// if template is fpsCount (often corner), offset toward top-centre of the playfield using Track's skyCursor position reference.
		Vector3 localPos = template.transform.localPosition;
		// Use parent space Y of skyCursor if available, otherwise lift above template.
		Transform skyCursor = track.skyCursor;
		if (skyCursor != null)
		{
			// Convert skyCursor world position to parent's local space, then lift it up.
			Vector3 cursorInParent = parent.InverseTransformPoint(skyCursor.position);
			go.transform.localPosition = new Vector3(cursorInParent.x, cursorInParent.y + 2.5f, localPos.z);
		}
		else
		{
			go.transform.localPosition = new Vector3(localPos.x, localPos.y + 1.5f, localPos.z);
		}

		var ownFt = go.GetComponent(Il2CppInterop.Runtime.Il2CppType.Of<FastText.FastText>());
		if (ownFt == null)
		{
			UnityEngine.Object.Destroy(go);
			Log("watermark: clone root has no FastText component");
			return;
		}
		var ft = new FastText.FastText(ownFt.Pointer);
		float baseSize = ft.fontSize;
		if (baseSize <= 0.01f) baseSize = 1f;
		ft.targetLocalization = Str.Strings.Localization.English;
		ft.SetTextColor(new Color(0.45f, 0.85f, 1f, 0.85f), FastText.FastText.UpdateType.Default);
		ft.SetFontSize(Math.Max(0.3f, baseSize * 0.75f), FastText.FastText.UpdateType.Default);
		ft.SetTextNonLocalized("AUTOPLAY", FastText.FastText.UpdateType.Default);

		go.SetActive(true);
		_clone = go;
		Diagnostics.Info($"watermark: AUTOPLAY created template='{template.gameObject.name}' font={baseSize:F3} localScale={go.transform.localScale} localPos={go.transform.localPosition} activeInHierarchy={go.activeInHierarchy}");
	}

	private static void Log(string msg)
	{
		if (_logCount >= 6) return;
		_logCount++;
		Diagnostics.Warn(msg);
	}

	internal static void Unload()
	{
		try
		{
			if (_clone != null && (UnityEngine.Object)(object)_clone != (UnityEngine.Object)null)
			{
				UnityEngine.Object.Destroy(_clone);
			}
		}
		catch { }
		_clone = null;
	}

	private static void Hide()
	{
		try
		{
			if (_clone != null && (UnityEngine.Object)(object)_clone != (UnityEngine.Object)null && _clone.activeSelf)
			{
				_clone.SetActive(false);
			}
		}
		catch { }
	}
}
