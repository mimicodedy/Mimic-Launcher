using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public static class EmuUpdates
	{
		private const string CoreBase = "https://buildbot.libretro.com/nightly/windows/x86_64/latest/";

		private static readonly object gate = new object();

		private static readonly Dictionary<string, KeyValuePair<string, string>> crcCache = new Dictionary<string, KeyValuePair<string, string>>();

		public static string JobState = "";

		public static string JobMessage = "";

		public static int JobDone;

		public static int JobTotal;

		private static readonly string[][] Known = new string[16][]
		{
			new string[4] { "^retroarch\\.exe$", "RetroArch", "libretro/RetroArch", "https://github.com/libretro/RetroArch/releases" },
			new string[4] { "^pcsx2", "PCSX2", "PCSX2/pcsx2", "https://github.com/PCSX2/pcsx2/releases" },
			new string[4] { "^duckstation", "DuckStation", "stenzek/duckstation", "https://github.com/stenzek/duckstation/releases" },
			new string[4] { "^ppsspp", "PPSSPP", "hrydgard/ppsspp", "https://github.com/hrydgard/ppsspp/releases" },
			new string[4] { "^rpcs3\\.exe$", "RPCS3", "RPCS3/rpcs3-binaries-win", "https://github.com/RPCS3/rpcs3-binaries-win/releases" },
			new string[4] { "^vita3k", "Vita3K", "Vita3K/Vita3K", "https://github.com/Vita3K/Vita3K/releases" },
			new string[4] { "^xenia", "Xenia Canary", "xenia-canary/xenia-canary-releases", "https://github.com/xenia-canary/xenia-canary-releases/releases" },
			new string[4] { "^xemu", "xemu", "xemu-project/xemu", "https://github.com/xemu-project/xemu/releases" },
			new string[4] { "^cemu", "Cemu", "cemu-project/Cemu", "https://github.com/cemu-project/Cemu/releases" },
			new string[4] { "^melonds", "melonDS", "melonDS-emu/melonDS", "https://github.com/melonDS-emu/melonDS/releases" },
			new string[4] { "^azahar", "Azahar", "azahar-emu/azahar", "https://github.com/azahar-emu/azahar/releases" },
			new string[4] { "^flycast", "Flycast", "flyinghead/flycast", "https://github.com/flyinghead/flycast/releases" },
			new string[4] { "^mgba", "mGBA", "mgba-emu/mgba", "https://github.com/mgba-emu/mgba/releases" },
			new string[4] { "^mame", "MAME", "mamedev/mame", "https://github.com/mamedev/mame/releases" },
			new string[4] { "^snes9x", "Snes9x", "snes9xgit/snes9x", "https://github.com/snes9xgit/snes9x/releases" },
			new string[4] { "^dolphin", "Dolphin", "", "https://dolphin-emu.org/download/" }
		};

		private static string CoresDir(string raExe)
		{
			return Bridge.RetroDirPublic(raExe, "libretro_directory", "cores");
		}

		private static IEnumerable<string> ConfiguredExes()
		{
			return (from p in Store.LoadProfiles().Values
				where p != null && !string.IsNullOrEmpty(p.exe) && File.Exists(p.exe)
				select Path.GetFullPath(p.exe)).Distinct(StringComparer.OrdinalIgnoreCase);
		}

		public static string CoreCrc(string dllName)
		{
			try
			{
				string[] value;
				return CoreIndex(false).TryGetValue(dllName, out value) ? value[1] : "";
			}
			catch
			{
				return "";
			}
		}

		/* CRC do índice oficial baixado agora (o guardado pode ter até 6 h; um núcleo atualizado nesse meio tempo não bateria) */
		public static string CoreCrcFresh(string dllName)
		{
			try
			{
				string[] value;
				return CoreIndex(true).TryGetValue(dllName, out value) ? value[1] : "";
			}
			catch
			{
				return "";
			}
		}

		private static Dictionary<string, string[]> CoreIndex(bool fresh)
		{
			string path = Path.Combine(Store.Dir, "ports-cache", "libretro-cores.txt");
			string text;
			if (!fresh && File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalHours < 6.0)
			{
				text = File.ReadAllText(path);
			}
			else
			{
				text = Util.HttpText("https://buildbot.libretro.com/nightly/windows/x86_64/latest/.index-extended", 30000, null);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, text);
			}
			Dictionary<string, string[]> dictionary = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
			string[] array = text.Split('\n');
			foreach (string text2 in array)
			{
				string[] array2 = text2.Trim().Split(' ');
				if (array2.Length == 3 && array2[2].EndsWith(".dll.zip"))
				{
					dictionary[array2[2].Substring(0, array2[2].Length - 4)] = new string[2]
					{
						array2[0],
						array2[1].ToLowerInvariant()
					};
				}
			}
			return dictionary;
		}

		private static string LocalCrc(string file)
		{
			FileInfo fileInfo = new FileInfo(file);
			string text = fileInfo.Length + "|" + fileInfo.LastWriteTimeUtc.Ticks;
			lock (gate)
			{
				KeyValuePair<string, string> value;
				if (crcCache.TryGetValue(file, out value) && value.Key == text)
				{
					return value.Value;
				}
			}
			string text2 = Crc.OfFile(file);
			lock (gate)
			{
				crcCache[file] = new KeyValuePair<string, string>(text, text2);
				return text2;
			}
		}

		private static string Ver(string s)
		{
			Match m = Regex.Match(s ?? "", "(\\d+)\\.(\\d+)(?:\\.(\\d+))?(?:\\.(\\d+))?");
			if (!m.Success)
			{
				return "";
			}
			return string.Join(".", from i in Enumerable.Range(1, 4)
				select (!m.Groups[i].Success) ? "000000" : int.Parse(m.Groups[i].Value).ToString("D6"));
		}

		public static List<Dictionary<string, object>> Cores(bool fresh)
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			string text = ConfiguredExes().FirstOrDefault((string e) => Regex.IsMatch(Path.GetFileName(e), "^retroarch\\.exe$", RegexOptions.IgnoreCase));
			if (text == null)
			{
				return list;
			}
			string path = CoresDir(text);
			if (!Directory.Exists(path))
			{
				return list;
			}
			Dictionary<string, string[]> dictionary = CoreIndex(fresh);
			string[] files = Directory.GetFiles(path, "*_libretro.dll");
			foreach (string text2 in files)
			{
				string fileName = Path.GetFileName(text2);
				string[] value;
				if (dictionary.TryGetValue(fileName, out value))
				{
					string text3 = LocalCrc(text2);
					list.Add(new Dictionary<string, object>
					{
						{
							"core",
							fileName.Replace("_libretro.dll", "")
						},
						{ "file", text2 },
						{
							"update",
							text3 != value[1]
						},
						{
							"date",
							value[0]
						},
						{
							"localDate",
							File.GetLastWriteTime(text2).ToString("yyyy-MM-dd")
						},
						{
							"sizeMb",
							Math.Round((double)new FileInfo(text2).Length / 1048576.0, 1)
						}
					});
				}
			}
			return list;
		}

		public static List<Dictionary<string, object>> Emulators()
		{
			List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
			foreach (string item in ConfiguredExes())
			{
				Dictionary<string, object> one = ExeStatus(item);
				if (one != null) list.Add(one);
			}
			return list;
		}

		// Versão instalada x versão mais nova (GitHub, com cache de 1 h) de um emulador conhecido; null se não for conhecido.
		public static Dictionary<string, object> ExeStatus(string item)
		{
			{
				string file = Path.GetFileName(item);
				string[] array = Known.FirstOrDefault((string[] x) => Regex.IsMatch(file, x[0], RegexOptions.IgnoreCase));
				if (array == null)
				{
					return null;
				}
				FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(item);
				string text = (versionInfo.ProductVersion ?? "").Trim();
				if (Ver(text) == "")
				{
					text = (versionInfo.FileVersion ?? "").Trim();
				}
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("name", array[1]);
				dictionary.Add("exe", item);
				dictionary.Add("local", text);
				dictionary.Add("page", array[3]);
				dictionary.Add("latest", "");
				dictionary.Add("status", "unknown");
				dictionary.Add("localDate", File.GetLastWriteTime(item).ToString("yyyy-MM-dd"));
				Dictionary<string, object> dictionary2 = dictionary;
				if (array[2].Length > 0)
				{
					try
					{
						Dictionary<string, object> d = PortManager.Release(array[2], false);
						string text2 = Util.S(d, "tag_name");
						string text3 = Util.S(d, "published_at");
						dictionary2["latest"] = text2;
						dictionary2["date"] = ((text3.Length >= 10) ? text3.Substring(0, 10) : text3);
						string text4 = Ver(text);
						string text5 = Ver(text2);
						DateTime result;
						if (text4.Length > 0 && text5.Length > 0)
						{
							dictionary2["status"] = ((string.CompareOrdinal(text5, text4) > 0) ? "update" : "ok");
						}
						else if (DateTime.TryParse(text3, null, DateTimeStyles.AdjustToUniversal, out result))
						{
							dictionary2["status"] = ((File.GetLastWriteTimeUtc(item) < result.AddDays(-2.0)) ? "update" : "ok");
						}
					}
					catch (Exception ex)
					{
						dictionary2["error"] = ex.Message;
					}
				}
				return dictionary2;
			}
		}

		public static object Check(bool fresh)
		{
			Util.NetFailed = false;
			string value = "";
			object value2;
			try
			{
				value2 = Cores(fresh);
			}
			catch (Exception ex)
			{
				value2 = new List<object>();
				value = ex.Message;
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("cores", value2);
			dictionary.Add("coreError", value);
			dictionary.Add("emulators", Emulators());
			dictionary.Add("job", new Dictionary<string, object>
			{
				{ "state", JobState },
				{ "message", JobMessage },
				{ "done", JobDone },
				{ "total", JobTotal }
			});
			return dictionary;
		}

		public static bool RetroArchRunning()
		{
			try
			{
				Process[] processesByName = Process.GetProcessesByName("retroarch");
				int num = 0;
				if (num < processesByName.Length)
				{
					Process process = processesByName[num];
					process.Dispose();
					return true;
				}
			}
			catch
			{
			}
			return false;
		}

		public static void StartCoreUpdate(IEnumerable<string> only, int minAgeDays)
		{
			lock (gate)
			{
				if (JobState == "running")
				{
					throw new ApiException("Já estou atualizando os núcleos.", 409);
				}
				JobState = "running";
				JobMessage = "Procurando núcleos…";
				JobDone = 0;
				JobTotal = 0;
			}
			HashSet<string> pick = ((only == null) ? null : new HashSet<string>(only, StringComparer.OrdinalIgnoreCase));
			Thread thread = new Thread(() =>
			{
				List<string> list = new List<string>();
				List<string> list2 = new List<string>();
				try
				{
					if (RetroArchRunning())
					{
						throw new Exception("Feche o RetroArch para atualizar os núcleos.");
					}
					Dictionary<string, string[]> dictionary = CoreIndex(true);
					List<Dictionary<string, object>> list3 = (from c in Cores(false)
						where Util.B(c, "update") && (pick == null || pick.Contains(Util.S(c, "core"))) && (DateTime.Now - File.GetLastWriteTime(Util.S(c, "file"))).TotalDays >= (double)minAgeDays
						select c).ToList();
					JobTotal = list3.Count;
					foreach (Dictionary<string, object> item in list3)
					{
						if (RetroArchRunning())
						{
							list2.Add("(RetroArch aberto)");
							break;
						}
						string text = Util.S(item, "file");
						string name = Path.GetFileName(text);
						JobMessage = "Atualizando " + Util.S(item, "core") + " (" + (JobDone + 1) + " de " + JobTotal + ")…";
						try
						{
							byte[] buffer = Util.Http("https://buildbot.libretro.com/nightly/windows/x86_64/latest/" + Uri.EscapeDataString(name) + ".zip", 600000, 943718400, null);
							string text2 = text + ".novo";
							using (ZipArchive zipArchive = new ZipArchive(new MemoryStream(buffer)))
							{
								ZipArchiveEntry zipArchiveEntry = zipArchive.Entries.FirstOrDefault((ZipArchiveEntry x) => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
								if (zipArchiveEntry == null)
								{
									throw new Exception("o pacote não traz " + name);
								}
								using (Stream stream = zipArchiveEntry.Open())
								{
									using (FileStream destination = File.Create(text2))
									{
										stream.CopyTo(destination);
									}
								}
							}
							string[] value;
							dictionary.TryGetValue(name, out value);
							if (value != null && Crc.OfFile(text2) != value[1])
							{
								File.Delete(text2);
								throw new Exception("o arquivo baixado não confere (CRC)");
							}
							string text3 = Path.Combine(Path.GetDirectoryName(text), "_anteriores");
							Directory.CreateDirectory(text3);
							File.Copy(text, Path.Combine(text3, name), true);
							File.Copy(text2, text, true);
							File.Delete(text2);
							list.Add(Util.S(item, "core"));
						}
						catch (Exception ex)
						{
							list2.Add(Util.S(item, "core") + ": " + ex.Message);
							Store.Warn("Núcleo " + name + ": " + ex.Message);
						}
						JobDone++;
					}
					JobMessage = ((list.Count == 0 && list2.Count == 0) ? "Todos os núcleos já estão na versão mais nova." : (((list.Count > 0) ? (list.Count + " núcleo(s) atualizado(s): " + string.Join(", ", list) + ".") : "") + ((list2.Count > 0) ? (" Falhou: " + string.Join("; ", list2)) : "")));
					if (list.Count > 0)
					{
						Store.Info("Núcleos atualizados: " + string.Join(", ", list));
					}
				}
				catch (Exception ex2)
				{
					JobMessage = ex2.Message;
				}
				finally
				{
					lock (gate)
					{
						JobState = "done";
					}
				}
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			Thread thread2 = thread;
			thread2.Start();
		}
	}
}
