using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class MemCards
	{
		private class Ps2Card
		{
			public byte[] raw;

			public int pageLen;

			public int ppc;

			public int rawPage;

			public int clusterSize;

			public uint allocOff;

			public uint rootCluster;

			public uint[] ifc = new uint[32];

			private Dictionary<uint, uint> fat;

			public byte[] Page(int n)
			{
				byte[] array = new byte[pageLen];
				Buffer.BlockCopy(raw, n * rawPage, array, 0, pageLen);
				return array;
			}

			public byte[] Cluster(uint n)
			{
				byte[] array = new byte[clusterSize];
				for (int i = 0; i < ppc; i++)
				{
					Buffer.BlockCopy(Page((int)(n * ppc + i)), 0, array, i * pageLen, pageLen);
				}
				return array;
			}

			public uint Next(uint cluster)
			{
				if (fat == null)
				{
					fat = new Dictionary<uint, uint>();
					int num = clusterSize / 4;
					uint num2 = 0u;
					uint[] array = ifc;
					foreach (uint num3 in array)
					{
						if (num3 == 0 || num3 == uint.MaxValue)
						{
							continue;
						}
						byte[] value = Cluster(num3);
						for (int j = 0; j < num; j++)
						{
							uint num4 = BitConverter.ToUInt32(value, j * 4);
							if (num4 == 0 || num4 == uint.MaxValue)
							{
								num2 += (uint)num;
								continue;
							}
							byte[] value2 = Cluster(num4);
							for (int k = 0; k < num; k++)
							{
								fat[num2++] = BitConverter.ToUInt32(value2, k * 4);
							}
						}
					}
				}
				uint value3;
				if (!fat.TryGetValue(cluster, out value3))
				{
					return uint.MaxValue;
				}
				return value3;
			}

			public byte[] ReadChain(uint start, long bytes)
			{
				MemoryStream memoryStream = new MemoryStream();
				uint num = start;
				int num2 = 0;
				while (memoryStream.Length < bytes && num2++ < 100000)
				{
					byte[] array = Cluster(num + allocOff);
					memoryStream.Write(array, 0, array.Length);
					uint num3 = Next(num);
					if ((num3 & 0x80000000u) == 0 || (num3 & 0x7FFFFFFF) == int.MaxValue)
					{
						break;
					}
					num = num3 & 0x7FFFFFFF;
				}
				byte[] array2 = memoryStream.ToArray();
				if (array2.Length > bytes)
				{
					Array.Resize(ref array2, (int)bytes);
				}
				return array2;
			}
		}

		private const int PS1_SIZE = 131072;

		private const int BLOCK = 8192;

		private const int FRAME = 128;

		private static readonly string BackupRoot = Path.Combine(Store.Dir, "memcards-backup");

		private static Encoding sjis;

		private static readonly string[] EmuProcs = new string[10] { "retroarch", "duckstation", "duckstation-qt-x64-releaseltcg", "pcsx2", "pcsx2-qt", "pcsx2-qtx64", "rpcs3", "epsxe", "mednafen", "xebra" };

		private static Encoding SJ
		{
			get
			{
				if (sjis == null)
				{
					try
					{
						sjis = Encoding.GetEncoding(932);
					}
					catch
					{
						sjis = Encoding.ASCII;
					}
				}
				return sjis;
			}
		}

		private static string ExeOf(string sys)
		{
			Dictionary<string, Profile> dictionary = Store.LoadProfiles();
			Profile value;
			if (!dictionary.TryGetValue(sys, out value) || value == null || string.IsNullOrEmpty(value.exe) || !File.Exists(value.exe))
			{
				return "";
			}
			return value.exe;
		}

		private static string Docs()
		{
			return Environment.GetFolderPath(Environment.SpecialFolder.Personal);
		}

		private static string HubCardDir(string sys)
		{
			return Path.Combine(Store.Dir, "memcards", sys);
		}

		public static List<string> Dirs(string sys)
		{
			List<string> list = new List<string>();
			list.Add(HubCardDir(sys));
			string text = ExeOf(sys);
			string text2 = ((text.Length > 0) ? Path.GetDirectoryName(text) : "");
			string text3 = Path.GetFileName(text).ToLowerInvariant();
			string text4 = HubSettings.Get("memcards." + sys);
			if (text4.Length > 0)
			{
				list.Add(text4);
			}
			switch (sys)
			{
			case "ps1":
				if (text3.StartsWith("retroarch"))
				{
					list.Add(Bridge.RetroDirPublic(text, "savefile_directory", "saves"));
				}
				if (text2.Length > 0)
				{
					list.Add(Path.Combine(text2, "memcards"));
					list.Add(Path.Combine(text2, "bios", "memcards"));
				}
				list.Add(Path.Combine(Docs(), "DuckStation", "memcards"));
				break;
			case "ps2":
				if (text2.Length > 0)
				{
					list.Add(Path.Combine(text2, "memcards"));
				}
				list.Add(Path.Combine(Docs(), "PCSX2", "memcards"));
				break;
			case "ps3":
				if (text2.Length > 0)
				{
					list.Add(Path.Combine(text2, "dev_hdd0", "home", "00000001", "savedata"));
				}
				break;
			}
			return (from x in list
				where !string.IsNullOrEmpty(x) && Directory.Exists(x)
				select Path.GetFullPath(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static void RequireClosed()
		{
			Process[] processes = Process.GetProcesses();
			foreach (Process process in processes)
			{
				string n;
				try
				{
					n = process.ProcessName.ToLowerInvariant();
				}
				catch
				{
					continue;
				}
				if (EmuProcs.Any((string x) => n.StartsWith(x)))
				{
					throw new ApiException("Feche o emulador antes de mexer no memory card (" + n + " está aberto).", 409);
				}
			}
		}

		private static string Backup(string sys, string path)
		{
			string text = Path.Combine(BackupRoot, sys);
			Directory.CreateDirectory(text);
			string text2 = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
			string text3 = Path.Combine(text, text2 + "__" + Util.SafeFileName(Path.GetFileName(path.TrimEnd('\\', '/')), 80));
			if (Directory.Exists(path))
			{
				ZipFile.CreateFromDirectory(path, text3 + ".zip", CompressionLevel.Optimal, true);
				return text3 + ".zip";
			}
			File.Copy(path, text3, true);
			return text3;
		}

		private static bool IsPs1Card(string f)
		{
			try
			{
				FileInfo fileInfo = new FileInfo(f);
				if (fileInfo.Length != 131072)
				{
					return false;
				}
				byte[] array = new byte[2];
				using (FileStream fileStream = File.OpenRead(f))
				{
					fileStream.Read(array, 0, 2);
				}
				return array[0] == 77 && array[1] == 67;
			}
			catch
			{
				return false;
			}
		}

		private static string Ps1Title(byte[] c, int block)
		{
			int num = block * 8192 + 4;
			int i;
			for (i = 0; i < 64 && c[num + i] != 0; i++)
			{
			}
			string text = SJ.GetString(c, num, i);
			try
			{
				text = text.Normalize(NormalizationForm.FormKC);
			}
			catch
			{
			}
			return Regex.Replace(text, "\\s+", " ").Trim();
		}

		private static string Ps1Icon(byte[] c, int block)
		{
			int num = block * 8192;
			if (c[num] != 83 || c[num + 1] != 67)
			{
				return "";
			}
			Color[] array = new Color[16];
			for (int i = 0; i < 16; i++)
			{
				int num2 = c[num + 96 + i * 2] | (c[num + 97 + i * 2] << 8);
				int red = (num2 & 0x1F) * 255 / 31;
				int green = ((num2 >> 5) & 0x1F) * 255 / 31;
				int blue = ((num2 >> 10) & 0x1F) * 255 / 31;
				array[i] = ((num2 == 0) ? Color.Transparent : Color.FromArgb(255, red, green, blue));
			}
			using (Bitmap bitmap = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
			{
				for (int j = 0; j < 16; j++)
				{
					for (int k = 0; k < 16; k += 2)
					{
						byte b = c[num + 128 + j * 8 + k / 2];
						bitmap.SetPixel(k, j, array[b & 0xF]);
						bitmap.SetPixel(k + 1, j, array[b >> 4]);
					}
				}
				using (MemoryStream memoryStream = new MemoryStream())
				{
					bitmap.Save(memoryStream, ImageFormat.Png);
					return "data:image/png;base64," + Convert.ToBase64String(memoryStream.ToArray());
				}
			}
		}

		private static void Ps1Checksum(byte[] c, int frame)
		{
			int num = frame * 128;
			byte b = 0;
			for (int i = 0; i < 127; i++)
			{
				b ^= c[num + i];
			}
			c[num + 127] = b;
		}

		private static List<int[]> Ps1Chains(byte[] c)
		{
			List<int[]> list = new List<int[]>();
			for (int i = 1; i <= 15; i++)
			{
				if (c[i * 128] == 81)
				{
					List<int> list2 = new List<int>();
					list2.Add(i);
					List<int> list3 = list2;
					int num = c[i * 128 + 8] | (c[i * 128 + 9] << 8);
					int num2 = 0;
					while (num != 65535 && num < 15 && num2++ < 15)
					{
						list3.Add(num + 1);
						int num3 = (num + 1) * 128;
						num = c[num3 + 8] | (c[num3 + 9] << 8);
					}
					list.Add(list3.ToArray());
				}
			}
			return list;
		}

		private static Dictionary<string, object> Ps1Card(string path)
		{
			byte[] array = File.ReadAllBytes(path);
			List<object> list = new List<object>();
			int num = 0;
			foreach (int[] item in Ps1Chains(array))
			{
				int num2 = item[0];
				string text = Encoding.ASCII.GetString(array, num2 * 128 + 10, 20).TrimEnd('\0', ' ');
				string value = ((text.Length >= 12) ? text.Substring(2, 10) : text);
				num += item.Length;
				list.Add(new Dictionary<string, object>
				{
					{
						"id",
						num2.ToString()
					},
					{
						"title",
						Ps1Title(array, num2)
					},
					{ "file", text },
					{ "product", value },
					{
						"region",
						(text.Length >= 2) ? text.Substring(0, 2) : ""
					},
					{ "blocks", item.Length },
					{
						"kb",
						item.Length * 8
					},
					{
						"icon",
						Ps1Icon(array, num2)
					}
				});
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("kind", "ps1");
			dictionary.Add("usedBlocks", num);
			dictionary.Add("totalBlocks", 15);
			dictionary.Add("freeKB", (15 - num) * 8);
			dictionary.Add("totalKB", 120);
			dictionary.Add("saves", list);
			return dictionary;
		}

		private static void Ps1Delete(string path, string saveId)
		{
			byte[] array = File.ReadAllBytes(path);
			int[] array2 = Ps1Chains(array).FirstOrDefault((int[] x) => x[0].ToString() == saveId);
			if (array2 == null)
			{
				throw new ApiException("Esse save não está mais no cartão.", 404);
			}
			int[] array3 = array2;
			foreach (int num2 in array3)
			{
				int num3 = num2 * 128;
				int num4;
				switch (array[num3])
				{
				default:
					num4 = 160;
					break;
				case 83:
					num4 = 163;
					break;
				case 82:
					num4 = 162;
					break;
				case 81:
					num4 = 161;
					break;
				}
				array[num3] = (byte)num4;
				Ps1Checksum(array, num2);
			}
			File.WriteAllBytes(path, array);
		}

		private static void Ps1Copy(string from, string saveId, string to)
		{
			byte[] array = File.ReadAllBytes(from);
			byte[] array2 = File.ReadAllBytes(to);
			int[] array3 = Ps1Chains(array).FirstOrDefault((int[] x) => x[0].ToString() == saveId);
			if (array3 == null)
			{
				throw new ApiException("Esse save não está mais no cartão.", 404);
			}
			string text = Encoding.ASCII.GetString(array, array3[0] * 128 + 10, 20);
			char[] trimChars = new char[1];
			string text2 = text.TrimEnd(trimChars);
			foreach (int[] item in Ps1Chains(array2))
			{
				string text3 = Encoding.ASCII.GetString(array2, item[0] * 128 + 10, 20);
				char[] trimChars2 = new char[1];
				if (text3.TrimEnd(trimChars2) == text2)
				{
					throw new ApiException("O outro cartão já tem um save com o mesmo nome (" + text2.Trim() + "). Apague-o antes de copiar.", 409);
				}
			}
			List<int> list = new List<int>();
			for (int num = 1; num <= 15; num++)
			{
				byte b = array2[num * 128];
				if (b == 160 || b == 161 || b == 162 || b == 163 || b == 0)
				{
					list.Add(num);
				}
			}
			if (list.Count < array3.Length)
			{
				throw new ApiException("O cartão de destino tem " + list.Count + " bloco(s) livre(s); este save precisa de " + array3.Length + ".", 409);
			}
			for (int num2 = 0; num2 < array3.Length; num2++)
			{
				int num3 = array3[num2];
				int num4 = list[num2];
				Buffer.BlockCopy(array, num3 * 8192, array2, num4 * 8192, 8192);
				Buffer.BlockCopy(array, num3 * 128, array2, num4 * 128, 128);
				int num5 = num4 * 128;
				array2[num5] = (byte)((num2 == 0) ? 81u : ((num2 == array3.Length - 1) ? 83u : 82u));
				int num6 = ((num2 == array3.Length - 1) ? 65535 : (list[num2 + 1] - 1));
				array2[num5 + 8] = (byte)(num6 & 0xFF);
				array2[num5 + 9] = (byte)(num6 >> 8);
				if (num2 > 0)
				{
					array2[num5 + 4] = 0;
					array2[num5 + 5] = 0;
					array2[num5 + 6] = 0;
					array2[num5 + 7] = 0;
				}
				Ps1Checksum(array2, num4);
			}
			File.WriteAllBytes(to, array2);
		}

		private static string Ps1Export(string card, string saveId, string outDir)
		{
			byte[] array = File.ReadAllBytes(card);
			int[] array2 = Ps1Chains(array).FirstOrDefault((int[] x) => x[0].ToString() == saveId);
			if (array2 == null)
			{
				throw new ApiException("Esse save não está mais no cartão.", 404);
			}
			byte[] array3 = new byte[128 + array2.Length * 8192];
			Buffer.BlockCopy(array, array2[0] * 128, array3, 0, 128);
			array3[8] = byte.MaxValue;
			array3[9] = byte.MaxValue;
			for (int num = 0; num < array2.Length; num++)
			{
				Buffer.BlockCopy(array, array2[num] * 8192, array3, 128 + num * 8192, 8192);
			}
			string text = Ps1Title(array, array2[0]);
			if (text.Length == 0)
			{
				string text2 = Encoding.ASCII.GetString(array, array2[0] * 128 + 10, 20);
				char[] trimChars = new char[1];
				text = text2.TrimEnd(trimChars);
			}
			Directory.CreateDirectory(outDir);
			string text3 = Path.Combine(outDir, Util.SafeFileName(text, 60) + ".mcs");
			int num2 = 2;
			while (File.Exists(text3))
			{
				text3 = Path.Combine(outDir, Util.SafeFileName(text, 60) + " " + num2++ + ".mcs");
			}
			File.WriteAllBytes(text3, array3);
			return text3;
		}

		private static void Ps1Import(string card, string file)
		{
			byte[] array = File.ReadAllBytes(file);
			if (array.Length < 8320 || (array.Length - 128) % 8192 != 0 || array[0] != 81)
			{
				throw new ApiException("Esse arquivo não é um save .mcs de PS1.", 400);
			}
			int num = (array.Length - 128) / 8192;
			byte[] array2 = File.ReadAllBytes(card);
			string text = Encoding.ASCII.GetString(array, 10, 20);
			char[] trimChars = new char[1];
			string text2 = text.TrimEnd(trimChars);
			foreach (int[] item in Ps1Chains(array2))
			{
				string text3 = Encoding.ASCII.GetString(array2, item[0] * 128 + 10, 20);
				char[] trimChars2 = new char[1];
				if (text3.TrimEnd(trimChars2) == text2)
				{
					throw new ApiException("O cartão já tem um save com o mesmo nome (" + text2.Trim() + ").", 409);
				}
			}
			List<int> list = new List<int>();
			for (int i = 1; i <= 15; i++)
			{
				byte b = array2[i * 128];
				if (b == 160 || b == 161 || b == 162 || b == 163 || b == 0)
				{
					list.Add(i);
				}
			}
			if (list.Count < num)
			{
				throw new ApiException("O cartão tem " + list.Count + " bloco(s) livre(s); este save precisa de " + num + ".", 409);
			}
			for (int j = 0; j < num; j++)
			{
				int num2 = list[j];
				Buffer.BlockCopy(array, 128 + j * 8192, array2, num2 * 8192, 8192);
				int num3 = num2 * 128;
				if (j == 0)
				{
					Buffer.BlockCopy(array, 0, array2, num3, 128);
				}
				else
				{
					Array.Clear(array2, num3, 128);
				}
				array2[num3] = (byte)((j == 0) ? 81u : ((j == num - 1) ? 83u : 82u));
				int num4 = ((j == num - 1) ? 65535 : (list[j + 1] - 1));
				array2[num3 + 8] = (byte)(num4 & 0xFF);
				array2[num3 + 9] = (byte)(num4 >> 8);
				Ps1Checksum(array2, num2);
			}
			File.WriteAllBytes(card, array2);
		}

		private static string ExportDir(string folder, string saveId, string outDir, string name)
		{
			string text = Path.Combine(folder, Path.GetFileName(saveId));
			if (!Directory.Exists(text))
			{
				throw new ApiException("Save não encontrado.", 404);
			}
			Directory.CreateDirectory(outDir);
			string text2 = Path.Combine(outDir, Util.SafeFileName((name.Length > 0) ? name : saveId, 60) + ".zip");
			int num = 2;
			while (File.Exists(text2))
			{
				text2 = Path.Combine(outDir, Util.SafeFileName((name.Length > 0) ? name : saveId, 60) + " " + num++ + ".zip");
			}
			ZipFile.CreateFromDirectory(text, text2, CompressionLevel.Optimal, true);
			return text2;
		}

		private static void ImportDir(string folder, string zip)
		{
			string value = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
			using (ZipArchive zipArchive = ZipFile.OpenRead(zip))
			{
				string text = ((zipArchive.Entries.Select((ZipArchiveEntry e) => e.FullName.Replace('\\', '/').Split('/')[0]).Distinct().Count() == 1) ? "" : (Path.GetFileNameWithoutExtension(zip) + "/"));
				foreach (ZipArchiveEntry entry in zipArchive.Entries)
				{
					if (!entry.FullName.EndsWith("/"))
					{
						string fullPath = Path.GetFullPath(Path.Combine(folder, (text + entry.FullName).Replace('/', '\\')));
						if (fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
						{
							Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
							entry.ExtractToFile(fullPath, true);
						}
					}
				}
			}
		}

		private static string ExportRoot()
		{
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "ArcadeHub Saves exportados");
		}

		private static void Ps1New(string path)
		{
			byte[] array = new byte[131072];
			array[0] = 77;
			array[1] = 67;
			Ps1Checksum(array, 0);
			for (int i = 1; i <= 15; i++)
			{
				int num = i * 128;
				array[num] = 160;
				array[num + 8] = byte.MaxValue;
				array[num + 9] = byte.MaxValue;
				Ps1Checksum(array, i);
			}
			for (int j = 16; j < 36; j++)
			{
				int num2 = j * 128;
				array[num2] = byte.MaxValue;
				array[num2 + 1] = byte.MaxValue;
				array[num2 + 2] = byte.MaxValue;
				array[num2 + 3] = byte.MaxValue;
				array[num2 + 8] = byte.MaxValue;
				array[num2 + 9] = byte.MaxValue;
				Ps1Checksum(array, j);
			}
			array[8064] = 77;
			array[8065] = 67;
			Ps1Checksum(array, 63);
			File.WriteAllBytes(path, array);
		}

		private static Ps2Card OpenPs2(string path)
		{
			byte[] array = File.ReadAllBytes(path);
			if (array.Length < 512 || Encoding.ASCII.GetString(array, 0, 28) != "Sony PS2 Memory Card Format ")
			{
				throw new ApiException("Não é um memory card de PS2.", 400);
			}
			Ps2Card ps2Card = new Ps2Card();
			ps2Card.raw = array;
			Ps2Card ps2Card2 = ps2Card;
			ps2Card2.pageLen = BitConverter.ToUInt16(array, 40);
			ps2Card2.ppc = BitConverter.ToUInt16(array, 42);
			uint num = BitConverter.ToUInt32(array, 48);
			long num2 = num * ps2Card2.ppc;
			ps2Card2.rawPage = ((array.Length >= num2 * (ps2Card2.pageLen + 16)) ? (ps2Card2.pageLen + 16) : ps2Card2.pageLen);
			ps2Card2.clusterSize = ps2Card2.pageLen * ps2Card2.ppc;
			ps2Card2.allocOff = BitConverter.ToUInt32(array, 52);
			ps2Card2.rootCluster = BitConverter.ToUInt32(array, 60);
			for (int i = 0; i < 32; i++)
			{
				ps2Card2.ifc[i] = BitConverter.ToUInt32(array, 80 + i * 4);
			}
			return ps2Card2;
		}

		private static string Ps2Date(byte[] e, int o)
		{
			try
			{
				int second = e[o + 1];
				int minute = e[o + 2];
				int hour = e[o + 3];
				int day = e[o + 4];
				int month = e[o + 5];
				int year = BitConverter.ToUInt16(e, o + 6);
				return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc).AddHours(9.0).ToString("yyyy-MM-dd HH:mm");
			}
			catch
			{
				return "";
			}
		}

		private static string Ps2IconTitle(byte[] iconSys)
		{
			if (iconSys == null || iconSys.Length < 260 || Encoding.ASCII.GetString(iconSys, 0, 4) != "PS2D")
			{
				return "";
			}
			int i;
			for (i = 0; i < 68 && iconSys[192 + i] != 0; i++)
			{
			}
			string text = SJ.GetString(iconSys, 192, i);
			int num = BitConverter.ToUInt16(iconSys, 6) / 2;
			try
			{
				text = text.Normalize(NormalizationForm.FormKC);
			}
			catch
			{
			}
			if (num > 0 && num < text.Length)
			{
				text = text.Substring(0, num).Trim() + " · " + text.Substring(num).Trim();
			}
			return Regex.Replace(text, "\\s+", " ").Trim();
		}

		private static Dictionary<string, object> Ps2CardInfo(string path)
		{
			Ps2Card ps2Card = OpenPs2(path);
			List<object> list = new List<object>();
			long num = 0L;
			byte[] value = ps2Card.Cluster(ps2Card.rootCluster + ps2Card.allocOff);
			uint num2 = BitConverter.ToUInt32(value, 4);
			byte[] array = ps2Card.ReadChain(ps2Card.rootCluster, (long)num2 * 512L);
			for (int i = 2; i < num2 && (i + 1) * 512 <= array.Length; i++)
			{
				int num3 = i * 512;
				ushort num4 = BitConverter.ToUInt16(array, num3);
				if ((num4 & 0x8000) == 0 || (num4 & 0x20) == 0)
				{
					continue;
				}
				string text = Encoding.ASCII.GetString(array, num3 + 64, 32);
				char[] trimChars = new char[1];
				string text2 = text.TrimEnd(trimChars);
				uint num5 = BitConverter.ToUInt32(array, num3 + 4);
				uint start = BitConverter.ToUInt32(array, num3 + 16);
				byte[] array2 = ps2Card.ReadChain(start, (long)num5 * 512L);
				long num6 = 0L;
				string text3 = "";
				for (int j = 2; j < num5 && (j + 1) * 512 <= array2.Length; j++)
				{
					int num7 = j * 512;
					ushort num8 = BitConverter.ToUInt16(array2, num7);
					if ((num8 & 0x8000) == 0)
					{
						continue;
					}
					uint num9 = BitConverter.ToUInt32(array2, num7 + 4);
					num6 += num9;
					string text4 = Encoding.ASCII.GetString(array2, num7 + 64, 32);
					char[] trimChars2 = new char[1];
					string text5 = text4.TrimEnd(trimChars2);
					if (text5.Equals("icon.sys", StringComparison.OrdinalIgnoreCase))
					{
						try
						{
							text3 = Ps2IconTitle(ps2Card.ReadChain(BitConverter.ToUInt32(array2, num7 + 16), num9));
						}
						catch
						{
						}
					}
				}
				num += num6;
				list.Add(new Dictionary<string, object>
				{
					{ "id", text2 },
					{
						"title",
						(text3.Length > 0) ? text3 : text2
					},
					{ "file", text2 },
					{
						"product",
						(text2.Length >= 12) ? text2.Substring(2, Math.Min(10, text2.Length - 2)) : text2
					},
					{
						"kb",
						(int)Math.Ceiling((double)num6 / 1024.0)
					},
					{
						"date",
						Ps2Date(array, num3 + 24)
					},
					{ "icon", "" }
				});
			}
			long num10 = 8192000L;
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("kind", "ps2");
			dictionary.Add("usedKB", (int)(num / 1024));
			dictionary.Add("totalKB", 8000);
			dictionary.Add("freeKB", (int)Math.Max(0L, (num10 - num) / 1024));
			dictionary.Add("saves", list);
			dictionary.Add("canDelete", false);
			return dictionary;
		}

		private static Dictionary<string, object> Ps2FolderInfo(string path)
		{
			List<object> list = new List<object>();
			long num = 0L;
			string[] directories = Directory.GetDirectories(path);
			foreach (string text in directories)
			{
				string fileName = Path.GetFileName(text);
				if (!fileName.StartsWith("."))
				{
					long num2 = Directory.GetFiles(text, "*", SearchOption.AllDirectories).Sum((string f) => new FileInfo(f).Length);
					num += num2;
					string text2 = "";
					string path2 = Path.Combine(text, "icon.sys");
					if (File.Exists(path2))
					{
						text2 = Ps2IconTitle(File.ReadAllBytes(path2));
					}
					list.Add(new Dictionary<string, object>
					{
						{ "id", fileName },
						{
							"title",
							(text2.Length > 0) ? text2 : fileName
						},
						{ "file", fileName },
						{
							"product",
							(fileName.Length >= 12) ? fileName.Substring(2, Math.Min(10, fileName.Length - 2)) : fileName
						},
						{
							"kb",
							(int)Math.Ceiling((double)num2 / 1024.0)
						},
						{
							"date",
							Directory.GetLastWriteTime(text).ToString("yyyy-MM-dd HH:mm")
						},
						{ "icon", "" }
					});
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("kind", "ps2folder");
			dictionary.Add("usedKB", (int)(num / 1024));
			dictionary.Add("totalKB", 8000);
			dictionary.Add("freeKB", (int)Math.Max(0L, 8000 - num / 1024));
			dictionary.Add("saves", list);
			dictionary.Add("canDelete", true);
			return dictionary;
		}

		private static Dictionary<string, string> Sfo(string file)
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>();
			try
			{
				byte[] array = File.ReadAllBytes(file);
				if (array.Length < 20 || array[1] != 80 || array[2] != 83 || array[3] != 70)
				{
					return dictionary;
				}
				int num = BitConverter.ToInt32(array, 8);
				int num2 = BitConverter.ToInt32(array, 12);
				int num3 = BitConverter.ToInt32(array, 16);
				for (int i = 0; i < num3; i++)
				{
					int num4 = 20 + i * 16;
					int num5 = BitConverter.ToUInt16(array, num4);
					int num6 = BitConverter.ToUInt16(array, num4 + 2);
					int count = BitConverter.ToInt32(array, num4 + 4);
					int num7 = BitConverter.ToInt32(array, num4 + 12);
					int num8 = num + num5;
					int j;
					for (j = 0; num8 + j < array.Length && array[num8 + j] != 0; j++)
					{
					}
					string key = Encoding.ASCII.GetString(array, num8, j);
					switch (num6)
					{
					case 4:
					case 516:
					{
						string text = Encoding.UTF8.GetString(array, num2 + num7, count);
						char[] trimChars = new char[1];
						dictionary[key] = text.TrimEnd(trimChars);
						break;
					}
					case 1028:
						dictionary[key] = BitConverter.ToUInt32(array, num2 + num7).ToString();
						break;
					}
				}
			}
			catch
			{
			}
			return dictionary;
		}

		private static Dictionary<string, object> Ps3Info(string dir)
		{
			List<object> list = new List<object>();
			long num = 0L;
			foreach (string item in from x in Directory.GetDirectories(dir)
				orderby Directory.GetLastWriteTime(x) descending
				select x)
			{
				string fileName = Path.GetFileName(item);
				Dictionary<string, string> dictionary = Sfo(Path.Combine(item, "PARAM.SFO"));
				long num2 = Directory.GetFiles(item, "*", SearchOption.AllDirectories).Sum((string f) => new FileInfo(f).Length);
				num += num2;
				string value = "";
				string text = Path.Combine(item, "ICON0.PNG");
				if (File.Exists(text))
				{
					try
					{
						using (Image original = Image.FromFile(text))
						{
							using (Bitmap bitmap = new Bitmap(original, new Size(160, 88)))
							{
								using (MemoryStream memoryStream = new MemoryStream())
								{
									bitmap.Save(memoryStream, ImageFormat.Png);
									value = "data:image/png;base64," + Convert.ToBase64String(memoryStream.ToArray());
								}
							}
						}
					}
					catch
					{
					}
				}
				string value2;
				dictionary.TryGetValue("TITLE", out value2);
				string value3;
				dictionary.TryGetValue("SUB_TITLE", out value3);
				string value4;
				dictionary.TryGetValue("DETAIL", out value4);
				list.Add(new Dictionary<string, object>
				{
					{ "id", fileName },
					{
						"title",
						string.IsNullOrEmpty(value2) ? fileName : value2
					},
					{
						"subtitle",
						value3 ?? ""
					},
					{
						"detail",
						value4 ?? ""
					},
					{ "file", fileName },
					{
						"product",
						(fileName.Length >= 9) ? fileName.Substring(0, 9) : fileName
					},
					{
						"kb",
						(int)Math.Ceiling((double)num2 / 1024.0)
					},
					{
						"date",
						Directory.GetLastWriteTime(item).ToString("yyyy-MM-dd HH:mm")
					},
					{ "icon", value }
				});
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("kind", "ps3");
			dictionary2.Add("usedKB", (int)(num / 1024));
			dictionary2.Add("saves", list);
			dictionary2.Add("canDelete", true);
			return dictionary2;
		}

		private static List<string> CardPaths(string sys)
		{
			List<string> list = new List<string>();
			foreach (string item3 in Dirs(sys))
			{
				if (sys == "ps1")
				{
					foreach (string item4 in Directory.GetFiles(item3, "*", SearchOption.AllDirectories).Take(4000))
					{
						switch (Path.GetExtension(item4).ToLowerInvariant())
						{
						case ".mcr":
						case ".mcd":
						case ".mc":
						case ".srm":
						case ".mem":
							if (IsPs1Card(item4))
							{
								list.Add(item4);
							}
							break;
						}
					}
				}
				if (sys == "ps2")
				{
					string[] files = Directory.GetFiles(item3, "*.ps2");
					foreach (string item in files)
					{
						list.Add(item);
					}
					string[] directories = Directory.GetDirectories(item3, "*.ps2");
					foreach (string item2 in directories)
					{
						list.Add(item2);
					}
				}
				if (sys == "ps3")
				{
					list.Add(item3);
				}
			}
			return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static string Known(string sys, string path)
		{
			string text = CardPaths(sys).FirstOrDefault((string p) => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
			if (text == null)
			{
				throw new ApiException("Cartão não encontrado.", 404);
			}
			return text;
		}

		public static object List(string sys)
		{
			List<object> list = new List<object>();
			foreach (string item in CardPaths(sys))
			{
				Dictionary<string, object> dictionary;
				try
				{
					if (sys == "ps1")
					{
						dictionary = Ps1Card(item);
					}
					else if (sys == "ps3")
					{
						dictionary = Ps3Info(item);
					}
					else
					{
						dictionary = (Directory.Exists(item) ? Ps2FolderInfo(item) : Ps2CardInfo(item));
					}
				}
				catch (Exception ex)
				{
					Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
					dictionary2.Add("kind", sys);
					dictionary2.Add("error", ex.Message);
					dictionary2.Add("saves", new List<object>());
					dictionary = dictionary2;
				}
				dictionary["path"] = item;
				dictionary["name"] = ((sys == "ps3") ? "Saves do RPCS3" : Path.GetFileNameWithoutExtension(item.TrimEnd('\\')));
				dictionary["modified"] = (Directory.Exists(item) ? Directory.GetLastWriteTime(item) : File.GetLastWriteTime(item)).ToString("yyyy-MM-dd HH:mm");
				list.Add(dictionary);
			}
			string text = ExeOf(sys);
			Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
			dictionary3.Add("system", sys);
			dictionary3.Add("cards", list);
			dictionary3.Add("dirs", Dirs(sys));
			dictionary3.Add("emulator", (text.Length > 0) ? Path.GetFileNameWithoutExtension(text) : "");
			return dictionary3;
		}

		public static object Backups(string sys)
		{
			string path = Path.Combine(BackupRoot, sys);
			List<object> list = new List<object>();
			if (Directory.Exists(path))
			{
				foreach (string item in from x in Directory.GetFiles(path)
					orderby x descending
					select x)
				{
					string fileName = Path.GetFileName(item);
					int num = fileName.IndexOf("__");
					list.Add(new Dictionary<string, object>
					{
						{ "file", fileName },
						{
							"card",
							(num > 0) ? fileName.Substring(num + 2) : fileName
						},
						{
							"date",
							File.GetLastWriteTime(item).ToString("yyyy-MM-dd HH:mm")
						},
						{
							"kb",
							(int)(new FileInfo(item).Length / 1024)
						}
					});
				}
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary.Add("backups", list);
			return dictionary;
		}

		public static object Handle(string route, Dictionary<string, object> body)
		{
			string text = Util.S(body, "system");
			if (text != "ps1" && text != "ps2" && text != "ps3")
			{
				throw new ApiException("Sistema sem memory card.", 400);
			}
			switch (route)
			{
			case "/memcards/list":
				return List(text);
			case "/memcards/backups":
				return Backups(text);
			case "/memcards/backup":
			{
				string path3 = Known(text, Util.S(body, "card"));
				Dictionary<string, object> dictionary9 = new Dictionary<string, object>();
				dictionary9.Add("ok", true);
				dictionary9.Add("file", Path.GetFileName(Backup(text, path3)));
				return dictionary9;
			}
			case "/memcards/delete":
			{
				RequireClosed();
				string text3 = Known(text, Util.S(body, "card"));
				string text4 = Util.S(body, "save");
				string path = Backup(text, text3);
				if (text == "ps1")
				{
					Ps1Delete(text3, text4);
				}
				else
				{
					if (text == "ps2" && !Directory.Exists(text3))
					{
						throw new ApiException("Neste tipo de cartão do PCSX2 (arquivo .ps2) o mimic só faz backup e restauração. Apague o save pelo próprio PCSX2 (Ferramentas > Memory Cards) ou use um cartão em pasta.", 400);
					}
					string path2 = Path.Combine(text3, Path.GetFileName(text4));
					if (!Directory.Exists(path2) || !Path.GetFullPath(path2).StartsWith(Path.GetFullPath(text3), StringComparison.OrdinalIgnoreCase))
					{
						throw new ApiException("Save não encontrado.", 404);
					}
					Directory.Delete(path2, true);
				}
				Store.Info("Memory card " + text + ": save " + text4 + " apagado de " + text3 + " (backup: " + Path.GetFileName(path) + ")");
				Dictionary<string, object> dictionary = new Dictionary<string, object>();
				dictionary.Add("ok", true);
				dictionary.Add("backup", Path.GetFileName(path));
				return dictionary;
			}
			case "/memcards/copy":
			{
				if (text != "ps1")
				{
					throw new ApiException("Copiar entre cartões está disponível para PS1.", 400);
				}
				RequireClosed();
				string text14 = Known(text, Util.S(body, "card"));
				string text15 = Known(text, Util.S(body, "target"));
				if (string.Equals(text14, text15, StringComparison.OrdinalIgnoreCase))
				{
					throw new ApiException("Escolha outro cartão.", 400);
				}
				Backup(text, text15);
				Ps1Copy(text14, Util.S(body, "save"), text15);
				Dictionary<string, object> dictionary6 = new Dictionary<string, object>();
				dictionary6.Add("ok", true);
				return dictionary6;
			}
			case "/memcards/new":
			{
				if (text != "ps1")
				{
					throw new ApiException("Criar cartão está disponível para PS1; no PS2 crie pelo PCSX2.", 400);
				}
				List<string> source = Dirs(text);
				string text11 = source.FirstOrDefault((string x) => x.ToLowerInvariant().Contains("memcards"));
				if (text11 == null)
				{
					text11 = HubCardDir(text);
					Directory.CreateDirectory(text11);
				}
				string text12 = Util.SafeFileName(Util.S(body, "name").Trim(), 40);
				if (text12.Length == 0)
				{
					text12 = "Cartao";
				}
				string text13 = Path.Combine(text11, text12 + ".mcd");
				int num = 2;
				while (File.Exists(text13))
				{
					text13 = Path.Combine(text11, text12 + " " + num++ + ".mcd");
				}
				Ps1New(text13);
				Dictionary<string, object> dictionary5 = new Dictionary<string, object>();
				dictionary5.Add("ok", true);
				dictionary5.Add("path", text13);
				return dictionary5;
			}
			case "/memcards/restore":
			{
				RequireClosed();
				string fileName = Path.GetFileName(Util.S(body, "file"));
				string text16 = Path.Combine(BackupRoot, text, fileName);
				if (!File.Exists(text16))
				{
					throw new ApiException("Backup não encontrado.", 404);
				}
				string card = fileName.Substring(fileName.IndexOf("__") + 2);
				if (text16.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && (text == "ps3" || text == "ps2"))
				{
					string folder = card.Substring(0, card.Length - 4);
					string text17 = CardPaths(text).FirstOrDefault((string p) => Directory.Exists(p) && Path.GetFileName(p.TrimEnd('\\')).Equals(folder, StringComparison.OrdinalIgnoreCase));
					if (text17 == null)
					{
						throw new ApiException("A pasta original não existe mais.", 404);
					}
					Backup(text, text17);
					using (ZipArchive zipArchive = ZipFile.OpenRead(text16))
					{
						foreach (ZipArchiveEntry entry in zipArchive.Entries)
						{
							string text18 = entry.FullName.Substring(entry.FullName.IndexOf('/') + 1);
							if (text18.Length != 0 && !text18.EndsWith("/"))
							{
								string fullPath = Path.GetFullPath(Path.Combine(text17, text18.Replace('/', '\\')));
								if (fullPath.StartsWith(Path.GetFullPath(text17), StringComparison.OrdinalIgnoreCase))
								{
									Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
									entry.ExtractToFile(fullPath, true);
								}
							}
						}
					}
					Dictionary<string, object> dictionary7 = new Dictionary<string, object>();
					dictionary7.Add("ok", true);
					return dictionary7;
				}
				string text19 = CardPaths(text).FirstOrDefault((string p) => File.Exists(p) && Path.GetFileName(p).Equals(card, StringComparison.OrdinalIgnoreCase));
				if (text19 == null)
				{
					throw new ApiException("O cartão " + card + " não está mais na pasta do emulador.", 404);
				}
				Backup(text, text19);
				File.Copy(text16, text19, true);
				Dictionary<string, object> dictionary8 = new Dictionary<string, object>();
				dictionary8.Add("ok", true);
				return dictionary8;
			}
			case "/memcards/open":
			{
				string text9 = Util.S(body, "card");
				text9 = ((text9.Length > 0) ? Known(text, text9) : (Dirs(text).FirstOrDefault() ?? ""));
				string text10 = (Directory.Exists(text9) ? text9 : Path.GetDirectoryName(text9));
				if (string.IsNullOrEmpty(text10))
				{
					throw new ApiException("Nenhuma pasta de memory card encontrada. Configure o emulador deste console.", 404);
				}
				ProcessStartInfo processStartInfo2 = new ProcessStartInfo("explorer.exe", "\"" + text10 + "\"");
				processStartInfo2.UseShellExecute = true;
				Process.Start(processStartInfo2);
				Dictionary<string, object> dictionary4 = new Dictionary<string, object>();
				dictionary4.Add("ok", true);
				return dictionary4;
			}
			case "/memcards/export":
			{
				string text5 = Known(text, Util.S(body, "card"));
				string saveId = Util.S(body, "save");
				string outDir = Path.Combine(ExportRoot(), text.ToUpperInvariant());
				string text6;
				if (text == "ps1")
				{
					text6 = Ps1Export(text5, saveId, outDir);
				}
				else
				{
					text6 = (Directory.Exists(text5) ? ExportDir(text5, saveId, outDir, Util.S(body, "title")) : null);
				}
				if (text6 == null)
				{
					throw new ApiException("Para exportar saves de um cartão .ps2 em arquivo, use o PCSX2 (Ferramentas > Memory Cards). Cartões em pasta exportam aqui.", 400);
				}
				ProcessStartInfo processStartInfo = new ProcessStartInfo("explorer.exe", "/select,\"" + text6 + "\"");
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
				Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
				dictionary2.Add("ok", true);
				dictionary2.Add("file", text6);
				return dictionary2;
			}
			case "/memcards/import":
			{
				RequireClosed();
				string text7 = Known(text, Util.S(body, "card"));
				string text8 = Util.S(body, "path");
				if (!File.Exists(text8))
				{
					throw new ApiException("Arquivo não encontrado.", 404);
				}
				Backup(text, text7);
				if (text == "ps1")
				{
					Ps1Import(text7, text8);
				}
				else
				{
					if (!Directory.Exists(text7) || !text8.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
					{
						throw new ApiException((text == "ps1") ? "Escolha um save .mcs." : "Escolha um save .zip exportado pelo mimic (cartões .ps2 em arquivo: use o PCSX2).", 400);
					}
					ImportDir(text7, text8);
				}
				Dictionary<string, object> dictionary3 = new Dictionary<string, object>();
				dictionary3.Add("ok", true);
				return dictionary3;
			}
			case "/memcards/set-dir":
			{
				string text2 = Util.S(body, "dir");
				if (text2.Length > 0 && !Directory.Exists(text2))
				{
					throw new ApiException("Pasta não encontrada.", 404);
				}
				HubSettings.Set("memcards." + text, text2);
				return List(text);
			}
			default:
				throw new ApiException("Rota não encontrada.", 404);
			}
		}
	}
}
