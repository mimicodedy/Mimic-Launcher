using System.Collections.Generic;

namespace ArcadeHub
{
	public class Resp
	{
		public int Status = 200;

		public string Type = "application/json; charset=utf-8";

		public byte[] Body = new byte[0];

		public Dictionary<string, string> Headers = new Dictionary<string, string>();
	}
}
