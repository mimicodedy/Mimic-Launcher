using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class EmuFinder
	{
		private static readonly Dictionary<string, string> Patterns = new Dictionary<string, string>
		{
			{ "ps1", "^duckstation(-qt)?.*\\.exe$" },
			{ "ps2", "^pcsx2(-qt)?(x64)?(-avx2)?\\.exe$" },
			{ "ps3", "^rpcs3\\.exe$" }
		};

		private static readonly string[] Skip = new string[9] { "windows", "$recycle.bin", "system volume information", "programdata", "node_modules", "appdata\\local\\temp", "winsxs", "steamapps\\shadercache", ".git" };

		private static readonly Regex NotGame = new Regex("(mod ?tool|modtool|unins|setup|install|vc_?redist|dxsetup|directx|crash|report|updater|update|launcher-?helper|uninstall|config(urator)?|editor|server|7z|unrar|python|ffmpeg|dotnet)", RegexOptions.IgnoreCase);

		public static object Find(string sys)
		{
			string value;
			if (!Patterns.TryGetValue(sys, out value))
			{
				throw new ApiException("Sistema sem emulador conhecido.", 400);
			}
			Regex rx = new Regex(value, RegexOptions.IgnoreCase);
			List<string> list = new List<string>();
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
			list.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
			list.Add(Path.Combine(folderPath, "Downloads"));
			list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Personal));
			DriveInfo[] drives = DriveInfo.GetDrives();
			foreach (DriveInfo driveInfo in drives)
			{
				try
				{
					if (driveInfo.DriveType == DriveType.Fixed && driveInfo.IsReady)
					{
						list.Add(driveInfo.RootDirectory.FullName);
					}
				}
				catch
				{
				}
			}
			List<string> list2 = new List<string>();
			DateTime until = DateTime.UtcNow.AddSeconds(6.0);
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string item in list.Where((string x) => !string.IsNullOrEmpty(x) && Directory.Exists(x)))
			{
				Walk(item, 0, (item.Length <= 3) ? 3 : 4, rx, list2, seen, until);
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("found", (from x in list2.Distinct(StringComparer.OrdinalIgnoreCase)
				orderby x.Length
				select x).Take(8).ToList());
			return dictionary;
		}

		public static object PortExes(string root)
		{
			if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
			{
				throw new ApiException("Pasta não encontrada.", 404);
			}
			List<object> r = new List<object>();
			Action<string, int> scan = null;
			scan = (string dir, int depth) =>
			{
				try
				{
					string[] files = Directory.GetFiles(dir, "*.exe");
					foreach (string text in files)
					{
						string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
						if (!NotGame.IsMatch(fileNameWithoutExtension))
						{
							long length = new FileInfo(text).Length;
							if (length >= 307200)
							{
								r.Add(new Dictionary<string, object>
								{
									{ "path", text },
									{ "dir", dir },
									{ "name", fileNameWithoutExtension },
									{ "size", length }
								});
							}
						}
					}
					if (depth < 2)
					{
						string[] directories = Directory.GetDirectories(dir);
						foreach (string arg in directories)
						{
							scan(arg, depth + 1);
						}
					}
				}
				catch
				{
				}
			};
			scan(root, 0);
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("exes", r.Take(40).ToList());
			return dictionary;
		}

		private static string Ini(string file, string section, string key)
		{
			try
			{
				bool flag = section == null;
				string[] array = File.ReadAllLines(file);
				foreach (string text in array)
				{
					string text2 = text.Trim();
					if (text2.StartsWith("["))
					{
						flag = section != null && text2.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
					}
					else if (flag)
					{
						int num = text2.IndexOf('=');
						if (num >= 0 && text2.Substring(0, num).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
						{
							return text2.Substring(num + 1).Trim().Trim('"');
						}
					}
				}
			}
			catch
			{
			}
			return "";
		}

		private static IEnumerable<string> IniAll(string file, string section, Regex key)
		{
			List<string> list = new List<string>();
			try
			{
				bool flag = false;
				string[] array = File.ReadAllLines(file);
				foreach (string text in array)
				{
					string text2 = text.Trim();
					if (text2.StartsWith("["))
					{
						flag = text2.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
						continue;
					}
					int num = text2.IndexOf('=');
					if (flag && num >= 0 && key.IsMatch(text2.Substring(0, num).Trim()))
					{
						list.Add(text2.Substring(num + 1).Trim().Trim('"'));
					}
				}
			}
			catch
			{
			}
			return list;
		}

		public static List<string> GameDirs()
		{
			List<string> list = new List<string>();
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
			string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			List<string> list2 = new List<string>();
			foreach (Profile value in Store.LoadProfiles().Values)
			{
				if (value == null)
				{
					continue;
				}
				if (!string.IsNullOrEmpty(value.root))
				{
					list.Add(value.root);
				}
				if (!string.IsNullOrEmpty(value.exe))
				{
					try
					{
						list2.Add(Path.GetDirectoryName(value.exe));
					}
					catch
					{
					}
				}
			}
			try
			{
				string[] directories = Directory.GetDirectories(EmuInstall.Root());
				foreach (string item in directories)
				{
					list2.Add(item);
				}
			}
			catch
			{
			}
			list2 = list2.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			Regex key = new Regex("^ISOPath\\d+$", RegexOptions.IgnoreCase);
			Regex key2 = new Regex("^(RecursivePaths|Paths)$", RegexOptions.IgnoreCase);
			foreach (string item2 in list2.Select((string r) => Path.Combine(r, "User", "Config", "Dolphin.ini")).Concat(new string[2]
			{
				Path.Combine(folderPath, "Dolphin Emulator", "Config", "Dolphin.ini"),
				Path.Combine(folderPath2, "Dolphin Emulator", "Config", "Dolphin.ini")
			}))
			{
				if (File.Exists(item2))
				{
					list.AddRange(IniAll(item2, "General", key));
				}
			}
			foreach (string item3 in list2.Select((string r) => Path.Combine(r, "inis", "PCSX2.ini")).Concat(new string[1] { Path.Combine(folderPath, "PCSX2", "inis", "PCSX2.ini") }))
			{
				if (File.Exists(item3))
				{
					list.AddRange(IniAll(item3, "GameList", key2));
				}
			}
			foreach (string item4 in list2.Select((string r) => Path.Combine(r, "settings.ini")).Concat(new string[1] { Path.Combine(folderPath, "DuckStation", "settings.ini") }))
			{
				if (File.Exists(item4))
				{
					list.AddRange(IniAll(item4, "GameList", key2));
				}
			}
			foreach (string item5 in list2.Select((string r) => Path.Combine(r, "config", "games.yml")))
			{
				if (!File.Exists(item5))
				{
					continue;
				}
				try
				{
					string[] array = File.ReadAllLines(item5);
					foreach (string input in array)
					{
						Match match = Regex.Match(input, "^[A-Z0-9]{9}:\\s*(.+)$");
						if (match.Success)
						{
							string text = match.Groups[1].Value.Trim().Trim('"').TrimEnd('/', '\\');
							list.Add(Path.GetDirectoryName(text.Replace('/', '\\')) ?? text);
						}
					}
				}
				catch
				{
				}
			}
			foreach (string item6 in list2.Select((string r) => Path.Combine(r, "settings.xml")).Concat(list2.Select((string r) => Path.Combine(r, "portable", "settings.xml"))))
			{
				if (!File.Exists(item6))
				{
					continue;
				}
				try
				{
					foreach (Match item7 in Regex.Matches(File.ReadAllText(item6), "<Entry>([^<]+)</Entry>"))
					{
						list.Add(WebUtility.HtmlDecode(item7.Groups[1].Value));
					}
				}
				catch
				{
				}
			}
			foreach (string item8 in list2.Select((string r) => Path.Combine(r, "memstick", "PSP", "SYSTEM", "ppsspp.ini")).Concat(new string[1] { Path.Combine(folderPath, "PPSSPP", "PSP", "SYSTEM", "ppsspp.ini") }))
			{
				if (File.Exists(item8))
				{
					string text2 = Ini(item8, "General", "CurrentDirectory");
					if (text2.Length > 0)
					{
						list.Add(text2);
					}
				}
			}
			string path = Path.Combine(folderPath2, "Ryujinx", "Config.json");
			if (File.Exists(path))
			{
				try
				{
					foreach (object item9 in Util.List(Util.Dict(Util.ParseJson(File.ReadAllText(path))).ContainsKey("game_dirs") ? Util.Dict(Util.ParseJson(File.ReadAllText(path)))["game_dirs"] : null))
					{
						list.Add((item9 ?? "").ToString());
					}
				}
				catch
				{
				}
			}
			foreach (string item10 in list2)
			{
				string path2 = Path.Combine(item10, "playlists");
				if (!Directory.Exists(path2))
				{
					continue;
				}
				foreach (string item11 in Directory.GetFiles(path2, "*.lpl").Take(60))
				{
					try
					{
						foreach (object item12 in Util.List(Util.Dict(Util.ParseJson(File.ReadAllText(item11))).ContainsKey("items") ? Util.Dict(Util.ParseJson(File.ReadAllText(item11)))["items"] : null))
						{
							string text3 = Util.S(Util.Dict(item12), "path").Split('#')[0];
							if (text3.Length > 3)
							{
								list.Add(Path.GetDirectoryName(text3));
							}
						}
					}
					catch
					{
					}
				}
			}
			return (from d in list.Where((string d) => !string.IsNullOrWhiteSpace(d)).Select((string d) =>
				{
					try
					{
						return Path.GetFullPath(d.Replace('/', '\\')).TrimEnd('\\');
					}
					catch
					{
						return "";
					}
				})
				where d.Length > 2 && Directory.Exists(d)
				select d).Distinct(StringComparer.OrdinalIgnoreCase).Take(60).ToList();
		}

		private static string Norm(string s)
		{
			s = (s ?? "").ToLowerInvariant();
			s = Regex.Replace(s, "\\(.*?\\)|\\[.*?\\]", " ");
			s = Regex.Replace(s, "^the\\s+|,\\s*the\\b", " ");
			return Regex.Replace(s, "[^a-z0-9]", "");
		}

		public static object FindCopies(PortDef d)
		{
			string text = Norm(d.game);
			if (text.Length < 3)
			{
				text = Norm(d.name);
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			hashSet.Add("z64");
			hashSet.Add("n64");
			hashSet.Add("v64");
			hashSet.Add("iso");
			hashSet.Add("chd");
			hashSet.Add("cso");
			hashSet.Add("zso");
			hashSet.Add("rvz");
			hashSet.Add("gcm");
			hashSet.Add("gcz");
			hashSet.Add("wbfs");
			hashSet.Add("wia");
			hashSet.Add("ciso");
			hashSet.Add("cue");
			hashSet.Add("bin");
			hashSet.Add("xiso");
			hashSet.Add("nsp");
			hashSet.Add("xci");
			hashSet.Add("pkg");
			hashSet.Add("rsdk");
			hashSet.Add("zip");
			HashSet<string> hashSet2 = hashSet;
			List<object> list = new List<object>();
			DateTime dateTime = DateTime.UtcNow.AddSeconds(6.0);
			int num = 0;
			List<string> list2 = GameDirs();
			foreach (string item in list2)
			{
				IEnumerable<string> enumerable;
				try
				{
					enumerable = Directory.EnumerateFiles(item, "*", SearchOption.AllDirectories);
				}
				catch
				{
					continue;
				}
				foreach (string item2 in enumerable)
				{
					if (DateTime.UtcNow > dateTime || ++num > 20000 || list.Count >= 12)
					{
						break;
					}
					string text2 = Path.GetExtension(item2).TrimStart('.');
					if (!hashSet2.Contains(text2))
					{
						continue;
					}
					string text3 = Norm(Path.GetFileNameWithoutExtension(item2));
					int num2 = 0;
					string value = "";
					if (d.bootN64Id.Length > 0)
					{
						switch (text2)
						{
						case "z64":
						case "n64":
						case "v64":
							try
							{
								byte[] array = new byte[64];
								using (FileStream fileStream = File.OpenRead(item2))
								{
									fileStream.Read(array, 0, array.Length);
								}
								if (array[0] == 55)
								{
									for (int i = 0; i + 1 < array.Length; i += 2)
									{
										byte b = array[i];
										array[i] = array[i + 1];
										array[i + 1] = b;
									}
								}
								else if (array[0] == 64)
								{
									for (int j = 0; j + 3 < array.Length; j += 4)
									{
										Array.Reverse(array, j, 4);
									}
								}
								string text4 = Encoding.ASCII.GetString(array, 60, 2);
								char c = (char)array[62];
								string text5 = c.ToString();
								if (text4 == d.bootN64Id)
								{
									num2 = 100;
									value = "código " + text4 + ((d.bootRegion.Length == 0 || d.bootRegion.Contains(text5)) ? "" : (", outra região (" + text5 + ")"));
									if (d.bootRegion.Length > 0 && !d.bootRegion.Contains(text5))
									{
										num2 = 40;
									}
								}
							}
							catch
							{
							}
							break;
						}
					}
					if (num2 == 0 && text.Length >= 3 && (text3.Contains(text) || (text3.Length >= 5 && text.Contains(text3))))
					{
						num2 = 60;
						value = "nome do arquivo";
					}
					if (num2 > 0)
					{
						list.Add(new Dictionary<string, object>
						{
							{ "path", item2 },
							{
								"name",
								Path.GetFileName(item2)
							},
							{ "score", num2 },
							{ "why", value },
							{ "dir", item }
						});
					}
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("items", list.OrderByDescending((object x) => (int)Util.Dict(x)["score"]).ToList());
			dictionary.Add("dirs", list2);
			return dictionary;
		}

		private static void Walk(string dir, int depth, int max, Regex rx, List<string> found, HashSet<string> seen, DateTime until)
		{
			if (DateTime.UtcNow > until || !seen.Add(dir))
			{
				return;
			}
			string low = dir.ToLowerInvariant();
			if (Skip.Any((string s) => low.EndsWith("\\" + s) || low.Contains("\\" + s + "\\")))
			{
				return;
			}
			try
			{
				string[] files = Directory.GetFiles(dir, "*.exe");
				foreach (string text in files)
				{
					if (rx.IsMatch(Path.GetFileName(text)))
					{
						found.Add(text);
					}
				}
			}
			catch
			{
				return;
			}
			if (depth >= max)
			{
				return;
			}
			try
			{
				string[] directories = Directory.GetDirectories(dir);
				foreach (string dir2 in directories)
				{
					Walk(dir2, depth + 1, max, rx, found, seen, until);
				}
			}
			catch
			{
			}
		}
	}
}
