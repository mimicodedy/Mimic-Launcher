using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ArcadeHub
{
	public static class ArchiveInspector
	{
		private static readonly object sevenZipLock = new object();

		private static readonly object archiveCacheLock = new object();

		private static readonly Dictionary<string, List<ArchiveEntryInfo>> archiveCache = new Dictionary<string, List<ArchiveEntryInfo>>(StringComparer.OrdinalIgnoreCase);

		private static readonly Queue<string> archiveCacheOrder = new Queue<string>();

		private static string sevenZipPath = null;

		private static bool sevenZipSearched = false;

		public static bool HasSevenZip()
		{
			return !string.IsNullOrEmpty(FindSevenZip());
		}

		public static string ExtractPrimary(string archivePath, string cacheRoot)
		{
			string text = FindSevenZip();
			if (string.IsNullOrEmpty(text))
			{
				throw new InvalidOperationException("Para abrir arquivos RAR, instale o 7-Zip e tente novamente.");
			}
			List<ArchiveEntryInfo> list = Inspect(archivePath, 2048);
			List<ArchiveEntryInfo> source = list.Where((ArchiveEntryInfo x) => !string.IsNullOrEmpty(x.Extension) && !new string[14]
			{
				"nfo", "txt", "xml", "jpg", "jpeg", "png", "gif", "bmp", "pdf", "md5",
				"sfv", "sha1", "ini", "cfg"
			}.Contains(x.Extension)).ToList();
			ArchiveEntryInfo archiveEntryInfo = source.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "cue" || x.Extension == "m3u") ?? source.OrderByDescending((ArchiveEntryInfo x) => x.Size).FirstOrDefault();
			if (archiveEntryInfo == null)
			{
				throw new InvalidOperationException("Não encontrei um arquivo de jogo dentro deste arquivo compactado.");
			}
			if (archiveEntryInfo.Name.IndexOf('"') >= 0 || archiveEntryInfo.Name.IndexOf('*') >= 0 || archiveEntryInfo.Name.IndexOf('?') >= 0)
			{
				throw new InvalidOperationException("O nome interno do arquivo não é seguro para extração automática. Extraia manualmente.");
			}
			if (list.Count >= 2048)
			{
				throw new InvalidOperationException("O arquivo contém muitos itens para extração automática. Extraia manualmente e adicione a pasta do jogo.");
			}
			if (source.Sum((ArchiveEntryInfo x) => x.Size) > 21474836480L)
			{
				throw new InvalidOperationException("O conteúdo compactado ultrapassa o limite de extração automática de 20 GB.");
			}
			FileInfo fileInfo = new FileInfo(archivePath);
			string path;
			using (SHA256 sHA = SHA256.Create())
			{
				string s = Path.GetFullPath(archivePath).ToLowerInvariant() + "|" + fileInfo.Length + "|" + fileInfo.LastWriteTimeUtc.Ticks;
				byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(s));
				path = BitConverter.ToString(array).Replace("-", "").Substring(0, 20)
					.ToLowerInvariant();
			}
			string text2 = Path.Combine(cacheRoot, path);
			Directory.CreateDirectory(text2);
			string text3 = Path.Combine(text2, Path.GetFileName(archiveEntryInfo.Name));
			if (File.Exists(text3))
			{
				return text3;
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "e -y -o\"" + text2 + "\" \"" + archivePath + "\" \"" + archiveEntryInfo.Name + "\"");
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = false;
			processStartInfo.RedirectStandardError = false;
			using (Process process = Process.Start(processStartInfo))
			{
				if (process == null)
				{
					throw new InvalidOperationException("Não foi possível iniciar o 7-Zip.");
				}
				if (!process.WaitForExit(120000))
				{
					try
					{
						process.Kill();
					}
					catch
					{
					}
					throw new InvalidOperationException("A extração demorou demais e foi cancelada.");
				}
				if (process.ExitCode != 0 || !File.Exists(text3))
				{
					throw new InvalidOperationException("O 7-Zip não conseguiu extrair o arquivo principal do jogo.");
				}
				return text3;
			}
		}

		public static List<ArchiveEntryInfo> Inspect(string path, int maxEntries)
		{
			string text = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
			if (text != "zip" && text != "7z" && text != "rar")
			{
				return new List<ArchiveEntryInfo>();
			}
			string text2;
			try
			{
				FileInfo fileInfo = new FileInfo(path);
				text2 = fileInfo.FullName.ToLowerInvariant() + "|" + fileInfo.Length + "|" + fileInfo.LastWriteTimeUtc.Ticks;
			}
			catch
			{
				text2 = path.ToLowerInvariant();
			}
			lock (archiveCacheLock)
			{
				List<ArchiveEntryInfo> value;
				if (archiveCache.TryGetValue(text2, out value))
				{
					return value.Take(Math.Max(1, maxEntries)).ToList();
				}
			}
			List<ArchiveEntryInfo> list = ((text == "zip") ? ZipEntries(path, 2048) : SevenZipEntries(path, 2048));
			lock (archiveCacheLock)
			{
				archiveCache[text2] = list;
				archiveCacheOrder.Enqueue(text2);
				while (archiveCacheOrder.Count > 512)
				{
					string key = archiveCacheOrder.Dequeue();
					archiveCache.Remove(key);
				}
			}
			return list.Take(Math.Max(1, maxEntries)).ToList();
		}

		public static List<string> Crcs(string path)
		{
			return (from x in Inspect(path, 2048)
				where !string.IsNullOrEmpty(x.Crc) && !string.IsNullOrEmpty(x.Extension) && !IsMetadataExtension(x.Extension) && !Path.GetFileName(x.Name).StartsWith("._", StringComparison.Ordinal)
				select x.Crc.ToLowerInvariant()).Distinct().ToList();
		}

		private static bool IsMetadataExtension(string ext)
		{
			return new string[29]
			{
				"nfo", "txt", "xml", "jpg", "jpeg", "png", "gif", "bmp", "webp", "avif",
				"pdf", "md5", "sfv", "sha1", "ini", "cfg", "dat", "json", "db", "sav",
				"srm", "state", "ips", "ups", "bps", "url", "log", "cue", "m3u"
			}.Contains((ext ?? "").ToLowerInvariant());
		}

		private static List<ArchiveEntryInfo> ZipEntries(string path, int maxEntries)
		{
			List<ArchiveEntryInfo> list = new List<ArchiveEntryInfo>();
			try
			{
				using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					long length = fileStream.Length;
					if (length < 22)
					{
						return list;
					}
					int num = (int)Math.Min(length, 65557L);
					byte[] array = new byte[num];
					fileStream.Position = length - num;
					ReadFully(fileStream, array);
					int num2 = -1;
					for (int num3 = num - 22; num3 >= 0; num3--)
					{
						if (array[num3] == 80 && array[num3 + 1] == 75 && array[num3 + 2] == 5 && array[num3 + 3] == 6)
						{
							num2 = num3;
							break;
						}
					}
					if (num2 < 0)
					{
						return list;
					}
					int num4 = BitConverter.ToUInt16(array, num2 + 10);
					uint num5 = BitConverter.ToUInt32(array, num2 + 12);
					uint num6 = BitConverter.ToUInt32(array, num2 + 16);
					if (num4 == 65535 || num5 == uint.MaxValue || num6 == uint.MaxValue || num5 > 67108864)
					{
						return list;
					}
					byte[] array2 = new byte[num5];
					fileStream.Position = num6;
					ReadFully(fileStream, array2);
					int num7 = 0;
					Encoding encoding;
					try
					{
						encoding = Encoding.GetEncoding(437);
					}
					catch
					{
						encoding = Encoding.Default;
					}
					for (int i = 0; i < num4; i++)
					{
						if (num7 + 46 > array2.Length)
						{
							break;
						}
						if (list.Count >= maxEntries)
						{
							break;
						}
						if (BitConverter.ToUInt32(array2, num7) != 33639248)
						{
							break;
						}
						ushort num8 = BitConverter.ToUInt16(array2, num7 + 8);
						uint num9 = BitConverter.ToUInt32(array2, num7 + 16);
						uint num10 = BitConverter.ToUInt32(array2, num7 + 24);
						int num11 = BitConverter.ToUInt16(array2, num7 + 28);
						int num12 = BitConverter.ToUInt16(array2, num7 + 30);
						int num13 = BitConverter.ToUInt16(array2, num7 + 32);
						if (num7 + 46 + num11 + num12 + num13 <= array2.Length)
						{
							byte[] array3 = new byte[num11];
							Buffer.BlockCopy(array2, num7 + 46, array3, 0, num11);
							string text = (((num8 & 0x800) != 0) ? Encoding.UTF8 : encoding).GetString(array3).Replace('\\', '/');
							if (text.Length > 0 && !text.EndsWith("/") && num10 != 0)
							{
								list.Add(new ArchiveEntryInfo
								{
									Name = text,
									Extension = Path.GetExtension(text).TrimStart('.').ToLowerInvariant(),
									Crc = num9.ToString("x8"),
									Size = num10
								});
							}
							num7 += 46 + num11 + num12 + num13;
							continue;
						}
						break;
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private static void ReadFully(Stream stream, byte[] buffer)
		{
			int num;
			for (int i = 0; i < buffer.Length; i += num)
			{
				num = stream.Read(buffer, i, buffer.Length - i);
				if (num <= 0)
				{
					break;
				}
			}
		}

		public static string FindSevenZip()
		{
			lock (sevenZipLock)
			{
				if (sevenZipSearched)
				{
					return sevenZipPath;
				}
				sevenZipSearched = true;
				List<string> list = new List<string>();
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
				string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
				if (!string.IsNullOrEmpty(folderPath))
				{
					list.Add(Path.Combine(folderPath, "7-Zip\\7z.exe"));
				}
				if (!string.IsNullOrEmpty(folderPath2))
				{
					list.Add(Path.Combine(folderPath2, "7-Zip\\7z.exe"));
				}
				string text = Environment.GetEnvironmentVariable("PATH") ?? "";
				string[] array = text.Split(';');
				foreach (string text2 in array)
				{
					if (!string.IsNullOrWhiteSpace(text2))
					{
						list.Add(Path.Combine(text2.Trim(), "7z.exe"));
						list.Add(Path.Combine(text2.Trim(), "7zz.exe"));
						list.Add(Path.Combine(text2.Trim(), "7za.exe"));
					}
				}
				list.Add(BundledSevenZip);   // por último: o 7zr.exe que o mimic baixa sozinho (só abre .7z)
				sevenZipPath = list.FirstOrDefault((string candidate) => File.Exists(candidate));
				return sevenZipPath;
			}
		}

		// 7zr.exe (versão de linha de comando do próprio 7-Zip) guardado na pasta do mimic.
		public static string BundledSevenZip { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ferramentas", "7zr.exe"); } }

		// Para o leigo não travar em "instale o 7-Zip": baixa o 7zr.exe oficial (7-zip.org) quando um emulador vem em .7z.
		public static void EnsureSevenZip()
		{
			if (HasSevenZip()) return;
			string dest = BundledSevenZip;
			Directory.CreateDirectory(Path.GetDirectoryName(dest));
			byte[] data = Util.Http("https://www.7-zip.org/a/7zr.exe", 60000, 5242880, null);
			if (data == null || data.Length < 100000 || data[0] != (byte)'M' || data[1] != (byte)'Z')
				throw new InvalidOperationException("não consegui baixar o 7-Zip (7-zip.org)");
			string part = dest + ".part";
			File.WriteAllBytes(part, data);
			if (File.Exists(dest)) File.Delete(dest);
			File.Move(part, dest);
			lock (sevenZipLock) { sevenZipSearched = false; sevenZipPath = null; }
			Store.Info("7-Zip (7zr.exe) baixado para " + dest);
		}

		private static List<ArchiveEntryInfo> SevenZipEntries(string path, int maxEntries)
		{
			List<ArchiveEntryInfo> list = new List<ArchiveEntryInfo>();
			string text = FindSevenZip();
			if (string.IsNullOrEmpty(text))
			{
				return list;
			}
			Process process = null;
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "l -slt -sccUTF-8 \"" + path + "\"");
				processStartInfo.UseShellExecute = false;
				processStartInfo.CreateNoWindow = true;
				processStartInfo.RedirectStandardOutput = true;
				processStartInfo.RedirectStandardError = false;
				process = Process.Start(processStartInfo);
				if (process == null)
				{
					return list;
				}
				string text2 = null;
				string crc = "";
				long result = 0L;
				bool flag = false;
				string text3;
				while ((text3 = process.StandardOutput.ReadLine()) != null)
				{
					if (text3.Length == 0)
					{
						if (!string.IsNullOrEmpty(text2) && !flag && result > 0)
						{
							string text4 = text2.Replace('\\', '/');
							list.Add(new ArchiveEntryInfo
							{
								Name = text4,
								Extension = Path.GetExtension(text4).TrimStart('.').ToLowerInvariant(),
								Crc = crc,
								Size = result
							});
							if (list.Count >= maxEntries)
							{
								try
								{
									process.Kill();
								}
								catch
								{
								}
								break;
							}
						}
						text2 = null;
						crc = "";
						result = 0L;
						flag = false;
						continue;
					}
					int num = text3.IndexOf(" = ", StringComparison.Ordinal);
					if (num > 0)
					{
						string text5 = text3.Substring(0, num).Trim();
						string text6 = text3.Substring(num + 3).Trim();
						switch (text5)
						{
						case "Path":
							text2 = text6;
							break;
						case "Size":
							long.TryParse(text6, out result);
							break;
						case "CRC":
							crc = text6.ToLowerInvariant();
							break;
						case "Folder":
							flag = text6 == "+";
							break;
						}
					}
				}
				if (!string.IsNullOrEmpty(text2) && !flag && result > 0 && list.Count < maxEntries)
				{
					string text7 = text2.Replace('\\', '/');
					list.Add(new ArchiveEntryInfo
					{
						Name = text7,
						Extension = Path.GetExtension(text7).TrimStart('.').ToLowerInvariant(),
						Crc = crc,
						Size = result
					});
				}
				if (!process.HasExited)
				{
					process.WaitForExit(15000);
				}
				if (!process.HasExited)
				{
					try
					{
						process.Kill();
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
			finally
			{
				if (process != null)
				{
					process.Dispose();
				}
			}
			return list;
		}

		public static string InferSystem(IEnumerable<ArchiveEntryInfo> entries)
		{
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			foreach (ArchiveEntryInfo entry in entries)
			{
				string text = (entry.Name ?? "").Replace('\\', '/').ToLowerInvariant();
				string text2 = "";
				if (!text.Contains("ps3_game/usrdir/eboot.bin") && !text.Contains("ps3_game/param.sfo"))
				{
					if (text.Contains("code/main.rpx"))
					{
						text2 = "wiiu";
					}
					else if (!text.EndsWith("/default.xex") && !text.EndsWith("default.xex"))
					{
						text2 = ((!text.EndsWith("/default.xbe") && !text.EndsWith("default.xbe")) ? SystemByExtension(entry.Extension) : "xbox");
					}
					else
					{
						text2 = "x360";
					}
				}
				else
				{
					text2 = "ps3";
				}
				if (text2.Length != 0)
				{
					int value;
					dictionary.TryGetValue(text2, out value);
					dictionary[text2] = value + 1;
				}
			}
			if (dictionary.Count == 0)
			{
				if (entries.Any((ArchiveEntryInfo x) => x.Extension == "cue" || x.Extension == "m3u"))
				{
					return "";
				}
				string[] arcadeParts = new string[14]
				{
					"bin", "rom", "pal", "key", "dat", "gfx", "snd", "spr", "ic", "prg",
					"cpu1", "cpu2", "cpu3", "mcu"
				};
				List<ArchiveEntryInfo> list = entries.Where((ArchiveEntryInfo x) => !IsMetadataExtension(x.Extension)).ToList();
				if (list.Count >= 2 && list.Count <= 64 && list.All((ArchiveEntryInfo x) => arcadeParts.Contains(x.Extension)))
				{
					return "arcade";
				}
				return "";
			}
			KeyValuePair<string, int> keyValuePair = dictionary.OrderByDescending((KeyValuePair<string, int> x) => x.Value).First();
			int num = dictionary.Values.Sum();
			if (keyValuePair.Value < 1 || keyValuePair.Value * 10 < num * 6)
			{
				return "";
			}
			return keyValuePair.Key;
		}

		private static string SystemByExtension(string ext)
		{
			switch ((ext ?? "").ToLowerInvariant())
			{
			case "nes":
			case "fds":
			case "unf":
			case "unif":
				return "nes";
			case "sfc":
			case "smc":
			case "fig":
			case "swc":
				return "snes";
			case "gba":
			case "agb":
				return "gba";
			case "gb":
				return "gameboy";
			case "gbc":
				return "gbc";
			case "nds":
				return "nds";
			case "3ds":
			case "cci":
			case "cxi":
			case "cia":
				return "3ds";
			case "n64":
			case "z64":
			case "v64":
				return "n64";
			case "md":
			case "gen":
			case "smd":
				return "genesis";
			case "32x":
				return "sega32x";
			case "sms":
				return "mastersystem";
			case "gg":
				return "gamegear";
			case "sg":
				return "sg1000";
			case "a26":
				return "atari2600";
			case "a78":
				return "atari7800";
			case "pce":
				return "pcengine";
			case "lnx":
				return "lynx";
			case "vb":
				return "virtualboy";
			case "ngp":
				return "neogeopocket";
			case "ngc":
				return "neogeopocketcolor";
			case "ws":
				return "wonderswan";
			case "wsc":
				return "wonderswancolor";
			case "j64":
				return "jaguar";
			case "xex":
				return "x360";
			case "xbe":
				return "xbox";
			default:
				return "";
			}
		}

		public static string GuessTitle(IEnumerable<ArchiveEntryInfo> entries)
		{
			List<ArchiveEntryInfo> source = (entries ?? Enumerable.Empty<ArchiveEntryInfo>()).ToList();
			ArchiveEntryInfo archiveEntryInfo = source.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "m3u") ?? source.FirstOrDefault((ArchiveEntryInfo x) => x.Extension == "cue");
			if (archiveEntryInfo != null)
			{
				return Path.GetFileNameWithoutExtension(archiveEntryInfo.Name);
			}
			List<ArchiveEntryInfo> list = source.Where((ArchiveEntryInfo x) => !string.IsNullOrEmpty(x.Extension) && !IsMetadataExtension(x.Extension)).ToList();
			if (list.Count == 1)
			{
				return Path.GetFileNameWithoutExtension(list[0].Name);
			}
			return "";
		}
	}
}
