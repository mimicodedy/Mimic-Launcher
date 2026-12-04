// mimic — Mimic Identity: entrar com Google ou Microsoft pelo navegador padrão do sistema.
// OAuth 2.0 + OpenID Connect, Authorization Code + PKCE (S256), state e nonce, retorno por loopback (127.0.0.1)
// numa porta dinâmica que só existe durante o login. O mimic nunca vê nem guarda a senha do jogador.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ArcadeHub
{
	// Identificadores públicos dos apps registrados pelo desenvolvedor (oauth-clients.json ao lado do mimic.exe).
	// Apps desktop são clientes públicos: nada aqui é tratado como segredo (nem o "client_secret" que o Google exige
	// para apps instalados — a própria documentação do Google diz que ele não é confidencial nesse tipo de app).
	public class OAuthClient
	{
		public string Provider = "";
		public string ClientId = "";
		public string ClientSecret = "";
		public string Tenant = "consumers";

		public bool Configured
		{
			get
			{
				if (Provider == "google") return Regex.IsMatch(ClientId, "^[0-9A-Za-z\\-_]+\\.apps\\.googleusercontent\\.com$") && ClientSecret.Length > 0;
				return Regex.IsMatch(ClientId, "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$");
			}
		}

		public static string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "oauth-clients.json");

		public static OAuthClient Load(string provider)
		{
			OAuthClient c = new OAuthClient();
			c.Provider = provider;
			try
			{
				if (File.Exists(ConfigPath))
				{
					Dictionary<string, object> d = J.Parse(File.ReadAllText(ConfigPath, Encoding.UTF8));
					Dictionary<string, object> p = Util.Dict(d.ContainsKey(provider == "google" ? "google" : "microsoft") ? d[provider == "google" ? "google" : "microsoft"] : null);
					c.ClientId = Util.S(p, "client_id").Trim();
					c.ClientSecret = Util.S(p, "client_secret").Trim();
					string t = Util.S(p, "tenant").Trim();
					if (Regex.IsMatch(t, "^(consumers|common|organizations|[0-9a-fA-F\\-]{36})$")) c.Tenant = t;
				}
			}
			catch (Exception ex)
			{
				CloudLog.Warn("oauth-clients.json ilegível: " + ex.Message);
			}
			return c;
		}

		public string AuthorizeUrl { get { return Provider == "google" ? "https://accounts.google.com/o/oauth2/v2/auth" : "https://login.microsoftonline.com/" + Tenant + "/oauth2/v2.0/authorize"; } }
		public string TokenUrl { get { return Provider == "google" ? "https://oauth2.googleapis.com/token" : "https://login.microsoftonline.com/" + Tenant + "/oauth2/v2.0/token"; } }
		public string JwksUrl { get { return Provider == "google" ? "https://www.googleapis.com/oauth2/v3/certs" : "https://login.microsoftonline.com/" + Tenant + "/discovery/v2.0/keys"; } }

		public const string MsaTenant = "9188040d-6c67-4c5b-b112-36a304b66dad";   // contas pessoais Microsoft

		public string BaseScopes
		{
			get
			{
				return Provider == "google"
					? "openid email profile https://www.googleapis.com/auth/drive.appdata"
					: "openid profile email offline_access Files.ReadWrite.AppFolder";
			}
		}
	}

	public static class Pkce
	{
		public static string Verifier() { return CloudHash.Random(48); }   // 64 caracteres, dentro de 43..128

		public static string Challenge(string verifier)
		{
			using (SHA256 h = SHA256.Create()) return CloudHash.B64Url(h.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
		}
	}

	// Validação de id_token (JWT RS256): assinatura pelas chaves públicas do provedor, emissor, audiência, validade e nonce.
	public static class Jwt
	{
		private static readonly Dictionary<string, KeyValuePair<DateTime, List<Dictionary<string, object>>>> jwksCache = new Dictionary<string, KeyValuePair<DateTime, List<Dictionary<string, object>>>>();

		// Os testes trocam a origem das chaves.
		public static Func<string, byte[]> FetchJwks = delegate (string url)
		{
			CloudResponse r = CloudHttp.Send("identity", "GET", url, null, null, null, 15000);
			if (r.Status != 200) throw new CloudException(CloudErrorKind.Offline, "Não consegui obter as chaves de verificação do login.");
			return r.Body;
		};

		public static Dictionary<string, object> Decode(string token, out Dictionary<string, object> header, out byte[] signed, out byte[] signature)
		{
			string[] parts = (token ?? "").Split('.');
			if (parts.Length != 3) throw new CloudException(CloudErrorKind.Auth, "Resposta de login inválida (token malformado).");
			header = J.Parse(Encoding.UTF8.GetString(CloudHash.FromB64Url(parts[0])));
			signed = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
			signature = CloudHash.FromB64Url(parts[2]);
			return J.Parse(Encoding.UTF8.GetString(CloudHash.FromB64Url(parts[1])));
		}

		private static List<Dictionary<string, object>> Keys(string url, bool refresh)
		{
			lock (jwksCache)
			{
				KeyValuePair<DateTime, List<Dictionary<string, object>>> c;
				if (!refresh && jwksCache.TryGetValue(url, out c) && c.Key > DateTime.UtcNow) return c.Value;
			}
			List<Dictionary<string, object>> keys = Util.List(J.Parse(FetchJwks(url))["keys"]).Select(Util.Dict).ToList();
			lock (jwksCache) jwksCache[url] = new KeyValuePair<DateTime, List<Dictionary<string, object>>>(DateTime.UtcNow.AddHours(12), keys);
			return keys;
		}

		public static void ClearCache() { lock (jwksCache) jwksCache.Clear(); }

		public static bool VerifyRs256(byte[] signed, byte[] signature, string n, string e)
		{
			using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
			{
				RSAParameters p = new RSAParameters();
				p.Modulus = CloudHash.FromB64Url(n);
				p.Exponent = CloudHash.FromB64Url(e);
				rsa.ImportParameters(p);
				return rsa.VerifyData(signed, CryptoConfig.MapNameToOID("SHA256"), signature);
			}
		}

		public static Dictionary<string, object> Validate(string idToken, OAuthClient client, string nonce, DateTime nowUtc)
		{
			Dictionary<string, object> header;
			byte[] signed, signature;
			Dictionary<string, object> claims = Decode(idToken, out header, out signed, out signature);
			if (Util.S(header, "alg") != "RS256") throw new CloudException(CloudErrorKind.Auth, "Login recusado: algoritmo de assinatura inesperado.");
			string kid = Util.S(header, "kid");
			Dictionary<string, object> key = Keys(client.JwksUrl, false).FirstOrDefault(k => Util.S(k, "kid") == kid);
			if (key == null) key = Keys(client.JwksUrl, true).FirstOrDefault(k => Util.S(k, "kid") == kid);
			if (key == null || !VerifyRs256(signed, signature, Util.S(key, "n"), Util.S(key, "e")))
			{
				throw new CloudException(CloudErrorKind.Auth, "Login recusado: a assinatura do provedor não confere.");
			}
			string iss = Util.S(claims, "iss");
			bool issOk;
			if (client.Provider == "google") issOk = iss == "https://accounts.google.com" || iss == "accounts.google.com";
			else
			{
				string tid = Util.S(claims, "tid");
				issOk = Regex.IsMatch(tid, "^[0-9a-fA-F\\-]{36}$") && iss == "https://login.microsoftonline.com/" + tid + "/v2.0"
					&& (client.Tenant == "common" || client.Tenant == "organizations" || tid.Equals(client.Tenant == "consumers" ? OAuthClient.MsaTenant : client.Tenant, StringComparison.OrdinalIgnoreCase));
			}
			if (!issOk) throw new CloudException(CloudErrorKind.Auth, "Login recusado: emissor inesperado.");
			object aud = claims.ContainsKey("aud") ? claims["aud"] : null;
			bool audOk = (aud is string) ? (string)aud == client.ClientId : Util.List(aud).Any(a => (a ?? "").ToString() == client.ClientId);
			if (!audOk) throw new CloudException(CloudErrorKind.Auth, "Login recusado: o token não é para o mimic.");
			long exp = J.L(claims, "exp");
			DateTime expAt = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(exp);
			if (exp == 0 || expAt < nowUtc.AddMinutes(-5)) throw new CloudException(CloudErrorKind.Auth, "Login recusado: token expirado (confira o relógio do PC).");
			long iat = J.L(claims, "iat");
			if (iat > 0 && new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(iat) > nowUtc.AddMinutes(10)) throw new CloudException(CloudErrorKind.Auth, "Login recusado: token emitido no futuro (confira o relógio do PC).");
			if (nonce != null && Util.S(claims, "nonce") != nonce) throw new CloudException(CloudErrorKind.Auth, "Login recusado: nonce não confere.");
			if (Util.S(claims, "sub").Length == 0) throw new CloudException(CloudErrorKind.Auth, "Login recusado: conta sem identificador.");
			return claims;
		}
	}

	// Credenciais guardadas com a proteção de dados do Windows (DPAPI, só este usuário do Windows abre).
	public static class TokenVault
	{
		private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("mimic.identity.v1");

		public static void Save(string file, Dictionary<string, object> data)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(file));
			byte[] enc = ProtectedData.Protect(J.Bytes(data), Entropy, DataProtectionScope.CurrentUser);
			string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
			File.WriteAllBytes(tmp, enc);
			if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
		}

		public static Dictionary<string, object> Load(string file)
		{
			try
			{
				if (!File.Exists(file)) return null;
				return J.Parse(ProtectedData.Unprotect(File.ReadAllBytes(file), Entropy, DataProtectionScope.CurrentUser));
			}
			catch (Exception ex)
			{
				CloudLog.Warn("Credencial local ilegível (" + ex.GetType().Name + "); será preciso entrar de novo.");
				return null;
			}
		}

		public static void Erase(string file)
		{
			try
			{
				if (!File.Exists(file)) return;
				// sobrescreve antes de apagar (melhor esforço; SSDs não garantem)
				long n = new FileInfo(file).Length;
				File.WriteAllBytes(file, new byte[n]);
				File.Delete(file);
			}
			catch { }
		}
	}

	// Sessão de um provedor: fornece o token de acesso e renova sozinha com o refresh token.
	public class ProviderSession : IAccessTokenSource
	{
		private readonly object gate = new object();
		private readonly string file;
		private readonly OAuthClient client;
		private Dictionary<string, object> data;

		public bool AuthRequired;   // o acesso foi revogado/expirou de vez
		public Action OnAuthLost;

		public ProviderSession(string file, OAuthClient client)
		{
			this.file = file;
			this.client = client;
			data = TokenVault.Load(file);
		}

		public bool HasCredentials { get { lock (gate) return data != null && Util.S(data, "refresh").Length > 0; } }
		public string Scopes { get { lock (gate) return data == null ? "" : Util.S(data, "scope"); } }

		public static Func<string, Dictionary<string, string>, CloudResponse> PostForm = delegate (string url, Dictionary<string, string> f)
		{
			byte[] body = Encoding.UTF8.GetBytes(string.Join("&", f.Select(kv => Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value ?? ""))));
			return CloudHttp.Send("identity", "POST", url, null, body, "application/x-www-form-urlencoded", 20000);
		};

		public void SaveTokens(Dictionary<string, object> tokenResponse, string scopeRequested)
		{
			lock (gate)
			{
				Dictionary<string, object> d = data ?? new Dictionary<string, object>();
				d["access"] = Util.S(tokenResponse, "access_token");
				if (Util.S(tokenResponse, "refresh_token").Length > 0) d["refresh"] = Util.S(tokenResponse, "refresh_token");
				int sec = J.I(tokenResponse, "expires_in", 3600);
				d["expires"] = DateTime.UtcNow.AddSeconds(Math.Max(120, sec)).ToString("o");
				string sc = Util.S(tokenResponse, "scope");
				d["scope"] = sc.Length > 0 ? sc : scopeRequested;
				d["saved"] = J.Now();
				data = d;
				TokenVault.Save(file, d);
				AuthRequired = false;
			}
		}

		public string AccessToken()
		{
			lock (gate)
			{
				if (data == null || Util.S(data, "refresh").Length == 0)
				{
					AuthRequired = true;
					throw new CloudException(CloudErrorKind.Auth, "Entre na sua conta para usar a nuvem.");
				}
				if (J.T(data, "expires") > DateTime.UtcNow.AddMinutes(2) && Util.S(data, "access").Length > 0) return Util.S(data, "access");
				Dictionary<string, string> f = new Dictionary<string, string>();
				f["client_id"] = client.ClientId;
				if (client.Provider == "google") f["client_secret"] = client.ClientSecret;
				f["grant_type"] = "refresh_token";
				f["refresh_token"] = Util.S(data, "refresh");
				if (client.Provider != "google") f["scope"] = client.BaseScopes;
				CloudResponse r = PostForm(client.TokenUrl, f);
				Dictionary<string, object> d = J.Parse(r.Text);
				if (r.Status != 200 || Util.S(d, "access_token").Length == 0)
				{
					string err = Util.S(d, "error");
					if (err == "invalid_grant" || err == "interaction_required" || err == "unauthorized_client" || err == "invalid_client")
					{
						AuthRequired = true;
						if (OnAuthLost != null) try { OnAuthLost(); } catch { }
						throw new CloudException(CloudErrorKind.Auth, "O acesso do mimic à sua conta foi removido ou expirou. Entre de novo.");
					}
					if (r.Status == 429 || r.Status >= 500) throw CloudHttp.ErrorOf(r, "Renovar sessão");
					throw new CloudException(CloudErrorKind.Offline, "Não consegui renovar a sessão agora.");
				}
				SaveTokens(d, Util.S(data, "scope"));
				return Util.S(data, "access");
			}
		}

		public void Invalidate()
		{
			lock (gate) if (data != null) data["expires"] = DateTime.MinValue.ToString("o");
		}

		// Revoga no provedor quando ele permite (Google tem endpoint; Microsoft não tem para apps públicos).
		public bool Revoke()
		{
			string rt;
			lock (gate) rt = data == null ? "" : Util.S(data, "refresh");
			if (rt.Length == 0 || client.Provider != "google") return false;
			try
			{
				CloudResponse r = PostForm("https://oauth2.googleapis.com/revoke", new Dictionary<string, string> { { "token", rt } });
				return r.Status == 200;
			}
			catch { return false; }
		}

		public void Forget()
		{
			lock (gate) { data = null; TokenVault.Erase(file); }
		}
	}

	// Recebe o retorno do navegador: escuta só no loopback, numa porta escolhida pelo sistema, e fecha ao terminar.
	public class LoopbackReceiver : IDisposable
	{
		private readonly TcpListener v4;
		private TcpListener v6;
		private volatile bool stopped;
		public readonly int Port;

		public LoopbackReceiver()
		{
			v4 = new TcpListener(IPAddress.Loopback, 0);
			v4.Start();
			Port = ((IPEndPoint)v4.LocalEndpoint).Port;
			try
			{
				v6 = new TcpListener(IPAddress.IPv6Loopback, Port);   // "localhost" pode resolver para ::1
				v6.Start();
			}
			catch { v6 = null; }
		}

		// Espera um pedido com "state"; responde com a página devolvida por render. Retorna null em cancelamento/tempo esgotado.
		public Dictionary<string, string> Wait(string expectedState, TimeSpan timeout, Func<Dictionary<string, string>, string> render)
		{
			DateTime until = DateTime.UtcNow.Add(timeout);
			while (!stopped && DateTime.UtcNow < until)
			{
				TcpListener l = v4.Pending() ? v4 : (v6 != null && v6.Pending() ? v6 : null);
				if (l == null) { Thread.Sleep(80); continue; }
				TcpClient c;
				try { c = l.AcceptTcpClient(); } catch { continue; }
				using (c)
				{
					try
					{
						c.ReceiveTimeout = 5000;
						c.SendTimeout = 5000;
						NetworkStream ns = c.GetStream();
						string line = ReadLine(ns);
						Match m = Regex.Match(line, "^GET (/[^ ]{0,4000}) HTTP/1\\.[01]$");
						Dictionary<string, string> q = new Dictionary<string, string>();
						if (m.Success)
						{
							string target = m.Groups[1].Value;
							int qi = target.IndexOf('?');
							if (qi >= 0)
							{
								foreach (string kv in target.Substring(qi + 1).Split('&'))
								{
									int e = kv.IndexOf('=');
									if (e > 0) q[Uri.UnescapeDataString(kv.Substring(0, e).Replace('+', ' '))] = Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '));
								}
							}
						}
						string st;
						bool mine = q.TryGetValue("state", out st) && st == expectedState;
						string html = mine ? render(q) : "<!doctype html><meta charset=utf-8><title>mimic</title><p>Pedido desconhecido.</p>";
						byte[] body = Encoding.UTF8.GetBytes(html);
						byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (mine ? "200 OK" : "400 Bad Request") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length
							+ "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n");
						ns.Write(head, 0, head.Length);
						ns.Write(body, 0, body.Length);
						ns.Flush();
						if (mine) return q;
					}
					catch { }
				}
			}
			return null;
		}

		private static string ReadLine(NetworkStream ns)
		{
			StringBuilder sb = new StringBuilder();
			int b, guard = 0;
			while ((b = ns.ReadByte()) >= 0 && guard++ < 8192)
			{
				if (b == '\n') break;
				if (b != '\r') sb.Append((char)b);
			}
			return sb.ToString();
		}

		public void Stop() { stopped = true; }

		public void Dispose()
		{
			stopped = true;
			try { v4.Stop(); } catch { }
			try { if (v6 != null) v6.Stop(); } catch { }
		}
	}

	// Resultado de um login bem-sucedido, antes de virar conta ativa.
	public class LoginResult
	{
		public string Provider = "";
		public string Issuer = "";
		public string Subject = "";
		public string Name = "";
		public string Email = "";
		public Dictionary<string, object> Tokens;
		public string Scope = "";

		// Identificador estável: emissor + sujeito (nunca o e-mail). Contas de provedores diferentes nunca coincidem.
		public string AccountKey
		{
			get
			{
				string h = CloudHash.Sha256(Encoding.UTF8.GetBytes(Issuer.ToLowerInvariant() + "|" + Subject));
				return (Provider == "google" ? "g-" : "m-") + h.Substring(0, 24);
			}
		}
	}

	// Fluxo de login (um por vez). A interface pergunta o estado com Poll().
	public static class IdentityFlow
	{
		private static readonly object gate = new object();
		private static LoopbackReceiver receiver;
		private static Dictionary<string, object> state = J.O("state", "none");

		public static Action<string> OpenBrowser = delegate (string url)
		{
			ProcessStartInfo p = new ProcessStartInfo(url);
			p.UseShellExecute = true;   // navegador padrão do sistema; nada de janela embutida
			Process.Start(p);
		};

		public static Action<LoginResult> Completed;   // MimicAccounts liga isto

		public static Dictionary<string, object> Poll()
		{
			lock (gate) return new Dictionary<string, object>(state);
		}

		private static void Set(params object[] kv)
		{
			lock (gate) state = J.O(kv);
		}

		public static void Cancel()
		{
			LoopbackReceiver r;
			lock (gate) { r = receiver; receiver = null; }
			if (r != null) { r.Stop(); }
			Set("state", "cancelled");
		}

		// extraScope: pedido incremental (ex.: drive.file para exportar screenshots visíveis). loginHint ajuda a manter a mesma conta.
		public static Dictionary<string, object> Start(string provider, string extraScope, string loginHint)
		{
			// Só Google Drive nesta versão (decisão do produto). O OneDriveProvider continua no código, desligado.
			if (provider != "google") throw new ApiException("Nesta versão o mimic entra só com Google.", 400);
			OAuthClient client = OAuthClient.Load(provider);
			if (!client.Configured)
			{
				return J.O("state", "unconfigured", "provider", provider);
			}
			Cancel();
			LoopbackReceiver rec = new LoopbackReceiver();
			string redirect = provider == "google" ? "http://127.0.0.1:" + rec.Port : "http://localhost:" + rec.Port;
			string verifier = Pkce.Verifier();
			string st = CloudHash.Random(24);
			string nonce = CloudHash.Random(24);
			string scope = client.BaseScopes + (string.IsNullOrEmpty(extraScope) ? "" : " " + extraScope);
			Dictionary<string, string> q = new Dictionary<string, string>();
			q["client_id"] = client.ClientId;
			q["response_type"] = "code";
			q["redirect_uri"] = redirect;
			q["scope"] = scope;
			q["state"] = st;
			q["nonce"] = nonce;
			q["code_challenge"] = Pkce.Challenge(verifier);
			q["code_challenge_method"] = "S256";
			if (provider == "google")
			{
				q["access_type"] = "offline";
				q["prompt"] = "consent select_account";
				q["include_granted_scopes"] = "true";
			}
			else
			{
				q["response_mode"] = "query";
				q["prompt"] = "select_account";
			}
			if (!string.IsNullOrEmpty(loginHint)) q["login_hint"] = loginHint;
			string url = client.AuthorizeUrl + "?" + string.Join("&", q.Select(kv => Uri.EscapeDataString(kv.Key) + "=" + Uri.EscapeDataString(kv.Value)));
			lock (gate) receiver = rec;
			Set("state", "pending", "provider", provider);
			Thread t = new Thread(() => Run(rec, client, st, nonce, verifier, redirect, scope));
			t.IsBackground = true;
			t.Start();
			try
			{
				OpenBrowser(url);
			}
			catch (Exception ex)
			{
				rec.Stop();
				Set("state", "error", "error", "Não consegui abrir o navegador: " + ex.Message);
			}
			return Poll();
		}

		private static void Run(LoopbackReceiver rec, OAuthClient client, string st, string nonce, string verifier, string redirect, string scope)
		{
			string outcome = "";
			try
			{
				Dictionary<string, string> q = rec.Wait(st, TimeSpan.FromMinutes(10), delegate (Dictionary<string, string> got)
				{
					string err;
					if (got.TryGetValue("error", out err)) return Page(false, err == "access_denied" ? "Você não autorizou. Nada foi alterado na sua conta." : "O login não foi concluído (" + WebUtility.HtmlEncode(err) + ").");
					return Page(true, "Pronto! Pode fechar esta aba e voltar ao mimic.");
				});
				if (q == null)
				{
					lock (gate) if (Util.S(state, "state") == "pending") state = J.O("state", "expired");
					return;
				}
				string e;
				if (q.TryGetValue("error", out e))
				{
					Set("state", e == "access_denied" ? "denied" : "error", "error", e);
					return;
				}
				string code;
				if (!q.TryGetValue("code", out code) || code.Length == 0) { Set("state", "error", "error", "Retorno sem código."); return; }
				Set("state", "exchanging", "provider", client.Provider);
				Dictionary<string, string> f = new Dictionary<string, string>();
				f["client_id"] = client.ClientId;
				if (client.Provider == "google") f["client_secret"] = client.ClientSecret;
				f["grant_type"] = "authorization_code";
				f["code"] = code;
				f["redirect_uri"] = redirect;
				f["code_verifier"] = verifier;
				if (client.Provider != "google") f["scope"] = scope;
				CloudResponse r = ProviderSession.PostForm(client.TokenUrl, f);
				Dictionary<string, object> tok = J.Parse(r.Text);
				if (r.Status != 200 || Util.S(tok, "id_token").Length == 0)
				{
					Set("state", "error", "error", Util.S(tok, "error_description").Length > 0 ? Util.S(tok, "error_description") : "O provedor recusou o código (" + r.Status + ").");
					return;
				}
				Dictionary<string, object> claims = Jwt.Validate(Util.S(tok, "id_token"), client, nonce, DateTime.UtcNow);
				if (Util.S(tok, "refresh_token").Length == 0)
				{
					Set("state", "error", "error", "A conta não concedeu acesso contínuo (refresh token). Tente de novo e aceite todas as permissões.");
					return;
				}
				string granted = Util.S(tok, "scope");
				bool storage = client.Provider == "google" ? granted.Contains("drive.appdata") : granted.IndexOf("Files.ReadWrite.AppFolder", StringComparison.OrdinalIgnoreCase) >= 0 || granted.Length == 0;
				LoginResult res = new LoginResult();
				res.Provider = client.Provider;
				res.Issuer = Util.S(claims, "iss");
				res.Subject = Util.S(claims, "sub");
				res.Name = Util.S(claims, "name");
				res.Email = Util.S(claims, "email").Length > 0 ? Util.S(claims, "email") : Util.S(claims, "preferred_username");
				res.Tokens = tok;
				res.Scope = granted.Length > 0 ? granted : scope;
				if (Completed != null) Completed(res);
				Set("state", "ok", "provider", client.Provider, "storage", storage, "account", res.AccountKey);
			}
			catch (CloudException ex)
			{
				outcome = ex.Message;
				Set("state", "error", "error", ex.Message);
			}
			catch (Exception ex)
			{
				outcome = ex.Message;
				CloudLog.Warn("Login: " + ex.Message);
				Set("state", "error", "error", "O login falhou: " + ex.Message);
			}
			finally
			{
				rec.Dispose();
				lock (gate) if (receiver == rec) receiver = null;
			}
		}

		private static string Page(bool ok, string text)
		{
			return "<!doctype html><html lang=\"pt-BR\"><meta charset=\"utf-8\"><title>mimic</title><style>body{margin:0;height:100vh;display:grid;place-items:center;background:#0e0e12;color:#f6f5f2;font:16px system-ui,Segoe UI,sans-serif;text-align:center}div{max-width:380px;padding:24px}b{display:block;font-size:42px;margin-bottom:12px;color:"
				+ (ok ? "#f6f5f2" : "#f0213b") + "}</style><div><b>" + (ok ? "&#10003;" : "!") + "</b>" + text + "</div></html>";
		}
	}
}
