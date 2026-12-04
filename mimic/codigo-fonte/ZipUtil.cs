using System;
using System.Collections.Generic;
using System.IO;

namespace ArcadeHub
{
	public static class ZipUtil
	{
		private static void ReadFully(Stream s, byte[] buf)
		{
			int num;
			for (int i = 0; i < buf.Length; i += num)
			{
				num = s.Read(buf, i, buf.Length - i);
				if (num <= 0)
				{
					break;
				}
			}
		}

		public static List<string> Crcs(string path)
		{
			List<string> list = CentralCrcs(path);
			if (list.Count <= 0)
			{
				return LocalHeaderCrcs(path);
			}
			return list;
		}

		private static List<string> CentralCrcs(string path)
		{
			List<string> list = new List<string>();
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
					if (num6 == uint.MaxValue || num5 == uint.MaxValue || num5 > 8388608)
					{
						return list;
					}
					byte[] array2 = new byte[num5];
					fileStream.Position = num6;
					ReadFully(fileStream, array2);
					int num7 = 0;
					for (int i = 0; i < num4; i++)
					{
						if (num7 + 46 > array2.Length)
						{
							break;
						}
						if (BitConverter.ToUInt32(array2, num7) != 33639248)
						{
							break;
						}
						uint num8 = BitConverter.ToUInt32(array2, num7 + 16);
						uint num9 = BitConverter.ToUInt32(array2, num7 + 24);
						int num10 = BitConverter.ToUInt16(array2, num7 + 28);
						int num11 = BitConverter.ToUInt16(array2, num7 + 30);
						int num12 = BitConverter.ToUInt16(array2, num7 + 32);
						if (num9 != 0)
						{
							list.Add(num8.ToString("x8"));
						}
						num7 += 46 + num10 + num11 + num12;
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private static List<string> LocalHeaderCrcs(string path)
		{
			List<string> list = new List<string>();
			try
			{
				using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					if (fileStream.Length > 67108864)
					{
						return list;
					}
					byte[] array = new byte[30];
					for (int i = 0; i < 10000; i++)
					{
						if (fileStream.Position + 30 > fileStream.Length)
						{
							break;
						}
						ReadFully(fileStream, array);
						if (BitConverter.ToUInt32(array, 0) == 67324752)
						{
							int num = BitConverter.ToUInt16(array, 6);
							uint num2 = BitConverter.ToUInt32(array, 14);
							uint num3 = BitConverter.ToUInt32(array, 18);
							uint num4 = BitConverter.ToUInt32(array, 22);
							int num5 = BitConverter.ToUInt16(array, 26);
							int num6 = BitConverter.ToUInt16(array, 28);
							if ((num & 8) == 0)
							{
								if (num4 != 0 && num2 != 0)
								{
									list.Add(num2.ToString("x8"));
								}
								fileStream.Position += num5 + num6 + num3;
								continue;
							}
							break;
						}
						break;
					}
				}
				if (list.Count == 0)
				{
					byte[] array2 = File.ReadAllBytes(path);
					for (int j = 0; j + 16 <= array2.Length; j++)
					{
						if (array2[j] == 80 && array2[j + 1] == 75 && array2[j + 2] == 7 && array2[j + 3] == 8)
						{
							uint num7 = BitConverter.ToUInt32(array2, j + 4);
							uint num8 = BitConverter.ToUInt32(array2, j + 12);
							if (num7 != 0 && num8 != 0)
							{
								list.Add(num7.ToString("x8"));
							}
							j += 15;
						}
					}
				}
			}
			catch
			{
			}
			return list;
		}

		public static bool LooksLikeZip(string path)
		{
			try
			{
				using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					byte[] array = new byte[2];
					return fileStream.Read(array, 0, 2) == 2 && array[0] == 80 && array[1] == 75;
				}
			}
			catch
			{
				return false;
			}
		}
	}
}
