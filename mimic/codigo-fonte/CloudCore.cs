// mimic — Mimic Cloud: base comum a todos os provedores de armazenamento.
// O launcher fala só com ICloudProvider; Google Drive, OneDrive e a pasta local implementam a mesma interface.
// Caminhos são lógicos ("Saves/jogo/manifest.json"); cada provedor decide como representá-los.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	public enum CloudErrorKind
	{
		Offline,          // sem rede, DNS, tempo esgotado, circuito aberto
		Auth,             // sessão expirada ou acesso revogado: precisa entrar de novo
		Forbidden,        // permissão insuficiente (escopo) — não tentar de novo
		RateLimited,      // 429 / limite de uso do projeto ou do usuário
		StorageFull,      // a conta do jogador está sem espaço
		NotFound,
		Conflict,         // já existe / a versão mudou (412, 409)
		Server,           // 5xx
		Invalid,          // pedido inválido (400) ou resposta inesperada
		Integrity         // o arquivo não confere (hash/tamanho)
	}

	public class CloudException : Exception
	{
		public CloudErrorKind Kind;
		public int Status;
		public DateTime RetryAtUtc;

		public CloudException(CloudErrorKind kind, string message) : this(kind, message, 0) { }

		public CloudException(CloudErrorKind kind, string message, int status) : base(message)
		{
			Kind = kind;
			Status = status;
		}

		// Erros que valem uma nova tentativa automática mais tarde (a fila cuida disso).
		public bool Transient
		{
			get { return Kind == CloudErrorKind.Offline || Kind == CloudErrorKind.RateLimited || Kind == CloudErrorKind.Server; }
		}
	}

	public class CloudFile
	{
		public string Path = "";        // caminho lógico
		public string RemoteId = "";    // id do provedor (Drive file id, item id do OneDrive, caminho local)
		public long Size;
		public string ETag = "";        // controle de versão do provedor (eTag do OneDrive, version do Drive)
		public DateTime ModifiedUtc;
		public string Md5 = "";         // Google (md5Checksum)
		public string QuickXor = "";    // OneDrive (quickXorHash)
		public string Sha256 = "";      // pasta local
	}

	public class CloudAccountInfo
	{
		public string Name = "";
		public string Email = "";
	}

	public class CloudStorageInfo
	{
		public bool Available;   // false quando o provedor não informa a cota com a permissão usada
		public long Total;
		public long Used;
		public long Free { get { return Total > 0 ? Math.Max(0, Total - Used) : -1; } }
	}

	// Fonte do token de acesso (vem do Mimic Identity). Mantém os provedores sem saber como a sessão é guardada.
	public interface IAccessTokenSource
	{
		string AccessToken();
		void Invalidate();
	}

	public interface ICloudProvider
	{
		string Id { get; }
		string DisplayName { get; }
		bool SupportsConditionalWrite { get; }
		CloudAccountInfo GetAccountInfo();
		CloudStorageInfo GetStorageInfo();
		void InitializeStorage();
		List<CloudFile> ListFiles(string folder);                                  // arquivos diretos da pasta lógica
		CloudFile GetFileMetadata(string path);                                     // null se não existir
		void CreateFolder(string path);
		CloudFile UploadFile(string path, byte[] data, string contentType);         // cria; Conflict se já existir
		CloudFile UpdateFile(string path, byte[] data, string contentType, string ifMatch); // ifMatch null = sem condição
		byte[] DownloadFile(string path, long maxBytes);
		void DeleteFile(string path);
		bool VerifyFile(CloudFile remote, byte[] data);
		bool CheckConnection();
		int DeleteAllAppData();   // "Excluir meus dados do mimic na nuvem" (só a área do app; pedido explícito do jogador)
	}

	public static class CloudLog
	{
		// Os testes trocam o destino; no programa vai para o log do mimic (nunca com tokens).
		public static Action<string> Sink = delegate (string m) { Store.Warn(m); };

		public static void Warn(string m)
		{
			try { Sink(Redact(m)); } catch { }
		}

		public static string Redact(string m)
		{
			string s = m ?? "";
			s = Regex.Replace(s, "(?i)(access_token|refresh_token|id_token|code|client_secret|Bearer)([=: \"]+)[A-Za-z0-9\\-_.~+/]{8,}", "$1$2[oculto]");
			return s;
		}
	}

	public static class CloudPaths
	{
		// Caminho lógico: segmentos simples separados por "/", sem "..", sem barra invertida, sem caracteres de controle.
		public static string Check(string path)
		{
			string p = (path ?? "").Trim('/');
			if (p.Length == 0 || p.Length > 400)
			{
				throw new CloudException(CloudErrorKind.Invalid, "Caminho de nuvem inválido.");
			}
			foreach (string seg in p.Split('/'))
			{
				if (!Regex.IsMatch(seg, "^[A-Za-z0-9_\\-.]{1,120}$") || seg == "." || seg == "..")
				{
					throw new CloudException(CloudErrorKind.Invalid, "Caminho de nuvem inválido: " + seg);
				}
			}
			return p;
		}

		public static string Parent(string path)
		{
			int i = path.LastIndexOf('/');
			return i < 0 ? "" : path.Substring(0, i);
		}

		public static string Name(string path)
		{
			int i = path.LastIndexOf('/');
			return i < 0 ? path : path.Substring(i + 1);
		}

		// Parte de um nome de arquivo segura para caminho lógico.
		public static string Slug(string s, int max)
		{
			string t = Regex.Replace(s ?? "", "[^A-Za-z0-9_\\-]+", "-").Trim('-');
			if (t.Length > max) t = t.Substring(0, max).Trim('-');
			return t.Length == 0 ? "x" : t;
		}
	}

	public static class CloudHash
	{
		public static string Sha256(byte[] d)
		{
			using (SHA256 h = SHA256.Create()) return Hex(h.ComputeHash(d));
		}

		public static string Md5(byte[] d)
		{
			using (MD5 h = MD5.Create()) return Hex(h.ComputeHash(d));
		}

		public static string Hex(byte[] b)
		{
			return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
		}

		public static string B64Url(byte[] b)
		{
			return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
		}

		public static byte[] FromB64Url(string s)
		{
			string t = (s ?? "").Replace('-', '+').Replace('_', '/');
			switch (t.Length % 4) { case 2: t += "=="; break; case 3: t += "="; break; }
			return Convert.FromBase64String(t);
		}

		public static string Random(int bytes)
		{
			byte[] b = new byte[bytes];
			using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b);
			return B64Url(b);
		}

		// QuickXorHash do OneDrive (base64), para conferir uploads sem baixar de novo.
		public static string QuickXor(byte[] data)
		{
			// porta direta da implementação de referência publicada pela Microsoft (uma única passada)
			const int WidthInBits = 160, Shift = 11, BitsInLastCell = 32;
			ulong[] cells = new ulong[(WidthInBits - 1) / 64 + 1];
			int cbSize = data.Length;
			unchecked
			{
				int vectorArrayIndex = 0, vectorOffset = 0;
				int iterations = Math.Min(cbSize, WidthInBits);
				for (int i = 0; i < iterations; i++)
				{
					bool isLastCell = vectorArrayIndex == cells.Length - 1;
					int bitsInVectorCell = isLastCell ? BitsInLastCell : 64;
					if (vectorOffset <= bitsInVectorCell - 8)
					{
						for (int j = i; j < cbSize; j += WidthInBits) cells[vectorArrayIndex] ^= (ulong)data[j] << vectorOffset;
					}
					else
					{
						int index1 = vectorArrayIndex, index2 = isLastCell ? 0 : vectorArrayIndex + 1;
						int low = bitsInVectorCell - vectorOffset;
						byte x = 0;
						for (int j = i; j < cbSize; j += WidthInBits) x ^= data[j];
						cells[index1] ^= (ulong)x << vectorOffset;
						cells[index2] ^= (ulong)x >> low;
					}
					vectorOffset += Shift;
					while (vectorOffset >= bitsInVectorCell)
					{
						vectorArrayIndex = isLastCell ? 0 : vectorArrayIndex + 1;
						vectorOffset -= bitsInVectorCell;
					}
				}
			}
			byte[] rgb = new byte[(WidthInBits - 1) / 8 + 1];
			for (int i = 0; i < cells.Length - 1; i++) Buffer.BlockCopy(BitConverter.GetBytes(cells[i]), 0, rgb, i * 8, 8);
			Buffer.BlockCopy(BitConverter.GetBytes(cells[cells.Length - 1]), 0, rgb, (cells.Length - 1) * 8, rgb.Length - (cells.Length - 1) * 8);
			byte[] lengthBytes = BitConverter.GetBytes((long)cbSize);
			for (int i = 0; i < lengthBytes.Length; i++) rgb[(WidthInBits / 8) - lengthBytes.Length + i] ^= lengthBytes[i];
			return Convert.ToBase64String(rgb);
		}
	}

	public class CloudResponse
	{
		public int Status;
		public byte[] Body = new byte[0];
		public WebHeaderCollection Headers;
		public string Text { get { return Encoding.UTF8.GetString(Body); } }
		public string Header(string name) { return Headers == null ? "" : (Headers[name] ?? ""); }
	}

	// HTTP com: lista de hosts permitidos, só HTTPS, novas tentativas com espera exponencial + jitter,
	// respeito ao Retry-After e um "disjuntor" por provedor que suspende as chamadas depois de falhas seguidas.
	public static class CloudHttp
	{
		private static readonly string[] AllowedHosts = new string[]
		{
			"www.googleapis.com", "oauth2.googleapis.com", "accounts.google.com", "openidconnect.googleapis.com",
			"graph.microsoft.com", "login.microsoftonline.com"
		};

		private static readonly string[] AllowedSuffixes = new string[]
		{
			".sharepoint.com", ".onedrive.com", ".1drv.com", ".livefilestore.com", ".files.1drv.com", ".storage.live.com"
		};

		private class Breaker { public int Failures; public DateTime OpenUntil; }

		private static readonly Dictionary<string, Breaker> breakers = new Dictionary<string, Breaker>();
		private static readonly Random jitter = new Random();

		public static int MaxAttempts = 4;
		public static Action<TimeSpan> Pause = delegate (TimeSpan t) { Thread.Sleep(t); };   // testes trocam para não esperar
		public static int MaxWaitSeconds = 30;      // espera máxima dentro de uma chamada; além disso, a fila reagenda
		public static int BreakerThreshold = 5;
		public static TimeSpan BreakerOpen = TimeSpan.FromMinutes(2);

		public static bool HostAllowed(Uri u)
		{
			if (u == null || u.Scheme != "https") return false;
			string h = u.Host.ToLowerInvariant();
			if (AllowedHosts.Contains(h)) return true;
			foreach (string s in AllowedSuffixes) if (h.EndsWith(s)) return true;
			return false;
		}

		public static bool CircuitOpen(string key)
		{
			lock (breakers)
			{
				Breaker b;
				return breakers.TryGetValue(key, out b) && b.OpenUntil > DateTime.UtcNow;
			}
		}

		public static void ResetCircuit(string key)
		{
			lock (breakers) breakers.Remove(key);
		}

		private static void Fail(string key)
		{
			lock (breakers)
			{
				Breaker b;
				if (!breakers.TryGetValue(key, out b)) { b = new Breaker(); breakers[key] = b; }
				b.Failures++;
				if (b.Failures >= BreakerThreshold) b.OpenUntil = DateTime.UtcNow.Add(BreakerOpen);
			}
		}

		private static void Ok(string key)
		{
			lock (breakers) breakers.Remove(key);
		}

		public static TimeSpan Backoff(int attempt)
		{
			double baseMs = Math.Min(30000, 1000 * Math.Pow(2, attempt));
			double j;
			lock (jitter) j = jitter.NextDouble();
			return TimeSpan.FromMilliseconds(baseMs / 2 + j * baseMs / 2);   // "equal jitter"
		}

		public static int RetryAfterSeconds(CloudResponse r)
		{
			string v = r.Header("Retry-After");
			int s;
			if (int.TryParse(v, out s)) return Math.Max(0, s);
			DateTime when;
			if (DateTime.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out when))
			{
				return Math.Max(0, (int)(when - DateTime.UtcNow).TotalSeconds);
			}
			return -1;
		}

		public static CloudResponse Send(string breakerKey, string method, string url, Dictionary<string, string> headers, byte[] body, string contentType, int timeoutMs)
		{
			Uri u = new Uri(url);
			if (!HostAllowed(u))
			{
				throw new CloudException(CloudErrorKind.Invalid, "Endereço de nuvem não permitido: " + u.Host);
			}
			if (CircuitOpen(breakerKey))
			{
				throw new CloudException(CloudErrorKind.Offline, "A nuvem está com falhas seguidas; o mimic vai tentar de novo em alguns minutos.");
			}
			for (int attempt = 0; ; attempt++)
			{
				CloudResponse res;
				try
				{
					res = Once(method, u, headers, body, contentType, timeoutMs);
				}
				catch (WebException ex)
				{
					Fail(breakerKey);
					if (attempt + 1 < MaxAttempts)
					{
						Pause(Backoff(attempt));
						continue;
					}
					throw new CloudException(CloudErrorKind.Offline, "Sem conexão com a nuvem agora (" + ex.Status + ").");
				}
				catch (IOException)
				{
					Fail(breakerKey);
					if (attempt + 1 < MaxAttempts)
					{
						Pause(Backoff(attempt));
						continue;
					}
					throw new CloudException(CloudErrorKind.Offline, "A conexão com a nuvem caiu.");
				}
				bool retryable = res.Status == 429 || res.Status == 500 || res.Status == 502 || res.Status == 503 || res.Status == 504
					|| (res.Status == 403 && Regex.IsMatch(res.Text, "rateLimitExceeded|userRateLimitExceeded"));
				if (!retryable)
				{
					if (res.Status < 500) Ok(breakerKey);
					return res;
				}
				if (res.Status >= 500) Fail(breakerKey);
				int ra = RetryAfterSeconds(res);
				TimeSpan wait = ra >= 0 ? TimeSpan.FromSeconds(ra) : Backoff(attempt);
				if (attempt + 1 >= MaxAttempts || wait.TotalSeconds > MaxWaitSeconds)
				{
					return res;   // quem chamou converte em RateLimited/Server com a hora de tentar de novo
				}
				Pause(wait);
			}
		}

		// Só para testes automatizados: substitui a rede por um simulador das APIs (nunca usado pelo programa).
		public static Func<string, Uri, Dictionary<string, string>, byte[], string, CloudResponse> Transport;

		private static CloudResponse Once(string method, Uri u, Dictionary<string, string> headers, byte[] body, string contentType, int timeoutMs)
		{
			if (Transport != null) return Transport(method, u, headers ?? new Dictionary<string, string>(), body, contentType);
			HttpWebRequest req = (HttpWebRequest)WebRequest.Create(u);
			req.Method = method;
			req.Timeout = timeoutMs;
			req.ReadWriteTimeout = Math.Max(timeoutMs, 60000);
			req.UserAgent = "mimic/" + HubInfo.Version;
			req.AllowAutoRedirect = false;   // redirecionamento é seguido à mão, sem levar o token (OneDrive manda para outro host)
			req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			if (headers != null)
			{
				foreach (KeyValuePair<string, string> h in headers)
				{
					if (h.Key.Equals("Content-Range", StringComparison.OrdinalIgnoreCase)) req.Headers.Add("Content-Range", h.Value);
					else if (h.Key.Equals("Accept", StringComparison.OrdinalIgnoreCase)) req.Accept = h.Value;
					else req.Headers[h.Key] = h.Value;
				}
			}
			if (body != null)
			{
				req.ContentType = contentType ?? "application/octet-stream";
				req.ContentLength = body.Length;
				using (Stream s = req.GetRequestStream()) s.Write(body, 0, body.Length);
			}
			else if (method == "POST" || method == "PUT" || method == "PATCH")
			{
				req.ContentLength = 0;
			}
			CloudResponse res = new CloudResponse();
			HttpWebResponse resp = null;
			try
			{
				resp = (HttpWebResponse)req.GetResponse();
			}
			catch (WebException ex)
			{
				resp = ex.Response as HttpWebResponse;
				if (resp == null) throw;
			}
			using (resp)
			{
				res.Status = (int)resp.StatusCode;
				res.Headers = resp.Headers;
				using (Stream s = resp.GetResponseStream())
				using (MemoryStream ms = new MemoryStream())
				{
					if (s != null) s.CopyTo(ms);
					res.Body = ms.ToArray();
				}
			}
			return res;
		}

		// Classifica uma resposta de erro dos provedores.
		public static CloudException ErrorOf(CloudResponse r, string what)
		{
			string t = r.Text;
			int s = r.Status;
			CloudException ex;
			if (s == 401) ex = new CloudException(CloudErrorKind.Auth, "A sessão da nuvem expirou. Entre de novo.", s);
			else if (s == 403 && Regex.IsMatch(t, "insufficientPermissions|insufficientScopes|ACCESS_TOKEN_SCOPE_INSUFFICIENT", RegexOptions.IgnoreCase))
				ex = new CloudException(CloudErrorKind.Auth, "Falta a permissão de acesso ao Drive. Conecte de novo e deixe marcada a caixa do Google Drive.", s);
			else if (s == 404) ex = new CloudException(CloudErrorKind.NotFound, what + ": não encontrado.", s);
			else if (s == 409 || s == 412) ex = new CloudException(CloudErrorKind.Conflict, what + ": o arquivo mudou na nuvem.", s);
			else if (s == 507 || Regex.IsMatch(t, "storageQuotaExceeded|quotaLimitReached|insufficientStorage", RegexOptions.IgnoreCase))
				ex = new CloudException(CloudErrorKind.StorageFull, "O armazenamento da sua conta está cheio.", s);
			else if (s == 429 || Regex.IsMatch(t, "rateLimitExceeded|userRateLimitExceeded|dailyLimitExceeded|activityRateLimitExceeded", RegexOptions.IgnoreCase))
				ex = new CloudException(CloudErrorKind.RateLimited, "Limite de uso da nuvem atingido; o mimic tenta de novo mais tarde.", s);
			else if (s == 403) ex = new CloudException(CloudErrorKind.Forbidden, what + ": acesso negado (" + ShortReason(t) + ").", s);
			else if (s >= 500) ex = new CloudException(CloudErrorKind.Server, what + ": o serviço está instável (" + s + ").", s);
			else ex = new CloudException(CloudErrorKind.Invalid, what + ": resposta inesperada (" + s + " " + ShortReason(t) + ").", s);
			int ra = RetryAfterSeconds(r);
			ex.RetryAtUtc = DateTime.UtcNow.AddSeconds(ra > 0 ? ra : (ex.Kind == CloudErrorKind.RateLimited ? 120 : 60));
			return ex;
		}

		private static string ShortReason(string t)
		{
			Match m = Regex.Match(t ?? "", "\"(reason|code)\"\\s*:\\s*\"([^\"]{1,60})\"");
			return m.Success ? m.Groups[2].Value : "";
		}
	}

	// JSON leve sobre o serializador já usado pelo projeto.
	public static class J
	{
		public static Dictionary<string, object> Parse(byte[] data)
		{
			if (data == null || data.Length == 0) return new Dictionary<string, object>();
			try { return Util.Dict(Store.Json().DeserializeObject(Encoding.UTF8.GetString(data))); }
			catch { throw new CloudException(CloudErrorKind.Integrity, "Arquivo de dados da nuvem ilegível."); }
		}

		public static Dictionary<string, object> Parse(string text)
		{
			try { return Util.Dict(Store.Json().DeserializeObject(text ?? "")); }
			catch { return new Dictionary<string, object>(); }
		}

		public static byte[] Bytes(object o)
		{
			return new UTF8Encoding(false).GetBytes(Store.Json().Serialize(o));
		}

		public static string Str(object o)
		{
			return Store.Json().Serialize(o);
		}

		public static long L(Dictionary<string, object> d, string k)
		{
			long v;
			long.TryParse(Util.S(d, k), out v);
			return v;
		}

		public static int I(Dictionary<string, object> d, string k, int def)
		{
			int v;
			return int.TryParse(Util.S(d, k), out v) ? v : def;
		}

		public static DateTime T(Dictionary<string, object> d, string k)
		{
			DateTime v;
			return DateTime.TryParse(Util.S(d, k), null, System.Globalization.DateTimeStyles.RoundtripKind, out v) ? v.ToUniversalTime() : DateTime.MinValue;
		}

		public static Dictionary<string, object> O(params object[] kv)
		{
			Dictionary<string, object> d = new Dictionary<string, object>();
			for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
			return d;
		}

		public static string Now()
		{
			return DateTime.UtcNow.ToString("o");
		}
	}
}
