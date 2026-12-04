using System.Collections.Generic;

namespace ArcadeHub
{
	public class DatSet
	{
		public List<DatIndex> Items = new List<DatIndex>();

		public static DatSet Of(List<string> files)
		{
			DatSet datSet = new DatSet();
			foreach (string file in files)
			{
				DatIndex datIndex = DatIndex.ForFile(file);
				if (datIndex != null)
				{
					datSet.Items.Add(datIndex);
				}
			}
			return datSet;
		}

		public DatGame Find(string file, string baseName, string ext)
		{
			if (Items.Count == 0)
			{
				return null;
			}
			foreach (DatIndex item in Items)
			{
				DatGame value;
				if (item.ByName.TryGetValue(baseName, out value))
				{
					return value;
				}
			}
			List<string> list = DatIndex.CrcsOf(file, ext);
			if (list.Count > 0)
			{
				foreach (DatIndex item2 in Items)
				{
					DatGame datGame = item2.Vote(list);
					if (datGame != null)
					{
						return datGame;
					}
				}
			}
			foreach (DatIndex item3 in Items)
			{
				DatGame datGame2 = item3.ByNorm(baseName);
				if (datGame2 != null)
				{
					return datGame2;
				}
			}
			return null;
		}
	}
}
