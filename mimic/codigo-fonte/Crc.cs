using System.IO;

namespace ArcadeHub
{
	public static class Crc
	{
		private static uint[] table;

		static Crc()
		{
			table = new uint[256];
			for (uint num = 0u; num < 256; num++)
			{
				uint num2 = num;
				for (int i = 0; i < 8; i++)
				{
					num2 = (((num2 & 1) != 0) ? (0xEDB88320u ^ (num2 >> 1)) : (num2 >> 1));
				}
				table[num] = num2;
			}
		}

		public static string OfFile(string path)
		{
			uint num = uint.MaxValue;
			byte[] array = new byte[65536];
			using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				int num2;
				while ((num2 = fileStream.Read(array, 0, array.Length)) > 0)
				{
					for (int i = 0; i < num2; i++)
					{
						num = table[(num ^ array[i]) & 0xFF] ^ (num >> 8);
					}
				}
			}
			return (~num).ToString("x8");
		}

		public static string OfBytes(byte[] data)
		{
			uint num = uint.MaxValue;
			for (int i = 0; i < data.Length; i++)
			{
				num = table[(num ^ data[i]) & 0xFF] ^ (num >> 8);
			}
			return (~num).ToString("x8");
		}
	}
}
