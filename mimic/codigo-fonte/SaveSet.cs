using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class SaveSet
	{
		public class Ctx
		{
			public string gameId = "";

			public string retroExe = "";

			public string gameDir = "";
		}

		public class Entry
		{
			public string token;

			public string rel;

			public string path;

			public string sha;

			public long size;
		}

		private static readonly HashSet<string> blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			".exe", ".dll", ".iso", ".chd", ".cso", ".zso", ".rvz", ".wbfs", ".gcz", ".wia",
			".nsp", ".xci", ".z64", ".n64", ".v64", ".sfc", ".smc", ".nds", ".3ds", ".cia",
			".pkg", ".xex", ".gba", ".gbc", ".nes", ".md", ".gen", ".cue", ".gdi", ".cdi",
			".7z", ".rar", ".zip", ".pbp", ".elf", ".self", ".keys"
		};

		private static string RetroFor(Ctx c)
		{
			if (!string.IsNullOrEmpty(c.retroExe) && File.Exists(c.retroExe))
			{
				return c.retroExe;
			}
			foreach (Profile value in Store.LoadProfiles().Values)
			{
				if (value != null && !string.IsNullOrEmpty(value.exe) && Regex.IsMatch(Path.GetFileName(value.exe), "^retroarch", RegexOptions.IgnoreCase) && File.Exists(value.exe))
				{
					return value.exe;
				}
			}
			return "";
		}

		public static List<KeyValuePair<string, string>> Bases(Ctx c)
		{
			List<KeyValuePair<string, string>> b = new List<KeyValuePair<string, string>>();
			Action<string, string> action = (string t, string p) =>
			{
				if (!string.IsNullOrEmpty(p))
				{
					try
					{
						b.Add(new KeyValuePair<string, string>(t, Path.GetFullPath(p).TrimEnd('\\')));
					}
					catch
					{
					}
				}
			};
			action("{custom}", SaveBackups.CustomFolder(c.gameId));
			if (c.gameId.StartsWith("rport_"))
			{
				try
				{
					action("{port}", PortManager.FolderOf(c.gameId.Substring(6)));
				}
				catch
				{
				}
			}
			string text = RetroFor(c);
			if (text.Length > 0)
			{
				action("{ra-saves}", Bridge.RetroDirPublic(text, "savefile_directory", "saves"));
				action("{ra-states}", Bridge.RetroDirPublic(text, "savestate_directory", "states"));
			}
			action("{gamedir}", c.gameDir);
			action("{documents}", Environment.GetFolderPath(Environment.SpecialFolder.Personal));
			action("{local}", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
			action("{appdata}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
			action("{home}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
			return b;
		}

		public static string Sha(string file)
		{
			using (SHA256 sHA = SHA256.Create())
			{
				using (FileStream inputStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					return BitConverter.ToString(sHA.ComputeHash(inputStream)).Replace("-", "").ToLowerInvariant();
				}
			}
		}

		public static string ShaBytes(byte[] d)
		{
			using (SHA256 sHA = SHA256.Create())
			{
				return BitConverter.ToString(sHA.ComputeHash(d)).Replace("-", "").ToLowerInvariant();
			}
		}

		public static List<Entry> Describe(Ctx c, List<string> files)
		{
			List<KeyValuePair<string, string>> source = Bases(c);
			List<Entry> list = new List<Entry>();
			foreach (string file in files)
			{
				string full;
				try
				{
					full = Path.GetFullPath(file);
				}
				catch
				{
					continue;
				}
				KeyValuePair<string, string> keyValuePair = (from x in source
					where full.StartsWith(x.Value + "\\", StringComparison.OrdinalIgnoreCase)
					orderby x.Value.Length descending
					select x).FirstOrDefault();
				string token = keyValuePair.Key ?? "{abs}";
				string rel = ((keyValuePair.Key == null) ? full : full.Substring(keyValuePair.Value.Length + 1));
				try
				{
					list.Add(new Entry
					{
						token = token,
						rel = rel,
						path = full,
						size = new FileInfo(full).Length,
						sha = Sha(full)
					});
				}
				catch
				{
				}
			}
			return list;
		}

		public static string Fingerprint(IEnumerable<Entry> entries)
		{
			string s = string.Join("\n", entries.Select((Entry e) => e.token + "/" + e.rel.Replace('\\', '/').ToLowerInvariant() + "|" + e.sha).OrderBy((string x) => x, StringComparer.Ordinal));
			return ShaBytes(Encoding.UTF8.GetBytes(s));
		}

		public static bool IsCloudSafe(Entry e)
		{
			if (!blocked.Contains(Path.GetExtension(e.rel)))
			{
				return e.size <= 67108864;
			}
			return false;
		}

		public static Dictionary<string, object> ReadManifest(string zip)
		{
			using (ZipArchive zipArchive = ZipFile.OpenRead(zip))
			{
				ZipArchiveEntry entry = zipArchive.GetEntry("arcadehub-save.json");
				if (entry == null)
				{
					return null;
				}
				using (StreamReader streamReader = new StreamReader(entry.Open(), Encoding.UTF8))
				{
					return Util.Dict(Util.ParseJson(streamReader.ReadToEnd()));
				}
			}
		}

		public static int Restore(string zip, Ctx c, List<string> knownRoots, out List<string> skipped)
		{
			return Restore(zip, c, knownRoots, out skipped, false);
		}

		public static int Restore(string zip, Ctx c, List<string> knownRoots, out List<string> skipped, bool dryRun)
		{
			List<string> source = (from x in (knownRoots ?? new List<string>()).Select((string x) =>
				{
					try
					{
						return Path.GetFullPath(x).TrimEnd('\\');
					}
					catch
					{
						return "";
					}
				})
				where x.Length > 0
				select x).ToList();
			skipped = new List<string>();
			Dictionary<string, string> dictionary = (from x in Bases(c)
				group x by x.Key).ToDictionary((IGrouping<string, KeyValuePair<string, string>> g) => g.Key, (IGrouping<string, KeyValuePair<string, string>> g) => g.First().Value);
			List<KeyValuePair<string, byte[]>> list = new List<KeyValuePair<string, byte[]>>();
			using (ZipArchive zipArchive = ZipFile.OpenRead(zip))
			{
				ZipArchiveEntry entry = zipArchive.GetEntry("arcadehub-save.json");
				if (entry == null)
				{
					throw new ApiException("Pacote sem índice.", 400);
				}
				Dictionary<string, object> dictionary2;
				using (StreamReader streamReader = new StreamReader(entry.Open(), Encoding.UTF8))
				{
					dictionary2 = Util.Dict(Util.ParseJson(streamReader.ReadToEnd()));
				}
				foreach (Dictionary<string, object> item in from x in Util.List(dictionary2.ContainsKey("files") ? dictionary2["files"] : null)
					select Util.Dict(x))
				{
					string text = Util.S(item, "token");
					string text2 = Util.S(item, "rel");
					string entryName = Util.S(item, "entry");
					string text3 = Util.S(item, "sha256");
					if (text3.Length != 64)
					{
						throw new ApiException("O pacote está incompleto (" + text2 + " sem conferência). Nada foi alterado.", 400);
					}
					string target;
					if (text == "{abs}")
					{
						target = text2;
					}
					else
					{
						if (text2.Length == 0 || Path.IsPathRooted(text2) || text2.Contains(":") || text2.Replace('/', '\\').Split('\\').Any((string x) => x == ".." || x == "."))
						{
							throw new ApiException("O pacote foi alterado (caminho inválido: " + text2 + "). Nada foi alterado.", 400);
						}
						string value;
						if (!dictionary.TryGetValue(text, out value))
						{
							skipped.Add(text2 + " (pasta " + text + " não existe neste PC)");
							continue;
						}
						target = Path.Combine(value, text2);
					}
					try
					{
						target = Path.GetFullPath(target);
					}
					catch
					{
						skipped.Add(text2);
						continue;
					}
					string value2;
					dictionary.TryGetValue(text, out value2);
					if (!((text == "{abs}") ? dictionary.Values.Any((string b) => target.StartsWith(b + "\\", StringComparison.OrdinalIgnoreCase)) : target.StartsWith(value2 + "\\", StringComparison.OrdinalIgnoreCase)))
					{
						throw new ApiException("O pacote foi alterado (" + text2 + " sairia da pasta de saves). Nada foi alterado.", 400);
					}
					Entry entry2 = new Entry();
					entry2.rel = text2;
					entry2.size = 0L;
					if (!IsCloudSafe(entry2))
					{
						skipped.Add(text2 + " (tipo de arquivo que não é save)");
						continue;
					}
					switch (text)
					{
					case "{abs}":
					case "{home}":
					case "{documents}":
					case "{local}":
					case "{appdata}":
						if (!source.Any((string r) => target.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)) && !Directory.Exists(Path.GetDirectoryName(target)))
						{
							skipped.Add(text2 + " (pasta não existe neste PC)");
							continue;
						}
						break;
					}
					ZipArchiveEntry entry3 = zipArchive.GetEntry(entryName);
					if (entry3 == null)
					{
						throw new ApiException("O pacote está incompleto (" + text2 + ").", 400);
					}
					if (entry3.Length > 67108864)
					{
						throw new ApiException("Arquivo grande demais no pacote.", 400);
					}
					byte[] array;
					using (Stream stream = entry3.Open())
					{
						using (MemoryStream memoryStream = new MemoryStream())
						{
							stream.CopyTo(memoryStream);
							array = memoryStream.ToArray();
						}
					}
					if (!ShaBytes(array).Equals(text3, StringComparison.OrdinalIgnoreCase))
					{
						throw new ApiException("O pacote está corrompido (" + text2 + " não confere). Nada foi alterado.", 400);
					}
					list.Add(new KeyValuePair<string, byte[]>(target, array));
				}
			}
			if (list.Count == 0)
			{
				throw new ApiException("Nenhum arquivo deste pacote tem lugar neste PC." + ((skipped.Count > 0) ? (" " + skipped[0]) : ""), 400);
			}
			if (dryRun)
			{
				return list.Count;
			}
			foreach (KeyValuePair<string, byte[]> item2 in list)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(item2.Key));
				string text4 = item2.Key + ".arcadehub-tmp";
				File.WriteAllBytes(text4, item2.Value);
				if (File.Exists(item2.Key))
				{
					File.Replace(text4, item2.Key, null);
				}
				else
				{
					File.Move(text4, item2.Key);
				}
			}
			return list.Count;
		}
	}
}
