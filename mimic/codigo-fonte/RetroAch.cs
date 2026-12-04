using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ArcadeHub
{
	public static class RetroAch
	{
		private static readonly Dictionary<string, int> consoles = new Dictionary<string, int>
		{
			{ "genesis", 1 },
			{ "n64", 2 },
			{ "snes", 3 },
			{ "gameboy", 4 },
			{ "gba", 5 },
			{ "gbc", 6 },
			{ "nes", 7 },
			{ "pcengine", 8 },
			{ "turbografx16", 8 },
			{ "segacd", 9 },
			{ "sega32x", 10 },
			{ "mastersystem", 11 },
			{ "ps1", 12 },
			{ "lynx", 13 },
			{ "neogeopocket", 14 },
			{ "neogeopocketcolor", 14 },
			{ "gamegear", 15 },
			{ "gamecube", 16 },
			{ "jaguar", 17 },
			{ "nds", 18 },
			{ "ps2", 21 },
			{ "odyssey2", 23 },
			{ "atari2600", 25 },
			{ "arcade", 27 },
			{ "mame", 27 },
			{ "neogeo", 27 },
			{ "virtualboy", 28 },
			{ "msx", 29 },
			{ "msx2", 29 },
			{ "sg1000", 33 },
			{ "amstradcpc", 37 },
			{ "saturn", 39 },
			{ "dreamcast", 40 },
			{ "psp", 41 },
			{ "3do", 43 },
			{ "colecovision", 44 },
			{ "intellivision", 45 },
			{ "vectrex", 46 },
			{ "pcfx", 49 },
			{ "atari7800", 51 },
			{ "wonderswan", 53 },
			{ "wonderswancolor", 53 },
			{ "pcenginecd", 76 }
		};

		private static readonly object gate = new object();

		private static readonly Dictionary<string, KeyValuePair<DateTime, object>> cache = new Dictionary<string, KeyValuePair<DateTime, object>>();

		public static bool Configured
		{
			get
			{
				if (HubSettings.Get("raUser").Length > 0)
				{
					return HubSettings.Get("raKey").Length > 0;
				}
				return false;
			}
		}

		private static string Api(string method, string query)
		{
			string text = HubSettings.Get("raUser");
			string text2 = HubSettings.Get("raKey");
			if (text.Length == 0 || text2.Length == 0)
			{
				throw new ApiException("Informe seu usuário e chave da API web do RetroAchievements nas configurações (⚙).", 400);
			}
			return Util.HttpText("https://retroachievements.org/API/" + method + ".php?z=" + Uri.EscapeDataString(text) + "&y=" + Uri.EscapeDataString(text2) + "&u=" + Uri.EscapeDataString(text) + query, 20000, null);
		}

		public static List<Dictionary<string, object>> RecentUnlocks(int minutes)
		{
			return (from x in Util.List(Util.ParseJson(Api("API_GetUserRecentAchievements", "&m=" + minutes)))
				select Util.Dict(x)).ToList();
		}

		private static List<object> GameList(int console)
		{
			string path = Path.Combine(Store.Dir, "retroachievements", "console_" + console + ".json");
			if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 7.0)
			{
				return Util.List(Util.ParseJson(File.ReadAllText(path, Encoding.UTF8)));
			}
			string text = Api("API_GetGameList", "&i=" + console + "&f=1&h=0");
			List<object> result = Util.List(Util.ParseJson(text));
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, text, Encoding.UTF8);
			return result;
		}

		public static object Test()
		{
			Dictionary<string, object> d = Util.Dict(Util.ParseJson(Api("API_GetUserProfile", "")));
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("ok", Util.S(d, "User").Length > 0);
			dictionary.Add("user", Util.S(d, "User"));
			dictionary.Add("points", Util.S(d, "TotalPoints"));
			return dictionary;
		}

		public static object Progress(string system, string title)
		{
			int value;
			if (!consoles.TryGetValue(system ?? "", out value))
			{
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("supported", false);
				return dictionary;
			}
			string key = system + "|" + Util.NormTitle(title);
			lock (gate)
			{
				KeyValuePair<DateTime, object> value2;
				if (cache.TryGetValue(key, out value2) && (DateTime.UtcNow - value2.Key).TotalMinutes < 10.0)
				{
					return value2.Value;
				}
			}
			Dictionary<string, object> dictionary2 = null;
			double num = 0.0;
			foreach (object item in GameList(value))
			{
				Dictionary<string, object> dictionary3 = Util.Dict(item);
				string[] array = Util.S(dictionary3, "Title").Split('|');
				foreach (string text in array)
				{
					double num2 = Util.TitleScore(text.Trim(), title);
					if (num2 > num)
					{
						num = num2;
						dictionary2 = dictionary3;
					}
				}
			}
			object obj;
			if (dictionary2 == null || num < 0.85)
			{
				Dictionary<string, object> dictionary4 = new Dictionary<string, object>();
				dictionary4.Add("supported", true);
				dictionary4.Add("found", false);
				obj = dictionary4;
			}
			else
			{
				Dictionary<string, object> dictionary5 = Util.Dict(Util.ParseJson(Api("API_GetGameInfoAndUserProgress", "&g=" + Util.S(dictionary2, "ID"))));
				List<object> list = new List<object>();
				foreach (KeyValuePair<string, object> item2 in Util.Dict(dictionary5.ContainsKey("Achievements") ? dictionary5["Achievements"] : null))
				{
					Dictionary<string, object> d = Util.Dict(item2.Value);
					string text2 = Util.S(d, "DateEarned");
					list.Add(new Dictionary<string, object>
					{
						{
							"title",
							Util.S(d, "Title")
						},
						{
							"description",
							Util.S(d, "Description")
						},
						{
							"points",
							Util.S(d, "Points")
						},
						{
							"badge",
							"https://media.retroachievements.org/Badge/" + Util.S(d, "BadgeName") + ((text2.Length > 0) ? "" : "_lock") + ".png"
						},
						{
							"earned",
							text2.Length > 0
						},
						{ "date", text2 }
					});
				}
				Dictionary<string, object> dictionary6 = new Dictionary<string, object>();
				dictionary6.Add("supported", true);
				dictionary6.Add("found", true);
				dictionary6.Add("gameId", Util.S(dictionary2, "ID"));
				dictionary6.Add("title", Util.S(dictionary5, "Title"));
				dictionary6.Add("total", Util.S(dictionary5, "NumAchievements"));
				dictionary6.Add("earned", Util.S(dictionary5, "NumAwardedToUser"));
				dictionary6.Add("completion", Util.S(dictionary5, "UserCompletion"));
				dictionary6.Add("match", Math.Round(num, 2));
				dictionary6.Add("url", "https://retroachievements.org/game/" + Util.S(dictionary2, "ID"));
				dictionary6.Add("achievements", list.Take(300).ToList());
				obj = dictionary6;
			}
			lock (gate)
			{
				cache[key] = new KeyValuePair<DateTime, object>(DateTime.UtcNow, obj);
				return obj;
			}
		}
	}
}
