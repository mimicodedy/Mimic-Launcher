using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class HubSettings
	{
		private const string BuiltInSgdbKey = "574620fca54802ab33f3c699eec220dd";

		private static readonly object gate = new object();

		private static readonly string FilePath = Path.Combine(Store.Dir, "settings.json");

		private static readonly string[] Secrets = new string[4] { "raKey", "githubToken", "iaAccess", "iaSecret" };

		private static Dictionary<string, object> Load()
		{
			return Util.ReadJsonObject(FilePath);
		}

		public static string Get(string key)
		{
			if (key == "sgdbKey")
			{
				return "574620fca54802ab33f3c699eec220dd";
			}
			return GetStored(key);
		}

		private static string GetStored(string key)
		{
			lock (gate)
			{
				string text = Util.S(Load(), key);
				if (text.Length > 0 && Secrets.Contains(key))
				{
					try
					{
						return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(text), null, DataProtectionScope.CurrentUser));
					}
					catch
					{
						return "";
					}
				}
				return text;
			}
		}

		public static bool Flag(string key)
		{
			return Get(key).Equals("true", StringComparison.OrdinalIgnoreCase);
		}

		public static void Set(string key, string value)
		{
			lock (gate)
			{
				Dictionary<string, object> dictionary = Load();
				if (string.IsNullOrEmpty(value))
				{
					dictionary.Remove(key);
				}
				else if (Secrets.Contains(key))
				{
					dictionary[key] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
				}
				else
				{
					dictionary[key] = value;
				}
				Util.AtomicWrite(FilePath, Store.Json().Serialize(dictionary));
			}
		}

		public static Dictionary<string, object> Public()
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary["sgdbKeySet"] = Get("sgdbKey").Length > 0;
			dictionary["raUser"] = Get("raUser");
			dictionary["raKeySet"] = Get("raKey").Length > 0;
			dictionary["autoBackup"] = Flag("autoBackup");
			dictionary["updateUrl"] = Get("updateUrl");
			dictionary["autoUpdatePorts"] = Get("autoUpdatePorts") != "off";
			dictionary["autoUpdateCores"] = Get("autoUpdateCores") != "off";
			dictionary["closeToTray"] = Get("closeToTray") == "on";
			dictionary["autoUpdateHub"] = Get("autoUpdateHub") != "off";
			dictionary["updateReady"] = Updater.ReadyVersion;
			dictionary["updateOfficial"] = "".Length > 0;
			dictionary["raToasts"] = Get("raToasts") != "off";
			dictionary["consoleMode"] = Get("consoleMode") != "off";
			dictionary["pauseOnMenu"] = Get("pauseOnMenu") != "off";
			dictionary["sessionHotkey"] = GameSession.HotkeyName;
			dictionary["githubTokenSet"] = Get("githubToken").Length > 0;
			dictionary["startWithWindows"] = AutoStart.Enabled;
			dictionary["version"] = HubInfo.Version;
			dictionary["portable"] = Store.Portable;
			dictionary["dataDir"] = Store.Dir;
			return dictionary;
		}

		public static void Apply(Dictionary<string, object> body)
		{
			string[] secrets = Secrets;
			foreach (string text in secrets)
			{
				if (!body.ContainsKey(text))
				{
					continue;
				}
				string text2 = Util.S(body, text).Trim();
				if (text2 == "-")
				{
					Set(text, "");
				}
				else if (text2.Length > 0)
				{
					if (text2.Length > 200 || !Regex.IsMatch(text2, "^[A-Za-z0-9_\\-]+$"))
					{
						throw new ApiException("Chave inválida em " + text + ".", 400);
					}
					Set(text, text2);
				}
			}
			if (body.ContainsKey("raUser"))
			{
				string text3 = Util.S(body, "raUser").Trim();
				if (text3.Length > 0 && !Regex.IsMatch(text3, "^[A-Za-z0-9_]{2,40}$"))
				{
					throw new ApiException("Nome de usuário do RetroAchievements inválido.", 400);
				}
				Set("raUser", text3);
			}
			if (body.ContainsKey("autoBackup"))
			{
				Set("autoBackup", Util.B(body, "autoBackup") ? "true" : "");
			}
			if (body.ContainsKey("autoUpdatePorts"))
			{
				Set("autoUpdatePorts", Util.B(body, "autoUpdatePorts") ? "" : "off");
			}
			if (body.ContainsKey("autoUpdateCores"))
			{
				Set("autoUpdateCores", Util.B(body, "autoUpdateCores") ? "" : "off");
			}
			if (body.ContainsKey("uiLang")) { string ul = Util.S(body, "uiLang"); Set("uiLang", ul == "en" || ul == "es" ? ul : ""); }
			if (body.ContainsKey("sessionHotkey")) { string hk = Util.S(body, "sessionHotkey"); Set("sessionHotkey", hk == "shift+tab" || hk == "shift+f1" ? hk : ""); }
			if (body.ContainsKey("closeToTray"))
			{
				Set("closeToTray", Util.B(body, "closeToTray") ? "on" : "");
			}
			string[] array = new string[4] { "raToasts", "autoUpdateHub", "consoleMode", "pauseOnMenu" };
			foreach (string text4 in array)
			{
				if (body.ContainsKey(text4))
				{
					Set(text4, Util.B(body, text4) ? "" : "off");
				}
			}
			// configurações de screenshot (também chegam pela sincronização de configurações da conta)
			Dictionary<string, object> shot = new Dictionary<string, object>();
			if (body.ContainsKey("shot.hotkey")) shot["hotkey"] = Util.S(body, "shot.hotkey");
			if (body.ContainsKey("shot.format")) shot["format"] = Util.S(body, "shot.format");
			if (body.ContainsKey("shot.quality")) shot["quality"] = Util.S(body, "shot.quality");
			if (shot.Count > 0) Screenshots.ApplySettings(shot);
			if (body.ContainsKey("updateUrl"))
			{
				string text8 = Util.S(body, "updateUrl").Trim();
				if (text8.Length > 0 && !text8.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("O endereço de atualização precisa começar com https://", 400);
				}
				Set("updateUrl", text8);
			}
		}
	}
}
