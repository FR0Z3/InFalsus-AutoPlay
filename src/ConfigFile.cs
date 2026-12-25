#define DEBUG
using System;
using System.Collections.Generic;
using System.IO;

namespace InFalsusAutoPlay;

internal static class ConfigFile
{
	private const string Key = "autoplay";

	private const string NoScoreKey = "noscore";

	internal static void Initialize()
	{
		WarnIfLegacyConfig();
		if (File.Exists(Config.Path))
		{
			Load();
			// A config written by an older build has only `autoplay`.  The other keys are
			// read as defaults when absent, so the mod still behaves - but the file then
			// gives no hint that those options exist.
			Upgrade();
			ExplainSavings();
			return;
		}
		WriteFresh();
		Diagnostics.Info("wrote default config to " + Config.Path);
		ExplainSavings();
	}

	/// <summary>
	/// Append any known key the file does not have yet, leaving every existing line - and
	/// whatever the user set - untouched.  Without this the file stays as the older build
	/// wrote it, so the newer options exist but cannot be discovered from the file.
	/// </summary>
	private static void Upgrade()
	{
		try
		{
			string[] existing = File.ReadAllLines(Config.Path);
			bool hasAutoplay = false;
			bool hasEnabled = false;
			bool hasShowResults = false;
			bool hasSettingsRow = false;
			bool hasWatermark = false;
			bool hasMissGuard = false;
			bool hasLogDetailed = false;
			foreach (string raw in existing)
			{
				string trimmed = raw.Trim();
				if (trimmed.Length == 0 || trimmed[0] == '#')
				{
					continue;
				}
				int split = trimmed.IndexOf('=');
				if (split <= 0)
				{
					continue;
				}
				string name = trimmed.Substring(0, split).Trim();
				if (name.Equals("autoplay", StringComparison.OrdinalIgnoreCase))
				{
					hasAutoplay = true;
				}
				else if (name.Equals("enabled", StringComparison.OrdinalIgnoreCase))
				{
					hasEnabled = true;
				}
				else if (name.Equals("show_results", StringComparison.OrdinalIgnoreCase)
					|| name.Equals("showresults", StringComparison.OrdinalIgnoreCase))
				{
					hasShowResults = true;
				}
				else if (name.Equals("settings_row", StringComparison.OrdinalIgnoreCase)
					|| name.Equals("settingsrow", StringComparison.OrdinalIgnoreCase))
				{
					hasSettingsRow = true;
				}
				else if (name.Equals("watermark", StringComparison.OrdinalIgnoreCase))
				{
					hasWatermark = true;
				}
				else if (name.Equals("missguard", StringComparison.OrdinalIgnoreCase)
					|| name.Equals("miss_guard", StringComparison.OrdinalIgnoreCase))
				{
					hasMissGuard = true;
				}
				else if (name.Equals("log_detailed", StringComparison.OrdinalIgnoreCase)
					|| name.Equals("logdetailed", StringComparison.OrdinalIgnoreCase))
				{
					hasLogDetailed = true;
				}
			}
			if (hasEnabled && hasAutoplay && hasShowResults && hasSettingsRow && hasWatermark && hasMissGuard && hasLogDetailed)
			{
				return;
			}
			List<string> added = new List<string>();
			List<string> keys = new List<string>();
			if (!hasAutoplay)
			{
				added.Add("");
				added.Add(Line("autoplay", Config.Autoplay));
				keys.Add("autoplay");
			}
			if (!hasEnabled)
			{
				added.Add("");
				added.Add("# enabled=0 turns the whole mod off; 1 enables it.");
				added.Add(Line("enabled", Config.Enabled));
				keys.Add("enabled");
			}
			if (!hasShowResults)
			{
				added.Add("");
				added.Add("# show_results=1 shows the results screen after a run played by this mod.");
				added.Add("# The score is never saved and gameplay achievements never unlock either way.");
				added.Add(Line("show_results", Config.ShowResults));
				keys.Add("show_results");
			}
			if (!hasSettingsRow)
			{
				added.Add("");
				added.Add("# settings_row=1 lets the mod take over the settings page row it borrows");
				added.Add("# (the game's own \"assist mode\" switch); 0 leaves the page untouched.");
				added.Add(Line("settings_row", Config.SettingsRow));
				keys.Add("settings_row");
			}
			if (!hasLogDetailed)
			{
				added.Add("");
				added.Add("# log_detailed=1 adds the per-run summaries: the cost line, the verdict");
				added.Add("# tally, the scene transitions and the AutoPlay question. Off by default.");
				added.Add(Line("log_detailed", Config.LogDetailed));
				keys.Add("log_detailed");
			}
			if (!hasWatermark)
			{
				added.Add("");
				added.Add("# watermark=1 shows a small AUTOPLAY label in the play scene while autoplay is driving.");
				added.Add("# Set watermark=0 for clean, unlabelled preview footage.");
				added.Add(Line("watermark", Config.Watermark));
				keys.Add("watermark");
			}
			if (!hasMissGuard)
			{
				added.Add("");
				added.Add("# missguard is named the other way round from what it does:");
				added.Add("#   0 = intercept: any judgement that is not a critical EXACT becomes BREAK");
				added.Add("#   1 = keep: judgements are left exactly as the game scored them");
				added.Add("# A run that is EXACT everywhere is never touched (a full combo is still");
				added.Add("# possible), and a manual run is never intercepted either way.");
				added.Add(Line("missguard", Config.MissGuard));
				keys.Add("missguard");
			}
			string[] merged = new string[existing.Length + added.Count];
			Array.Copy(existing, merged, existing.Length);
			added.CopyTo(merged, existing.Length);
			File.WriteAllLines(Config.Path, merged);
			// Our own write: refresh the stamps so the change watch does not report it.
			_loadedStamp = Stamp();
			_lastSeenStamp = _loadedStamp;
			Diagnostics.Info($"config completed in place: added {string.Join(", ", keys.ToArray())} - existing lines kept as they were");
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not complete the config: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// The MelonLoader build read <c>UserData/InFalsusAutoPlay.cfg</c>.  That file is not
	/// picked up here, so without this the user's own settings would be replaced by
	/// defaults with nothing said about it.
	/// </summary>
	private static void WarnIfLegacyConfig()
	{
		try
		{
			if (!File.Exists(Config.LegacyPath) || File.Exists(Config.Path))
			{
				return;
			}
			Diagnostics.Warn("found a MelonLoader-era config that this build does not read: " + Config.LegacyPath);
			Diagnostics.Warn("move it to " + Config.Path + " to keep those settings; otherwise defaults are used.");
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not check for a legacy config: " + Diagnostics.Describe(e));
		}
	}

	/// <summary>
	/// A run played by this mod never reaches the save file and never unlocks a gameplay
	/// achievement - that is enforced unconditionally.  The only thing the config decides
	/// is whether the results screen appears, so state that once at startup.
	/// </summary>
	private static void ExplainSavings()
	{
		string guard = "runs played by this mod are not saved and unlock no gameplay achievements";
		if (Config.ShowResults)
		{
			Diagnostics.Load(guard + "; the results screen WILL be shown (show_results=1).");
		}
		else
		{
			Diagnostics.Load(guard + "; the game returns to the song list instead of the results screen "
				+ "(show_results=0). Set show_results=1 in " + Config.Path + " to see the results screen.");
		}
	}

	private static void ResetTextOverrides()
	{
		Config.TextDisabledLabel = null;
	}

	internal static void Load()
	{
		try
		{
			if (!File.Exists(Config.Path))
			{
				Config.Autoplay = Config.AutoplayDefault;
				Config.Enabled = Config.EnabledDefault;
				Config.ShowResults = Config.ShowResultsDefault;
				Config.SettingsRow = Config.SettingsRowDefault;
				Config.Watermark = Config.WatermarkDefault;
				Config.MissGuard = Config.MissGuardDefault;
				Config.LogDetailed = Config.LogDetailedDefault;
				Config.TextOverrides = Config.TextOverridesDefault;
				ResetTextOverrides();
				TextOverrides.Load();
				return;
			}
			string[] array = File.ReadAllLines(Config.Path);
			Config.Autoplay = Config.AutoplayDefault;
			Config.Enabled = Config.EnabledDefault;
			Config.ShowResults = Config.ShowResultsDefault;
			Config.SettingsRow = Config.SettingsRowDefault;
			Config.MissGuard = Config.MissGuardDefault;
			Config.LogDetailed = Config.LogDetailedDefault;
			Config.TextOverrides = Config.TextOverridesDefault;
			Config.Watermark = Config.WatermarkDefault;
			ResetTextOverrides();
			// If both spellings are present the new one wins, so look for it before the
			// legacy alias can act.
			bool sawShowResults = false;
			foreach (string probe in array)
			{
				string line = probe.Trim();
				if (line.Length == 0 || line[0] == '#')
				{
					continue;
				}
				int at = line.IndexOf('=');
				if (at <= 0)
				{
					continue;
				}
				string key = line.Substring(0, at).Trim();
				if (key.Equals("show_results", StringComparison.OrdinalIgnoreCase)
					|| key.Equals("showresults", StringComparison.OrdinalIgnoreCase))
				{
					sawShowResults = true;
					break;
				}
			}
			foreach (string text in array)
			{
				string text2 = text.Trim();
				if (text2.Length == 0 || text2[0] == '#')
				{
					continue;
				}
				int num = text2.IndexOf('=');
				if (num > 0)
				{
					string text3 = text2.Substring(0, num).Trim();
					string v = text2.Substring(num + 1).Trim();
					if (text3.Equals("autoplay", StringComparison.OrdinalIgnoreCase))
					{
						Config.Autoplay = Truthy(v);
					}
					else if (text3.Equals("enabled", StringComparison.OrdinalIgnoreCase))
					{
						Config.Enabled = Truthy(v);
					}
					else if (text3.Equals("show_results", StringComparison.OrdinalIgnoreCase)
						|| text3.Equals("showresults", StringComparison.OrdinalIgnoreCase))
					{
						Config.ShowResults = Truthy(v);
					}
					else if (text3.Equals("noscore", StringComparison.OrdinalIgnoreCase)
						&& !sawShowResults)
					{
						// Legacy alias: noscore=1 meant "do not save", i.e. do not show results either.
						// Ignored when the file also carries show_results, so the two cannot fight.
						Config.ShowResults = !Truthy(v);
					}
					else if (text3.Equals("settings_row", StringComparison.OrdinalIgnoreCase)
						|| text3.Equals("settingsrow", StringComparison.OrdinalIgnoreCase))
					{
						Config.SettingsRow = Truthy(v);
					}
					else if (text3.Equals("watermark", StringComparison.OrdinalIgnoreCase))
					{
						Config.Watermark = Truthy(v);
					}
					else if (text3.Equals("missguard", StringComparison.OrdinalIgnoreCase)
						|| text3.Equals("miss_guard", StringComparison.OrdinalIgnoreCase))
					{
						Config.MissGuard = Truthy(v);
					}
					else if (text3.Equals("log_detailed", StringComparison.OrdinalIgnoreCase)
						|| text3.Equals("logdetailed", StringComparison.OrdinalIgnoreCase))
					{
						Config.LogDetailed = Truthy(v);
					}
					else if (text3.Equals("text_overrides", StringComparison.OrdinalIgnoreCase)
						|| text3.Equals("textoverrides", StringComparison.OrdinalIgnoreCase))
					{
						Config.TextOverrides = Truthy(v);
					}
					else if (text3.Equals("text_disabled_label", StringComparison.OrdinalIgnoreCase))
					{
						Config.TextDisabledLabel = v;
					}
				}
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read config, keeping the settings in force: " + Diagnostics.Describe(e));
		}
		_loadedStamp = Stamp();
		_lastSeenStamp = _loadedStamp;
		TextOverrides.Load();
	}

	/// <summary>
	/// Identity of the config as it was when it was last read: mtime plus size.  Short
	/// enough to compare every second without reading the file.
	/// </summary>
	private static string _loadedStamp;

	private static string _lastSeenStamp;

	private static string Stamp()
	{
		try
		{
			if (!File.Exists(Config.Path))
			{
				return "missing";
			}
			FileInfo fileInfo = new FileInfo(Config.Path);
			return $"{fileInfo.LastWriteTimeUtc.Ticks}|{fileInfo.Length}";
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not stat the config: " + Diagnostics.Describe(e));
			return "unknown";
		}
	}

	/// <summary>
	/// The mod reads the config when a chart starts.  Editing the file while a chart is
	/// already running therefore has no effect on that chart - which looks like "the
	/// setting is ignored".  Say it once, at the moment the file changes.
	/// </summary>
	internal static void WatchForChange()
	{
		try
		{
			string text = Stamp();
			if (text == _lastSeenStamp)
			{
				return;
			}
			_lastSeenStamp = text;
			if (_loadedStamp == null || text == _loadedStamp)
			{
				return;
			}
			string changeTime = "unknown time";
			try
			{
				changeTime = File.GetLastWriteTime(Config.Path).ToString("HH:mm:ss");
			}
			catch
			{
			}
			Diagnostics.Warn($"config changed on disk ({changeTime}) - this chart started with {Config.Summary()}; takes effect from the next chart");
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not check the config for changes: " + Diagnostics.Describe(e));
		}
	}

	internal static bool Write(bool on)
	{
		Config.Autoplay = on;
		try
		{
			if (!File.Exists(Config.Path))
			{
				WriteFresh();
				return true;
			}
			string[] array = File.ReadAllLines(Config.Path);
			bool flag = false;
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].TrimStart();
				if (text.Length != 0 && text[0] != '#')
				{
					int num = text.IndexOf('=');
					if (num > 0 && text.Substring(0, num).Trim().Equals("autoplay", StringComparison.OrdinalIgnoreCase))
					{
						array[i] = Line("autoplay", on);
						flag = true;
					}
				}
			}
			if (!flag)
			{
				string[] array2 = new string[array.Length + 1];
				Array.Copy(array, array2, array.Length);
				array2[array.Length] = Line("autoplay", on);
				array = array2;
			}
			File.WriteAllLines(Config.Path, array);
			// We just wrote the file; without this the change watch would report our own
			// write back to the player as "you edited the config".
			_loadedStamp = Stamp();
			_lastSeenStamp = _loadedStamp;
			return true;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not write autoplay to the config: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private static void WriteFresh()
	{
		try
		{
			string directoryName = Path.GetDirectoryName(Config.Path);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string[] lines = new string[]
			{
				"# In Falsus Auto Play —— 配置",
				"#",
				"# 本 mod 的定位是「谱面预览」。由它演奏出的成绩永远不写入存档，",
				"# 也永远不会解锁打歌相关的成就 —— 这两条不是开关，是固定行为。",
				"",
				"# enabled=1 启用本 mod；0 = 完全不生效（不安装任何钩子）。",
				Line("enabled", Config.Enabled),
				"",
				"# autoplay=1 开启自动演奏（进入谱面前会弹出确认框，可选本次自动或手动）；",
				"# autoplay=0 关闭自动演奏，点开始直接以手动模式游玩。",
				Line("autoplay", Config.Autoplay),
				"",
				"# show_results=1 自动演奏完成后正常进入结算界面（成绩与奖励仍不会写入存档）；",
				"# show_results=0 演示完成后跳过结算界面，直接返回选歌界面。",
				Line("show_results", Config.ShowResults),
				"",
				"# settings_row=1 接管设置页中借用的「辅助模式」行作为自动演奏开关；",
				"# settings_row=0 不修改设置页，只由本配置文件控制 autoplay。",
				Line("settings_row", Config.SettingsRow),
				"",
				"# watermark=1 在自动演奏接管时于画面左下角显示 AUTOPLAY 小水印；0 = 不显示。",
				Line("watermark", Config.Watermark),
				"",
				"# 判定守卫（注意：0 才是开启拦截，1 是不拦截）：",
				"#   0 = 非 critical EXACT 的判定改写为 BREAK（防止预览打出 Full Combo / All Perfect 误导观众）；",
				"#   1 = 完全按实际点击判定，不拦截。只对自动演奏接管的一局生效，手动演奏绝不拦截。",
				Line("missguard", Config.MissGuard),
				"",
				"# log_detailed=1 在日志中记录每局判定汇总与场景切换摘要；0 = 安静模式。",
				Line("log_detailed", Config.LogDetailed),
				"",
				"# text_overrides=1 使用插件内置的中文设置行标题/说明及开启/关闭确认弹窗文案（英文界面自动使用英文文案）；",
				"# text_overrides=0 不替换上述文案。结算页的「自动演奏结果」标识不受此项影响。",
				Line("text_overrides", Config.TextOverrides),
				"",
				"# 结算页 key 1401 标签文本覆盖（留空则使用插件内置文案）。",
				"text_disabled_label=",
			};
			File.WriteAllLines(Config.Path, lines);
			_loadedStamp = Stamp();
			_lastSeenStamp = _loadedStamp;
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not write config: " + Diagnostics.Describe(e));
		}
	}

	private static string Line(string key, bool on)
	{
		return $"{key}={(on ? 1 : 0)}";
	}

	private static bool Truthy(string v)
	{
		return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase);
	}
}
