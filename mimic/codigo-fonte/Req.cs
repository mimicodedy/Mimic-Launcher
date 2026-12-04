using System.Collections.Generic;

namespace ArcadeHub
{
	public class Req
	{
		public string Method = "GET";

		public string Path = "/";

		public Dictionary<string, string> Query = new Dictionary<string, string>();

		public Dictionary<string, string> Headers = new Dictionary<string, string>();

		public string Body = "";

		public string Header(string name)
		{
			string value;
			if (!Headers.TryGetValue(name.ToLowerInvariant(), out value))
			{
				return "";
			}
			return value;
		}
	}
}
