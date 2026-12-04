using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArcadeHub
{
	public static class Util
	{
		[ThreadStatic]
		public static bool NetFailed;

		public static string S(Dictionary<string, object> d, string k)
		{
			object value;
			if (d == null || !d.TryGetValue(k, out value) || value == null)
			{
				return "";
			}
			return value.ToString();
		}

		public static bool B(Dictionary<string, object> d, string k)
		{
			return S(d, k).Equals("true", StringComparison.OrdinalIgnoreCase);
		}

		public static void AtomicWrite(string file, string text)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			string text2 = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
			File.WriteAllText(text2, text, new UTF8Encoding(false));
			try
			{
				if (File.Exists(file))
				{
					File.Replace(text2, file, null);
				}
				else
				{
					File.Move(text2, file);
				}
			}
			finally
			{
				try
				{
					if (File.Exists(text2))
					{
						File.Delete(text2);
					}
				}
				catch
				{
				}
			}
		}

		public static Dictionary<string, object> ReadJsonObject(string file)
		{
			try
			{
				if (File.Exists(file))
				{
					Dictionary<string, object> dictionary = Store.Json().DeserializeObject(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object>;
					if (dictionary != null)
					{
						return dictionary;
					}
				}
			}
			catch (Exception ex)
			{
				Store.Log(ex);
			}
			return new Dictionary<string, object>();
		}

		public static bool IsNetworkFailure(Exception ex)
		{
			WebException ex2 = ex as WebException;
			if (ex2 == null)
			{
				if (!(ex is IOException))
				{
					return ex is SocketException;
				}
				return true;
			}
			return ex2.Status != WebExceptionStatus.ProtocolError;
		}

		public static byte[] Http(string url, int timeoutMs, int maxBytes, Dictionary<string, string> headers)
		{
			try
			{
				return HttpCore(url, timeoutMs, maxBytes, headers);
			}
			catch (Exception ex)
			{
				if (IsNetworkFailure(ex))
				{
					NetFailed = true;
				}
				throw;
			}
		}

		private static IPEndPoint PreferIPv4(ServicePoint sp, IPEndPoint remote, int retry)
		{
			if (remote.AddressFamily == AddressFamily.InterNetworkV6 && retry < 8)
			{
				throw new InvalidOperationException("IPv6 pulado");
			}
			return null;
		}

		private static byte[] HttpCore(string url, int timeoutMs, int maxBytes, Dictionary<string, string> headers)
		{
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
			httpWebRequest.Timeout = timeoutMs;
			httpWebRequest.ReadWriteTimeout = timeoutMs;
			httpWebRequest.UserAgent = "ArcadeHub/" + HubInfo.Version;
			httpWebRequest.ServicePoint.BindIPEndPointDelegate = PreferIPv4;
			httpWebRequest.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			if (headers != null)
			{
				foreach (KeyValuePair<string, string> header in headers)
				{
					if (header.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase))
					{
						httpWebRequest.UserAgent = header.Value;
					}
					else if (header.Key.Equals("Accept", StringComparison.OrdinalIgnoreCase))
					{
						httpWebRequest.Accept = header.Value;
					}
					else if (header.Key == "X-Conn-Group")
					{
						httpWebRequest.ConnectionGroupName = header.Value;
					}
					else
					{
						httpWebRequest.Headers[header.Key] = header.Value;
					}
				}
			}
			using (HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse())
			{
				using (Stream stream = httpWebResponse.GetResponseStream())
				{
					using (MemoryStream memoryStream = new MemoryStream())
					{
						byte[] array = new byte[65536];
						int count;
						while ((count = stream.Read(array, 0, array.Length)) > 0)
						{
							memoryStream.Write(array, 0, count);
							if (memoryStream.Length > maxBytes)
							{
								throw new InvalidOperationException("Resposta grande demais.");
							}
						}
						return memoryStream.ToArray();
					}
				}
			}
		}

		public static string HttpText(string url, int timeoutMs, Dictionary<string, string> headers)
		{
			return Encoding.UTF8.GetString(Http(url, timeoutMs, 67108864, headers));
		}

		public static object ParseJson(string text)
		{
			return Store.Json().DeserializeObject(text);
		}

		public static List<object> List(object o)
		{
			List<object> list = new List<object>();
			if (o is object[])
			{
				list.AddRange((object[])o);
			}
			else if (o is ArrayList)
			{
				foreach (object item in (ArrayList)o)
				{
					list.Add(item);
				}
			}
			else if (o is IEnumerable && !(o is string) && !(o is IDictionary))
			{
				foreach (object item2 in (IEnumerable)o)
				{
					list.Add(item2);
				}
			}
			return list;
		}

		public static Dictionary<string, object> Dict(object o)
		{
			return (o as Dictionary<string, object>) ?? new Dictionary<string, object>();
		}

		public static string SafeFileName(string s, int max)
		{
			string text = s ?? "";
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char oldChar in invalidFileNameChars)
			{
				text = text.Replace(oldChar, '_');
			}
			text = text.Trim().TrimEnd('.');
			if (text.Length > max)
			{
				text = text.Substring(0, max);
			}
			if (text.Length != 0)
			{
				return text;
			}
			return "jogo";
		}

		public static bool ValidId(string id)
		{
			return Regex.IsMatch(id ?? "", "^[A-Za-z0-9_\\-.:|]{1,160}$");
		}

		public static string Sha256File(string file)
		{
			using (SHA256 sHA = SHA256.Create())
			{
				using (FileStream inputStream = File.OpenRead(file))
				{
					return BitConverter.ToString(sHA.ComputeHash(inputStream)).Replace("-", "").ToLowerInvariant();
				}
			}
		}

		public static string NormTitle(string t)
		{
			string input = (t ?? "").ToLowerInvariant();
			input = Regex.Replace(input, "\\s*[\\(\\[][^\\)\\]]*[\\)\\]]", " ");
			input = input.Normalize(NormalizationForm.FormD);
			StringBuilder stringBuilder = new StringBuilder();
			string text = input;
			foreach (char c in text)
			{
				if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
				{
					stringBuilder.Append(c);
				}
			}
			input = stringBuilder.ToString().Replace("&", " and ");
			input = Regex.Replace(input, ",\\s*the\\b", " ");
			input = Regex.Replace(input, "^the\\s+", " ");
			input = Regex.Replace(input, "[^a-z0-9]+", " ").Trim();
			return Regex.Replace(input, "\\s+", " ");
		}

		public static double TitleScore(string a, string b)
		{
			string text = NormTitle(a);
			string text2 = NormTitle(b);
			if (text.Length == 0 || text2.Length == 0)
			{
				return 0.0;
			}
			if (text == text2)
			{
				return 1.0;
			}
			if (text.Replace(" ", "") == text2.Replace(" ", ""))
			{
				return 0.98;
			}
			HashSet<string> hashSet = new HashSet<string>(text.Split(' '));
			HashSet<string> tb = new HashSet<string>(text2.Split(' '));
			int num = Enumerable.Count(hashSet, (string x) => tb.Contains(x));
			double num2 = 2.0 * (double)num / (double)(hashSet.Count + tb.Count) * 0.95;
			if (Math.Abs(text.Length - text2.Length) <= 4 && text.Length <= 80 && text2.Length <= 80)
			{
				num2 = Math.Max(num2, (1.0 - (double)Levenshtein(text, text2) / (double)Math.Max(text.Length, text2.Length)) * 0.93);
			}
			return num2;
		}

		private static int Levenshtein(string a, string b)
		{
			int[] array = new int[b.Length + 1];
			int[] array2 = new int[b.Length + 1];
			for (int i = 0; i <= b.Length; i++)
			{
				array[i] = i;
			}
			for (int j = 1; j <= a.Length; j++)
			{
				array2[0] = j;
				for (int k = 1; k <= b.Length; k++)
				{
					array2[k] = Math.Min(Math.Min(array2[k - 1] + 1, array[k] + 1), array[k - 1] + ((a[j - 1] != b[k - 1]) ? 1 : 0));
				}
				int[] array3 = array;
				array = array2;
				array2 = array3;
			}
			return array[b.Length];
		}

		public static int RegionBonus(string name)
		{
			string text = (name ?? "").ToLowerInvariant();
			if (text.Contains("(usa") || text.Contains("(world"))
			{
				return 3;
			}
			if (text.Contains("(europe") || text.Contains("brazil"))
			{
				return 2;
			}
			if (text.Contains("(japan"))
			{
				return 1;
			}
			return 0;
		}
	}
}
