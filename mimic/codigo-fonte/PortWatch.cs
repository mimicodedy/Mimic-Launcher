using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ArcadeHub
{
	public static class PortWatch
	{
		private static readonly string FilePath = Path.Combine(Store.Dir, "ports-watch.json");

		private static readonly object gate = new object();

		public static List<string> Ids()
		{
			lock (gate)
			{
				return Util.ReadJsonObject(FilePath).Keys.ToList();
			}
		}

		public static object Toggle(string id, bool on)
		{
			PortDef portDef = PortManager.Get(id ?? "");
			if (portDef == null)
			{
				throw new ApiException("Port não encontrado.", 404);
			}
			lock (gate)
			{
				Dictionary<string, object> dictionary = Util.ReadJsonObject(FilePath);
				if (on)
				{
					dictionary[portDef.id] = new Dictionary<string, object>
					{
						{ "name", portDef.name },
						{
							"since",
							DateTime.UtcNow.ToString("o")
						}
					};
				}
				else
				{
					dictionary.Remove(portDef.id);
				}
				Util.AtomicWrite(FilePath, Store.Json().Serialize(dictionary));
			}
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			dictionary2.Add("watch", Ids());
			return dictionary2;
		}

		public static void Check()
		{
			List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
			lock (gate)
			{
				Dictionary<string, object> dictionary = Util.ReadJsonObject(FilePath);
				if (dictionary.Count == 0)
				{
					return;
				}
				foreach (string item in dictionary.Keys.ToList())
				{
					PortDef portDef = PortManager.Get(item);
					if (portDef != null && !portDef.soon)
					{
						list.Add(new KeyValuePair<string, string>(item, portDef.name));
						dictionary.Remove(item);
					}
				}
				if (list.Count > 0)
				{
					Util.AtomicWrite(FilePath, Store.Json().Serialize(dictionary));
				}
			}
			foreach (KeyValuePair<string, string> item2 in list)
			{
				Notices.Add("Saiu: " + item2.Value, "O port que você pediu para avisar já pode ser instalado na aba Ports.", "port:" + item2.Key);
				Store.Info("Avise-me: lançado " + item2.Key);
			}
		}
	}
}
