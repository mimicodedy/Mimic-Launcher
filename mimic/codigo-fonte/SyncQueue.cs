// mimic — Mimic Sync Engine: fila persistente de operações de nuvem.
// Tudo que vai ou vem da nuvem passa por aqui: sobrevive a fechar o programa, não duplica operações,
// tenta de novo com espera crescente e entende "sem internet", "limite atingido", "sem espaço" e "entre de novo".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace ArcadeHub
{
	public delegate void SyncHandler(AccountContext ctx, Dictionary<string, object> payload);

	public class SyncQueue
	{
		private static readonly Dictionary<string, SyncHandler> handlers = new Dictionary<string, SyncHandler>();

		public static void Register(string kind, SyncHandler h)
		{
			lock (handlers) handlers[kind] = h;
		}

		private readonly AccountContext ctx;
		private readonly object gate = new object();
		private readonly AutoResetEvent wake = new AutoResetEvent(false);
		private Thread worker;
		private volatile bool stop;

		public string Condition = "idle";     // idle | syncing | offline | auth_required | storage_full | rate_limited | failed
		public string ConditionText = "";
		public string RunningKind = "";
		public DateTime LastSuccessUtc = DateTime.MinValue;

		public SyncQueue(AccountContext ctx)
		{
			this.ctx = ctx;
			// operações que estavam "rodando" quando o programa fechou voltam para a fila
			foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("sync_queue"))
			{
				if (Util.S(kv.Value, "state") == "running") ctx.Db.Patch("sync_queue", kv.Key, J.O("state", "pending"));
			}
			DateTime last;
			if (DateTime.TryParse(ctx.Db.Meta("last_sync_ok"), null, System.Globalization.DateTimeStyles.RoundtripKind, out last) && last.Year > 2000)
			{
				LastSuccessUtc = last.ToUniversalTime();
			}
		}

		public AccountContext Context { get { return ctx; } }

		// dedupe: operações com a mesma chave são fundidas (ex.: vários backups do mesmo jogo viram um envio só, o mais novo).
		public string Enqueue(string kind, string dedupe, Dictionary<string, object> payload)
		{
			lock (gate)
			{
				foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("sync_queue"))
				{
					if (Util.S(kv.Value, "dedupe") == dedupe && Util.S(kv.Value, "state") != "running")
					{
						ctx.Db.Patch("sync_queue", kv.Key, J.O("payload", payload, "state", "pending", "not_before", J.Now(), "attempts", 0, "updated", J.Now()));
						wake.Set();
						return kv.Key;
					}
				}
				string id = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + CloudHash.Random(6);
				ctx.Db.Put("sync_queue", id, J.O("id", id, "kind", kind, "dedupe", dedupe, "payload", payload, "state", "pending",
					"attempts", 0, "not_before", J.Now(), "created", J.Now(), "updated", J.Now(), "error", ""));
				wake.Set();
				return id;
			}
		}

		public List<Dictionary<string, object>> Pending()
		{
			return ctx.Db.All("sync_queue").Select(kv => kv.Value).OrderBy(v => Util.S(v, "created")).ToList();
		}

		public int PendingCount { get { return ctx.Db.Count("sync_queue"); } }

		public void RetryNow()
		{
			foreach (KeyValuePair<string, Dictionary<string, object>> kv in ctx.Db.All("sync_queue"))
			{
				ctx.Db.Patch("sync_queue", kv.Key, J.O("state", "pending", "not_before", J.Now()));
			}
			CloudHttp.ResetCircuit(ctx.Cloud == null ? "" : ctx.Cloud.Id);
			wake.Set();
		}

		public void History(string kind, string target, string result, string text)
		{
			string id = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + CloudHash.Random(4);
			ctx.Db.Put("sync_history", id, J.O("at", J.Now(), "kind", kind, "target", target, "result", result, "text", text ?? ""));
			List<KeyValuePair<string, Dictionary<string, object>>> all = ctx.Db.All("sync_history");
			if (all.Count > 300)
			{
				foreach (KeyValuePair<string, Dictionary<string, object>> kv in all.OrderBy(x => x.Key).Take(all.Count - 300)) ctx.Db.Delete("sync_history", kv.Key);
			}
		}

		// Processa o que está vencido. Retorna quantas operações terminaram com sucesso.
		public int RunDue()
		{
			if (ctx.Cloud == null || ctx.Pref("paused")) return 0;
			int done = 0;
			foreach (Dictionary<string, object> op in Pending())
			{
				if (stop) break;
				if (Util.S(op, "state") == "failed") continue;
				if (J.T(op, "not_before") > DateTime.UtcNow) continue;
				string id = Util.S(op, "id"), kind = Util.S(op, "kind");
				SyncHandler h;
				lock (handlers) handlers.TryGetValue(kind, out h);
				if (h == null) { ctx.Db.Patch("sync_queue", id, J.O("state", "failed", "error", "tipo de operação desconhecido")); continue; }
				ctx.Db.Patch("sync_queue", id, J.O("state", "running", "updated", J.Now()));
				Condition = "syncing";
				RunningKind = kind;
				try
				{
					h(ctx, Util.Dict(op["payload"]));
					ctx.Db.Delete("sync_queue", id);
					done++;
					LastSuccessUtc = DateTime.UtcNow;
					ctx.Db.SetMeta("last_sync_ok", J.Now());
					Condition = "idle";
					ConditionText = "";
				}
				catch (CloudException ex)
				{
					if (!Handle(op, ex)) break;   // offline/sem espaço/sem sessão: para a rodada inteira
				}
				catch (Exception ex)
				{
					int attempts = J.I(op, "attempts", 0) + 1;
					CloudLog.Warn("Sincronização (" + kind + "): " + ex.Message);
					ctx.Db.Patch("sync_queue", id, J.O("state", attempts >= 3 ? "failed" : "pending", "attempts", attempts, "error", ex.Message,
						"not_before", DateTime.UtcNow.Add(Delay(attempts)).ToString("o")));
					History(kind, Util.S(Util.Dict(op["payload"]), "gameId"), "erro", ex.Message);
					Condition = "failed";
					ConditionText = ex.Message;
				}
				finally
				{
					RunningKind = "";
				}
			}
			if (Condition == "syncing") Condition = "idle";
			return done;
		}

		public static TimeSpan Delay(int attempts)
		{
			int[] minutes = new int[] { 1, 2, 5, 15, 30, 60 };
			int i = Math.Max(0, Math.Min(attempts, minutes.Length) - 1);
			return TimeSpan.FromMinutes(minutes[i]);
		}

		// true = pode continuar com as próximas operações.
		private bool Handle(Dictionary<string, object> op, CloudException ex)
		{
			string id = Util.S(op, "id");
			int attempts = J.I(op, "attempts", 0) + 1;
			DateTime next = DateTime.UtcNow.Add(Delay(attempts));
			if (ex.RetryAtUtc > next) next = ex.RetryAtUtc;
			string state = "pending";
			bool goOn = true;
			switch (ex.Kind)
			{
				case CloudErrorKind.Offline:
					Condition = "offline"; ConditionText = ex.Message; goOn = false; break;
				case CloudErrorKind.Server:
					Condition = "offline"; ConditionText = ex.Message; break;
				case CloudErrorKind.RateLimited:
					Condition = "rate_limited"; ConditionText = ex.Message; goOn = false;
					MimicNotify.Add("rate", "Sincronização em pausa", "O limite de uso da nuvem foi atingido. Tudo fica guardado neste PC e sobe sozinho mais tarde.", "warning", "cloud");
					break;
				case CloudErrorKind.StorageFull:
					Condition = "storage_full"; ConditionText = ex.Message; goOn = false;
					next = DateTime.UtcNow.AddMinutes(30);
					MimicNotify.Add("storage", "Armazenamento da conta cheio", "Libere espaço (backups antigos ou screenshots) para voltar a sincronizar. Nada foi perdido.", "critical", "storage");
					break;
				case CloudErrorKind.Auth:
					Condition = "auth_required"; ConditionText = ex.Message; goOn = false;
					next = DateTime.UtcNow.AddMinutes(10);
					break;
				default:
					state = attempts >= 3 ? "failed" : "pending";
					Condition = "failed"; ConditionText = ex.Message;
					break;
			}
			ctx.Db.Patch("sync_queue", id, J.O("state", state, "attempts", attempts, "error", ex.Message, "not_before", next.ToString("o")));
			History(Util.S(op, "kind"), Util.S(Util.Dict(op["payload"]), "gameId"), ex.Kind.ToString(), ex.Message);
			return goOn;
		}

		public void Start()
		{
			lock (gate)
			{
				if (worker != null) return;
				stop = false;
				worker = new Thread(Loop);
				worker.IsBackground = true;
				worker.Priority = ThreadPriority.BelowNormal;
				worker.Name = "mimic-sync";
				worker.Start();
			}
		}

		public void Stop()
		{
			stop = true;
			wake.Set();
		}

		public void Kick() { wake.Set(); }

		private void Loop()
		{
			while (!stop)
			{
				try
				{
					// não disputa disco/rede com o jogo: espera a partida acabar (a não ser que a fila esteja vazia)
					if (!Playtime.AnyRunning()) RunDue();
				}
				catch (Exception ex)
				{
					CloudLog.Warn("Fila de sincronização: " + ex.Message);
				}
				DateTime nextDue = DateTime.UtcNow.AddMinutes(5);
				foreach (Dictionary<string, object> op in Pending())
				{
					if (Util.S(op, "state") == "failed") continue;
					DateTime nb = J.T(op, "not_before");
					if (nb < nextDue) nextDue = nb;
				}
				int ms = (int)Math.Max(2000, Math.Min(300000, (nextDue - DateTime.UtcNow).TotalMilliseconds));
				wake.WaitOne(ms);
			}
		}
	}
}
