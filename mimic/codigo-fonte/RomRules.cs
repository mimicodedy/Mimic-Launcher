using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class RomRules
	{
		public static readonly HashSet<string> NonRom = new HashSet<string>(new string[62]
		{
			"dat", "xml", "txt", "nfo", "png", "jpg", "jpeg", "gif", "bmp", "ini",
			"cfg", "db", "log", "md5", "sfv", "sha1", "html", "htm", "url", "pdf",
			"doc", "docx", "rtf", "mp4", "mp3", "ico", "json", "sav", "srm", "state",
			"bak", "tmp", "rdb", "lpl", "dll", "exe", "bat", "lnk", "ips", "ups",
			"bps", "cht", "opt", "fs", "ldb", "zipx", "webp", "avif", "svg", "woff",
			"woff2", "ttf", "otf", "css", "js", "yml", "yaml", "toml", "psd", "xcf",
			"heic", "heif"
		});

		private static readonly HashSet<string> skipDirs = new HashSet<string>(new string[26]
		{
			"images", "imgs", "snaps", "snap", "media", "manuals", "covers", "thumbnails", "boxart", "videos",
			"savestates", "saves", "states", "dats", "dat", "screenshots", "artwork", ".git", ".svn", "node_modules",
			"cache", "caches", "__macosx", "recycle.bin", "$recycle.bin", "system volume information"
		});

		private static readonly HashSet<string> junkDirs = new HashSet<string>(new string[27]
		{
			"cores", "system", "shaders", "shaders_glsl", "shaders_slang", "shaders_cg", "config", "assets", "autoconfig", "overlays",
			"database", "logs", "playlists", "cheats", "filters", "info", "temp", "downloads", "records", "recordings",
			"remaps", "cursors", "lang", "glsl", "bios", "history", "content"
		});

		private static readonly Dictionary<string, string> extSystem = new Dictionary<string, string>
		{
			{ "sfc", "snes" },
			{ "smc", "snes" },
			{ "nes", "nes" },
			{ "fds", "nes" },
			{ "md", "genesis" },
			{ "gen", "genesis" },
			{ "smd", "genesis" },
			{ "gb", "gameboy" },
			{ "gbc", "gbc" },
			{ "gba", "gba" },
			{ "n64", "n64" },
			{ "z64", "n64" },
			{ "v64", "n64" },
			{ "nds", "nds" },
			{ "sms", "mastersystem" },
			{ "gg", "gamegear" },
			{ "a26", "atari2600" },
			{ "a78", "atari7800" },
			{ "pce", "pcengine" },
			{ "lnx", "lynx" },
			{ "32x", "sega32x" },
			{ "vb", "virtualboy" },
			{ "ngp", "neogeopocket" },
			{ "ngc", "neogeopocketcolor" },
			{ "ws", "wonderswan" },
			{ "wsc", "wonderswancolor" },
			{ "sg", "sg1000" },
			{ "j64", "jaguar" }
		};

		private static readonly string[][] Rules = new string[42][]
		{
			new string[10] { "arcade", "cps1", "cps2", "cps3", "cps", "fbneo", "fba", "finalburn", "finalburnneo", "arcade" },
			new string[5] { "mame", "mame", "mame2003", "mame2010", "mame2016" },
			new string[2] { "neogeocd", "neogeocd" },
			new string[3] { "neogeopocketcolor", "neogeopocketcolor", "ngpc" },
			new string[3] { "neogeopocket", "neogeopocket", "ngp" },
			new string[2] { "neogeo", "neogeo" },
			new string[6] { "snes", "snes", "sfc", "superfamicom", "supernintendo", "supernes" },
			new string[5] { "nes", "nes", "famicom", "fc", "nintendoentertainmentsystem" },
			new string[3] { "n64", "n64", "nintendo64" },
			new string[3] { "gba", "gba", "gameboyadvance" },
			new string[3] { "gbc", "gbc", "gameboycolor" },
			new string[3] { "gameboy", "gb", "gameboy" },
			new string[3] { "nds", "nds", "nintendods" },
			new string[4] { "3ds", "3ds", "n3ds", "nintendo3ds" },
			new string[3] { "virtualboy", "virtualboy", "vb" },
			new string[4] { "segacd", "segacd", "megacd", "scd" },
			new string[3] { "sega32x", "32x", "sega32x" },
			new string[5] { "genesis", "genesis", "megadrive", "md", "segagenesis" },
			new string[4] { "mastersystem", "mastersystem", "sms", "segamastersystem" },
			new string[3] { "gamegear", "gamegear", "gg" },
			new string[3] { "sg1000", "sg1000", "sg" },
			new string[3] { "saturn", "saturn", "segasaturn" },
			new string[3] { "dreamcast", "dreamcast", "dc" },
			new string[4] { "atari2600", "2600", "atari2600", "a2600" },
			new string[3] { "atari5200", "5200", "atari5200" },
			new string[3] { "atari7800", "7800", "atari7800" },
			new string[3] { "jaguar", "jaguar", "atarijaguar" },
			new string[3] { "lynx", "lynx", "atarilynx" },
			new string[3] { "ps2", "ps2", "playstation2" },
			new string[3] { "psp", "psp", "playstationportable" },
			new string[5] { "ps1", "ps1", "psx", "psone", "playstation" },
			new string[4] { "pcenginecd", "pcenginecd", "tgcd", "turbografxcd" },
			new string[6] { "pcengine", "pcengine", "pce", "tg16", "turbografx16", "turbografx" },
			new string[3] { "wonderswancolor", "wonderswancolor", "wsc" },
			new string[3] { "wonderswan", "wonderswan", "ws" },
			new string[3] { "colecovision", "colecovision", "coleco" },
			new string[2] { "intellivision", "intellivision" },
			new string[2] { "vectrex", "vectrex" },
			new string[3] { "c64", "c64", "commodore64" },
			new string[2] { "amiga", "amiga" },
			new string[3] { "amstradcpc", "amstradcpc", "cpc" },
			new string[2] { "3do", "3do" }
		};

		private static readonly Dictionary<string, string> libretro = new Dictionary<string, string>
		{
			{ "ps1", "Sony - PlayStation" },
			{ "ps2", "Sony - PlayStation 2" },
			{ "ps3", "Sony - PlayStation 3" },
			{ "ps4", "Sony - PlayStation 4" },
			{ "psp", "Sony - PlayStation Portable" },
			{ "vita", "Sony - PlayStation Vita" },
			{ "xbox", "Microsoft - Xbox" },
			{ "x360", "Microsoft - Xbox 360" },
			{ "nes", "Nintendo - Nintendo Entertainment System" },
			{ "snes", "Nintendo - Super Nintendo Entertainment System" },
			{ "n64", "Nintendo - Nintendo 64" },
			{ "gamecube", "Nintendo - GameCube" },
			{ "wii", "Nintendo - Wii" },
			{ "wiiu", "Nintendo - Wii U" },
			{ "gameboy", "Nintendo - Game Boy" },
			{ "gbc", "Nintendo - Game Boy Color" },
			{ "gba", "Nintendo - Game Boy Advance" },
			{ "nds", "Nintendo - Nintendo DS" },
			{ "3ds", "Nintendo - Nintendo 3DS" },
			{ "virtualboy", "Nintendo - Virtual Boy" },
			{ "sg1000", "Sega - SG-1000" },
			{ "mastersystem", "Sega - Master System - Mark III" },
			{ "genesis", "Sega - Mega Drive - Genesis" },
			{ "segacd", "Sega - Mega-CD - Sega CD" },
			{ "sega32x", "Sega - 32X" },
			{ "saturn", "Sega - Saturn" },
			{ "dreamcast", "Sega - Dreamcast" },
			{ "gamegear", "Sega - Game Gear" },
			{ "atari2600", "Atari - 2600" },
			{ "atari5200", "Atari - 5200" },
			{ "atari7800", "Atari - 7800" },
			{ "jaguar", "Atari - Jaguar" },
			{ "lynx", "Atari - Lynx" },
			{ "arcade", "FBNeo - Arcade Games" },
			{ "mame", "MAME" },
			{ "neogeo", "SNK - Neo Geo" },
			{ "neogeocd", "SNK - Neo Geo CD" },
			{ "neogeopocket", "SNK - Neo Geo Pocket" },
			{ "neogeopocketcolor", "SNK - Neo Geo Pocket Color" },
			{ "3do", "The 3DO Company - 3DO" },
			{ "pcengine", "NEC - PC Engine - TurboGrafx 16" },
			{ "pcenginecd", "NEC - PC Engine CD - TurboGrafx-CD" },
			{ "turbografx16", "NEC - PC Engine - TurboGrafx 16" },
			{ "pcfx", "NEC - PC-FX" },
			{ "wonderswan", "Bandai - WonderSwan" },
			{ "wonderswancolor", "Bandai - WonderSwan Color" },
			{ "colecovision", "Coleco - ColecoVision" },
			{ "intellivision", "Mattel - Intellivision" },
			{ "vectrex", "GCE - Vectrex" },
			{ "odyssey2", "Magnavox - Odyssey2" },
			{ "c64", "Commodore - 64" },
			{ "amiga", "Commodore - Amiga" },
			{ "amigacd32", "Commodore - Amiga CD32" },
			{ "amstradcpc", "Amstrad - CPC" }
		};

		public static bool IsSkipDir(string name)
		{
			return skipDirs.Contains(name.ToLowerInvariant());
		}

		public static bool IsJunkDir(string name)
		{
			return junkDirs.Contains(name.ToLowerInvariant());
		}

		public static string GuessByExt(List<string> files)
		{
			Dictionary<string, int> dictionary = new Dictionary<string, int>();
			int num = 0;
			foreach (string file in files)
			{
				string key = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
				num++;
				string value;
				if (extSystem.TryGetValue(key, out value))
				{
					int value2;
					dictionary.TryGetValue(value, out value2);
					dictionary[value] = value2 + 1;
				}
			}
			string result = "";
			int num2 = 0;
			foreach (KeyValuePair<string, int> item in dictionary)
			{
				if (item.Value > num2)
				{
					result = item.Key;
					num2 = item.Value;
				}
			}
			if (num <= 0 || num2 * 10 < num * 6)
			{
				return "";
			}
			return result;
		}

		public static string CleanTitle(string t)
		{
			int num = t.IndexOf(" / ");
			if (num > 0)
			{
				t = t.Substring(0, num);
			}
			t = Regex.Replace(t, "\\s+\\d{6}(?=\\))", "");
			t = Regex.Replace(t, "\\s*\\((?:[A-Z]{2,4}-?\\d+[A-Z0-9-]*)\\)", "");
			t = Regex.Replace(t, "\\s*\\(\\)", "");
			return t.Trim();
		}

		public static List<string> OnlineDatNames(string system)
		{
			List<string> list = new List<string>();
			switch (system)
			{
			case "arcade":
				list.Add("FBNeo - Arcade Games");
				list.Add("MAME");
				break;
			case "mame":
				list.Add("MAME");
				list.Add("FBNeo - Arcade Games");
				break;
			case "neogeo":
				list.Add("FBNeo - Arcade Games");
				list.Add("SNK - Neo Geo");
				list.Add("MAME");
				break;
			default:
			{
				string value;
				if (libretro.TryGetValue(system, out value))
				{
					list.Add(value);
				}
				break;
			}
			}
			return list;
		}

		private static byte[] Fetch(string url, int timeoutMs)
		{
			try
			{
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
				httpWebRequest.Timeout = timeoutMs;
				httpWebRequest.ReadWriteTimeout = timeoutMs;
				httpWebRequest.UserAgent = "ArcadeHub/1.0";
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					using (Stream stream = httpWebResponse.GetResponseStream())
					{
						using (MemoryStream memoryStream = new MemoryStream())
						{
							stream.CopyTo(memoryStream);
							return memoryStream.ToArray();
						}
					}
				}
			}
			catch (Exception ex)
			{
				if (Util.IsNetworkFailure(ex))
				{
					Util.NetFailed = true;
				}
				return null;
			}
		}

		public static string DownloadDat(string name)
		{
			try
			{
				string text = Path.Combine(Store.Dir, "dats");
				Directory.CreateDirectory(text);
				string text2 = Path.Combine(text, CoverName(name) + ".dat");
				string path = text2 + ".miss";
				if (File.Exists(text2))
				{
					return text2;
				}
				if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 2.0)
				{
					return null;
				}
				// redump = consoles de disco (PS1, PS2, Saturn, Sega CD…): nomes oficiais, que também são os nomes das capas
				string[] array = new string[3] { "https://raw.githubusercontent.com/libretro/libretro-database/master/dat/", "https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/no-intro/", "https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/redump/" };
				string[] array2 = array;
				foreach (string text3 in array2)
				{
					byte[] array3 = Fetch(text3 + Uri.EscapeDataString(name) + ".dat", 120000);
					if (array3 != null && array3.Length > 200)
					{
						File.WriteAllBytes(text2, array3);
						return text2;
					}
				}
				File.WriteAllText(path, "");
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			return null;
		}

		public static bool InSkippedSubdir(string root, string file)
		{
			string text = file.Substring(Math.Min(file.Length, root.TrimEnd('\\').Length)).TrimStart('\\');
			string[] array = text.Split('\\');
			for (int i = 0; i < array.Length - 1; i++)
			{
				if (skipDirs.Contains(array[i].ToLowerInvariant()))
				{
					return true;
				}
			}
			return false;
		}

		public static string Guess(string folderName)
		{
			string[] array = (from x in Regex.Split(folderName.ToLowerInvariant(), "[^a-z0-9]+")
				where x.Length > 0
				select x).ToArray();
			HashSet<string> hashSet = new HashSet<string>(array);
			for (int num = 0; num + 1 < array.Length; num++)
			{
				hashSet.Add(array[num] + array[num + 1]);
			}
			for (int num2 = 0; num2 + 2 < array.Length; num2++)
			{
				hashSet.Add(array[num2] + array[num2 + 1] + array[num2 + 2]);
			}
			string text = string.Concat(array);
			string[][] rules = Rules;
			foreach (string[] array2 in rules)
			{
				for (int num4 = 1; num4 < array2.Length; num4++)
				{
					if (hashSet.Contains(array2[num4]) || (array2[num4].Length >= 8 && text.Contains(array2[num4])))
					{
						return array2[0];
					}
				}
			}
			return "";
		}

		public static string CoverName(string title)
		{
			char[] array = new char[11]
			{
				'&', '*', '/', ':', '`', '<', '>', '?', '\\', '|',
				'"'
			};
			StringBuilder stringBuilder = new StringBuilder();
			foreach (char c in title)
			{
				stringBuilder.Append((Array.IndexOf(array, c) >= 0) ? '_' : c);
			}
			return stringBuilder.ToString().Trim();
		}

		public static List<string> CoverFolders(string system)
		{
			List<string> list = new List<string>();
			string value;
			if (libretro.TryGetValue(system, out value))
			{
				list.Add(value);
			}
			if (system == "arcade")
			{
				list.Add("MAME");
			}
			if (system == "neogeo")
			{
				list.Add("FBNeo - Arcade Games");
				list.Add("MAME");
			}
			if (system == "mame")
			{
				list.Add("FBNeo - Arcade Games");
			}
			return list;
		}

		private static byte[] Get(string url)
		{
			try
			{
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
				httpWebRequest.Timeout = 12000;
				httpWebRequest.UserAgent = "ArcadeHub/1.0";
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					using (Stream stream = httpWebResponse.GetResponseStream())
					{
						using (MemoryStream memoryStream = new MemoryStream())
						{
							stream.CopyTo(memoryStream);
							byte[] array = memoryStream.ToArray();
							if (array.Length > 8 && array[0] == 137 && array[1] == 80)
							{
								return array;
							}
						}
					}
				}
			}
			catch
			{
			}
			return null;
		}

		private static string LibretroRaw(string folder, string type, string name)
		{
			return "https://raw.githubusercontent.com/libretro-thumbnails/" + Uri.EscapeDataString(folder.Replace(' ', '_')) + "/master/" + type + "/" + Uri.EscapeDataString(name) + ".png";
		}

		public static byte[] DownloadCover(string system, string title)
		{
			List<string> list = new List<string>();
			string text = CoverName(title);
			list.Add(text);
			int num = title.IndexOf(" / ");
			if (num > 0)
			{
				list.Add(CoverName(title.Substring(0, num)));
			}
			string text2 = Regex.Replace(text, "\\s*[\\(\\[][^\\)\\]]*[\\)\\]]", "").Trim();
			if (text2.Length > 0 && !list.Contains(text2))
			{
				list.Add(text2);
			}
			List<string> list2 = CoverFolders(system);
			foreach (string item in list2)
			{
				foreach (string item2 in list)
				{
					byte[] array = CoverService.FetchLibretro(LibretroRaw(item, "Named_Boxarts", item2));
					if (array != null)
					{
						return array;
					}
				}
			}
			if (list2.Count > 0)
			{
				string[] array2 = new string[2] { "Named_Titles", "Named_Snaps" };
				foreach (string type in array2)
				{
					byte[] array3 = CoverService.FetchLibretro(LibretroRaw(list2[0], type, list[0]));
					if (array3 != null)
					{
						return array3;
					}
				}
			}
			return null;
		}
	}
}
