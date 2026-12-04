using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ArcadeHub
{
	public static class PcGames
	{
		private static readonly Regex NotGame = new Regex("(redistributable|redist|steamworks|proton|steam linux runtime|steamvr|soundtrack|dedicated server|sdk\\b|benchmark|wallpaper engine|unreal engine|launcher prerequisites)", RegexOptions.IgnoreCase);

		public static string SteamPath()
		{
			try
			{
				string text = (Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", "") ?? "").ToString().Replace('/', '\\');
				if (text.Length > 0 && Directory.Exists(text))
				{
					return text;
				}
			}
			catch
			{
			}
			string[] array = new string[2] { "C:\\Program Files (x86)\\Steam", "C:\\Program Files\\Steam" };
			foreach (string text2 in array)
			{
				if (Directory.Exists(text2))
				{
					return text2;
				}
			}
			return "";
		}

		private static List<string> SteamLibraries(string steam)
		{
			List<string> list = new List<string>();
			list.Add(steam);
			List<string> list2 = list;
			try
			{
				string path = Path.Combine(steam, "steamapps\\libraryfolders.vdf");
				if (File.Exists(path))
				{
					foreach (Match item in Regex.Matches(File.ReadAllText(path), "\"path\"\\s+\"([^\"]+)\""))
					{
						list2.Add(item.Groups[1].Value.Replace("\\\\", "\\"));
					}
				}
			}
			catch
			{
			}
			return list2.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static string Vdf(string text, string key)
		{
			Match match = Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase);
			if (!match.Success)
			{
				return "";
			}
			return match.Groups[1].Value.Replace("\\\\", "\\");
		}

		public static List<Dictionary<string, object>> Scan()
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			string text = SteamPath();
			if (text.Length > 0)
			{
				foreach (string item in SteamLibraries(text))
				{
					list.AddRange(ScanSteamApps(Path.Combine(item, "steamapps")));
				}
			}
			list.AddRange(ScanEpic(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic\\EpicGamesLauncher\\Data\\Manifests")));
			list.AddRange(ScanGog());
			return list.OrderBy((Dictionary<string, object> x) => Util.S(x, "title"), StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		public static List<Dictionary<string, object>> ScanSteamApps(string apps)
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			if (!Directory.Exists(apps))
			{
				return list;
			}
			string[] files = Directory.GetFiles(apps, "appmanifest_*.acf");
			foreach (string path in files)
			{
				try
				{
					string text = File.ReadAllText(path);
					string text2 = Vdf(text, "appid");
					string text3 = Vdf(text, "name");
					string path2 = Vdf(text, "installdir");
					int result;
					int.TryParse(Vdf(text, "StateFlags"), out result);
					if (text2.Length != 0 && text3.Length != 0 && !NotGame.IsMatch(text3) && !(text2 == "228980") && (result & 4) != 0)
					{
						list.Add(Game("steam", text2, text3, Path.Combine(apps, "common", path2)));
					}
				}
				catch
				{
				}
			}
			return list;
		}

		public static List<Dictionary<string, object>> ScanEpic(string man)
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			if (Directory.Exists(man))
			{
				string[] files = Directory.GetFiles(man, "*.item");
				foreach (string path in files)
				{
					try
					{
						Dictionary<string, object> dictionary = Util.Dict(Util.ParseJson(File.ReadAllText(path)));
						string text = string.Join(",", from x in Util.List(dictionary.ContainsKey("AppCategories") ? dictionary["AppCategories"] : null)
							select (x ?? "").ToString());
						if (text.Length <= 0 || text.IndexOf("games", StringComparison.OrdinalIgnoreCase) >= 0)
						{
							string text2 = Util.S(dictionary, "DisplayName");
							string text3 = Util.S(dictionary, "AppName");
							string text4 = Util.S(dictionary, "InstallLocation");
							if (text2.Length != 0 && text3.Length != 0 && !NotGame.IsMatch(text2) && Directory.Exists(text4))
							{
								list.Add(Game("epic", text3, text2, text4));
							}
						}
					}
					catch
					{
					}
				}
			}
			return list;
		}

		private static List<Dictionary<string, object>> ScanGog()
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			string[] array = new string[2] { "SOFTWARE\\WOW6432Node\\GOG.com\\Games", "SOFTWARE\\GOG.com\\Games" };
			foreach (string name in array)
			{
				try
				{
					using (RegistryKey registryKey = Registry.LocalMachine.OpenSubKey(name))
					{
						if (registryKey == null)
						{
							continue;
						}
						string[] subKeyNames = registryKey.GetSubKeyNames();
						foreach (string id in subKeyNames)
						{
							using (RegistryKey registryKey2 = registryKey.OpenSubKey(id))
							{
								string text = (registryKey2.GetValue("gameName") ?? "").ToString();
								string folder = (registryKey2.GetValue("path") ?? "").ToString();
								string path = (registryKey2.GetValue("exe") ?? "").ToString();
								if (text.Length != 0 && File.Exists(path) && !NotGame.IsMatch(text) && !list.Any((Dictionary<string, object> x) => Util.S(x, "store") == "gog" && Util.S(x, "storeId") == id))
								{
									list.Add(Game("gog", id, text, folder));
								}
							}
						}
					}
				}
				catch
				{
				}
			}
			return list;
		}

		private static Dictionary<string, object> Game(string store, string id, string name, string folder)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("store", store);
			dictionary.Add("storeId", id);
			dictionary.Add("title", name.Trim());
			dictionary.Add("folder", folder ?? "");
			dictionary.Add("gameId", "pc_" + store + "_" + Regex.Replace(id, "[^A-Za-z0-9_\\-]", "-"));
			return dictionary;
		}

		public static string Launch(string store, string id, out string folder)
		{
			folder = "";
			Dictionary<string, object> dictionary = Scan().FirstOrDefault((Dictionary<string, object> x) => Util.S(x, "store") == store && Util.S(x, "storeId") == id);
			if (dictionary == null)
			{
				throw new ApiException("Este jogo não está mais instalado nesta loja.", 404);
			}
			folder = Util.S(dictionary, "folder");
			if (store == "steam")
			{
				if (!Regex.IsMatch(id, "^\\d{1,10}$"))
				{
					throw new ApiException("Jogo inválido.", 400);
				}
				ProcessStartInfo processStartInfo = new ProcessStartInfo("steam://rungameid/" + id);
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
				return "steam";
			}
			if (store == "epic")
			{
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic\\EpicGamesLauncher\\Data\\Manifests");
				string[] files = Directory.GetFiles(path, "*.item");
				foreach (string path2 in files)
				{
					Dictionary<string, object> d = Util.Dict(Util.ParseJson(File.ReadAllText(path2)));
					if (!(Util.S(d, "AppName") != id))
					{
						string fileName = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(Util.S(d, "CatalogNamespace")) + "%3A" + Uri.EscapeDataString(Util.S(d, "CatalogItemId")) + "%3A" + Uri.EscapeDataString(id) + "?action=launch&silent=true";
						ProcessStartInfo processStartInfo2 = new ProcessStartInfo(fileName);
						processStartInfo2.UseShellExecute = true;
						Process.Start(processStartInfo2);
						return "epic";
					}
				}
				throw new ApiException("Jogo da Epic não encontrado.", 404);
			}
			if (store == "gog")
			{
				string[] array = new string[2] { "SOFTWARE\\WOW6432Node\\GOG.com\\Games\\", "SOFTWARE\\GOG.com\\Games\\" };
				foreach (string text in array)
				{
					using (RegistryKey registryKey = Registry.LocalMachine.OpenSubKey(text + id))
					{
						if (registryKey == null)
						{
							continue;
						}
						string text2 = (registryKey.GetValue("exe") ?? "").ToString();
						string text3 = (registryKey.GetValue("workingDir") ?? registryKey.GetValue("path") ?? "").ToString();
						string arguments = (registryKey.GetValue("launchParam") ?? "").ToString();
						if (!File.Exists(text2))
						{
							break;
						}
						ProcessStartInfo processStartInfo3 = new ProcessStartInfo(text2, arguments);
						processStartInfo3.WorkingDirectory = (Directory.Exists(text3) ? text3 : Path.GetDirectoryName(text2));
						processStartInfo3.UseShellExecute = true;
						Process.Start(processStartInfo3);
						return "gog";
					}
				}
				throw new ApiException("Jogo da GOG não encontrado.", 404);
			}
			throw new ApiException("Loja desconhecida.", 400);
		}

		public static byte[] Cover(string store, string id, string title)
		{
			string text = Path.Combine(Store.Dir, "covers", "_pc");
			Directory.CreateDirectory(text);
			string text2 = Path.Combine(text, store + "_" + Regex.Replace(id, "[^A-Za-z0-9_\\-]", "-") + ".jpg");
			if (File.Exists(text2) && new FileInfo(text2).Length > 0)
			{
				return File.ReadAllBytes(text2);
			}
			byte[] array = null;
			if (store == "steam" && Regex.IsMatch(id, "^\\d{1,10}$"))
			{
				string path = Path.Combine(SteamPath(), "appcache\\librarycache");
				try
				{
					string path2 = Path.Combine(path, id + "_library_600x900.jpg");
					if (File.Exists(path2))
					{
						array = File.ReadAllBytes(path2);
					}
					else if (Directory.Exists(Path.Combine(path, id)))
					{
						string text3 = Directory.GetFiles(Path.Combine(path, id), "library_600x900*.jpg", SearchOption.AllDirectories).FirstOrDefault();
						if (text3 != null)
						{
							array = File.ReadAllBytes(text3);
						}
					}
				}
				catch
				{
				}
				if (array == null)
				{
					try
					{
						array = Util.Http("https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/" + id + "/library_600x900.jpg", 15000, 8388608, null);
					}
					catch
					{
					}
				}
			}
			if (array == null)
			{
				try
				{
					array = CoverService.SteamGridDbByName(title);
				}
				catch
				{
				}
			}
			if (array != null && array.Length > 0)
			{
				File.WriteAllBytes(text2, array);
			}
			return array;
		}
	}
}
