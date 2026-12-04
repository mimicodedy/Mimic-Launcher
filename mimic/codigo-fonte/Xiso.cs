using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ArcadeHub
{
	public static class Xiso
	{
		private const int SECTOR = 2048;

		private static readonly long[] Offsets = new long[4] { 0L, 405798912L, 265879552L, 34078720L };

		public static void Extract(string iso, string outDir, Action<int, string> progress)
		{
			using (FileStream fileStream = File.OpenRead(iso))
			{
				long num = -1L;
				long[] offsets = Offsets;
				foreach (long num2 in offsets)
				{
					if (num2 + 65536 + 20 <= fileStream.Length)
					{
						fileStream.Position = num2 + 65536;
						byte[] array = new byte[20];
						fileStream.Read(array, 0, 20);
						if (Encoding.ASCII.GetString(array) == "MICROSOFT*XBOX*MEDIA")
						{
							num = num2;
							break;
						}
					}
				}
				if (num < 0)
				{
					throw new Exception("essa imagem não é de Xbox/Xbox 360 (XDVDFS)");
				}
				byte[] array2 = new byte[8];
				fileStream.Position = num + 65536 + 20;
				fileStream.Read(array2, 0, 8);
				uint sector = BitConverter.ToUInt32(array2, 0);
				uint size = BitConverter.ToUInt32(array2, 4);
				Directory.CreateDirectory(outDir);
				string root = Path.GetFullPath(outDir).TrimEnd('\\') + "\\";
				long total = 0L;
				long done = 0L;
				try
				{
					Walk(fileStream, num, sector, size, outDir, root, ref total, ref done, progress, true);
					Walk(fileStream, num, sector, size, outDir, root, ref total, ref done, progress, false);
				}
				catch (PathTooLongException)
				{
					throw new Exception("a imagem tem pastas aninhadas demais (provavelmente danificada) ou a pasta de destino é muito longa");
				}
			}
		}

		private static void Walk(FileStream fs, long baseOff, uint sector, uint size, string dir, string root, ref long total, ref long done, Action<int, string> progress, bool count)
		{
			Walk(fs, baseOff, sector, size, dir, root, ref total, ref done, progress, count, 0);
		}

		private static void Walk(FileStream fs, long baseOff, uint sector, uint size, string dir, string root, ref long total, ref long done, Action<int, string> progress, bool count, int depth)
		{
			if (size == 0)
			{
				return;
			}
			if (depth > 16)
			{
				throw new Exception("a imagem tem pastas aninhadas demais (provavelmente danificada)");
			}
			if (size > 16777216 || baseOff + (long)sector * 2048L + size > fs.Length)
			{
				throw new Exception("a imagem está danificada (tabela de arquivos inválida)");
			}
			byte[] array = new byte[size];
			fs.Position = baseOff + (long)sector * 2048L;
			fs.Read(array, 0, (int)size);
			Stack<int> stack = new Stack<int>();
			stack.Push(0);
			HashSet<int> hashSet = new HashSet<int>();
			while (stack.Count > 0)
			{
				int num = stack.Pop();
				if (num < 0 || num + 14 > array.Length || !hashSet.Add(num))
				{
					continue;
				}
				ushort num2 = BitConverter.ToUInt16(array, num);
				ushort num3 = BitConverter.ToUInt16(array, num + 2);
				if (num2 == ushort.MaxValue && num3 == ushort.MaxValue)
				{
					continue;
				}
				uint num4 = BitConverter.ToUInt32(array, num + 4);
				uint num5 = BitConverter.ToUInt32(array, num + 8);
				byte b = array[num + 12];
				byte b2 = array[num + 13];
				if (num + 14 + b2 > array.Length)
				{
					continue;
				}
				string text = Encoding.GetEncoding(1252).GetString(array, num + 14, b2);
				if (num2 != 0 && num2 != ushort.MaxValue)
				{
					stack.Push(num2 * 4);
				}
				if (num3 != 0 && num3 != ushort.MaxValue)
				{
					stack.Push(num3 * 4);
				}
				if (text.Length == 0 || text.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || text == "." || text == "..")
				{
					continue;
				}
				string fullPath = Path.GetFullPath(Path.Combine(dir, text));
				if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if ((b & 0x10) != 0)
				{
					if (!count)
					{
						Directory.CreateDirectory(fullPath);
					}
					Walk(fs, baseOff, num4, num5, fullPath, root, ref total, ref done, progress, count, depth + 1);
					continue;
				}
				if (count)
				{
					total += num5;
					continue;
				}
				using (FileStream fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
				{
					fs.Position = baseOff + (long)num4 * 2048L;
					long num6 = num5;
					byte[] array2 = new byte[1048576];
					while (num6 > 0)
					{
						int num7 = fs.Read(array2, 0, (int)Math.Min(array2.Length, num6));
						if (num7 > 0)
						{
							fileStream.Write(array2, 0, num7);
							num6 -= num7;
							done += num7;
							continue;
						}
						break;
					}
				}
				if (progress != null && total > 0)
				{
					progress((int)(100 * done / total), "Extraindo " + text + "…");
				}
			}
		}
	}
}
