using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace ArcadeHub
{
	public static class LaunchRequests
	{
		private static readonly object gate = new object();

		private static readonly List<string> pending = new List<string>();

		public static void Enqueue(string id)
		{
			lock (gate)
			{
				if (pending.Count < 20)
				{
					pending.Add(id);
				}
			}
		}

		public static List<string> Take()
		{
			lock (gate)
			{
				List<string> result = pending.ToList();
				pending.Clear();
				return result;
			}
		}

		public static bool ShowRunning()
		{
			return Post("/ui/show", "");
		}

		public static bool QuitRunning()
		{
			return Post("/ui/quit", "");
		}

		public static bool SendToRunning(string id)
		{
			return Post("/ui/launch-request", id);
		}

		private static bool Post(string route, string id)
		{
			try
			{
				string text = "http://127.0.0.1:" + 47831;
				Dictionary<string, object> d = Util.Dict(Util.ParseJson(Util.HttpText(text + "/session", 4000, null)));
				string value = Util.S(d, "token");
				HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(text + route);
				httpWebRequest.Method = "POST";
				httpWebRequest.ContentType = "application/json";
				httpWebRequest.Headers["X-Arcade-Token"] = value;
				httpWebRequest.Timeout = 4000;
				byte[] bytes = Encoding.UTF8.GetBytes(Store.Json().Serialize(new Dictionary<string, object> { { "gameId", id } }));
				using (Stream stream = httpWebRequest.GetRequestStream())
				{
					stream.Write(bytes, 0, bytes.Length);
				}
				using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
				{
					return httpWebResponse.StatusCode == HttpStatusCode.OK;
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
				return false;
			}
		}
	}
}
